using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace StarPie.Plugin.Ocr;

internal static class WindowsOcrProvider
{
	/// <summary>1. Windows 10/11 原生 Windows.Media.Ocr 引擎</summary>
	internal static async Task<(string Text, string Language)> RecognizeAsync(Bitmap bmp, OcrSettings config, CancellationToken token)
	{
		if (OcrEngine.AvailableRecognizerLanguages.Count == 0)
		{
			throw new NotSupportedException();
		}

		OcrEngine? engine = null;
		string langTag = config.LocalLanguage ?? "zh-Hans";

		try
		{
			if (OcrEngine.IsLanguageSupported(new Language(langTag)))
			{
				engine = OcrEngine.TryCreateFromLanguage(new Language(langTag));
			}
		}
		catch
		{
		}

		if (engine == null)
		{
			try
			{
				engine = OcrEngine.TryCreateFromUserProfileLanguages();
			}
			catch
			{
			}
		}

		if (engine == null)
		{
			engine = OcrEngine.TryCreateFromLanguage(OcrEngine.AvailableRecognizerLanguages[0]);
		}

		if (engine == null)
		{
			throw new NotSupportedException();
		}

		string actualLanguage = engine.RecognizerLanguage.LanguageTag;
		token.ThrowIfCancellationRequested();
		using Bitmap preparedBmp = ImagePreprocessor.PreprocessSnippetForOcr(bmp);
		using SoftwareBitmap softwareBitmap = await ConvertToSoftwareBitmapAsync(preparedBmp);
		OcrResult result = await engine.RecognizeAsync(softwareBitmap).AsTask(token);
		if (result != null && result.Lines.Count > 0)
		{
			string text = ReconstructTextByGeometry(result).TrimEnd();
			bool isJunkSingle = (text.Length == 1 && (text[0] == '口' || text[0] == 'o' || text[0] == 'O'));
			if (!string.IsNullOrWhiteSpace(text) && !isJunkSingle)
			{
				return (text, actualLanguage);
			}
		}

		// 微小短词/单字选区双重兜底 (Micro-Selection Rescue Fallback)
		// WinRT OCR 文本行检测器对极小尺寸 (如 60x48px "警告")、低长宽比选区存在噪点过滤阈值，
		// 若初次识别无结果且图像尺寸较小，通过横向平铺 [src] [gap] [src] 突破几何阈值再次识别并去重。
		bool isMicro = bmp.Width < 200 || bmp.Height < 120 || ((double)bmp.Width / Math.Max(1, bmp.Height) < 2.2);
		if (isMicro && bmp.Width <= 900 && bmp.Height <= 800)
		{
			token.ThrowIfCancellationRequested();
			int copies = (bmp.Width <= 35 && bmp.Height <= 35) ? 3 : 2;
			using Bitmap tiledBmp = ImagePreprocessor.PreprocessTiledSnippetForOcr(bmp, scaleFactor: 1.5, copies: copies, gap: 15, pad: 35);
			using SoftwareBitmap tiledSoftware = await ConvertToSoftwareBitmapAsync(tiledBmp);
			OcrResult tiledResult = await engine.RecognizeAsync(tiledSoftware).AsTask(token);
			if (tiledResult != null && tiledResult.Lines.Count > 0)
			{
				string rawText = ReconstructTextByGeometry(tiledResult).TrimEnd();
				return (TextProcessing.CollapseTiledDuplicates(rawText, copies: copies), actualLanguage);
			}
		}

		return ("", actualLanguage);
	}

	private static async Task<SoftwareBitmap> ConvertToSoftwareBitmapAsync(Bitmap bmp)
	{
		using MemoryStream ms = new MemoryStream();
		bmp.Save(ms, ImageFormat.Png);
		byte[] bytes = ms.ToArray();

		using InMemoryRandomAccessStream ras = new InMemoryRandomAccessStream();
		using (DataWriter writer = new DataWriter(ras))
		{
			writer.WriteBytes(bytes);
			await writer.StoreAsync();
			await writer.FlushAsync();
			writer.DetachStream();
		}
		ras.Seek(0);

		BitmapDecoder decoder = await BitmapDecoder.CreateAsync(ras);
		return await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
	}

	private class OcrLineItem
	{
		public string Text { get; set; } = string.Empty;
		public double X { get; set; }
		public double Y { get; set; }
		public double Width { get; set; }
		public double Height { get; set; }
		public double Right => X + Width;
		public double Bottom => Y + Height;
		public double CenterY => Y + Height / 2.0;
	}

	private class VisualRow
	{
		public List<OcrLineItem> Items { get; } = new List<OcrLineItem>();
		public double MinY { get; set; } = double.MaxValue;
		public double MaxY { get; set; } = double.MinValue;
		public double Height => Math.Max(1.0, MaxY - MinY);
		public double CenterY => (MinY + MaxY) / 2.0;

		public void Add(OcrLineItem item)
		{
			Items.Add(item);
			if (item.Y < MinY) MinY = item.Y;
			if (item.Bottom > MaxY) MaxY = item.Bottom;
		}

		public bool CanAccept(OcrLineItem item)
		{
			if (Items.Count == 0) return true;

			double minH = Math.Min(Height, item.Height);
			if (minH <= 0.0) minH = 16.0;

			// 1. 水平重叠防护：如果在横向上与行内已有条目发生实质性重叠（>20%宽度且重叠>15px），
			// 说明这是处于同一列垂直上下相邻的两行，绝不能聚在同一视觉行
			foreach (var existing in Items)
			{
				double xOverlap = Math.Max(0.0, Math.Min(existing.Right, item.Right) - Math.Max(existing.X, item.X));
				double minW = Math.Min(existing.Width, item.Width);
				if (minW > 15.0 && xOverlap > 0.20 * minW && xOverlap > 15.0)
				{
					return false;
				}
			}

			// 2. 垂直重叠度与中心线距离匹配
			double overlap = Math.Max(0.0, Math.Min(MaxY, item.Bottom) - Math.Max(MinY, item.Y));
			double overlapRatio = overlap / minH;
			double centerDiff = Math.Abs(CenterY - item.CenterY);

			// 若垂直重叠率 >= 35%，或中心线距离在 0.55 * minH 以内，判定为处于同一水平行
			return overlapRatio >= 0.35 || centerDiff <= minH * 0.55;
		}
	}

	/// <summary>
	/// 基于 WinRT OcrResult 各 Line/Word 的几何空间包围盒进行视觉行重构。
	/// 彻底解决多栏表格、并列分栏按从上到下倒错读取，以及右侧链接/标签被撕裂为孤立断行的问题。
	/// </summary>
	private static string ReconstructTextByGeometry(OcrResult result)
	{
		if (result == null || result.Lines.Count == 0)
		{
			return string.Empty;
		}

		List<OcrLineItem> items = new List<OcrLineItem>();
		foreach (var line in result.Lines)
		{
			if (string.IsNullOrWhiteSpace(line.Text)) continue;

			if (line.Words.Count == 0)
			{
				items.Add(new OcrLineItem { Text = line.Text });
				continue;
			}

			double minX = double.MaxValue;
			double minY = double.MaxValue;
			double maxX = double.MinValue;
			double maxY = double.MinValue;

			foreach (var word in line.Words)
			{
				var rect = word.BoundingRect;
				if (rect.X < minX) minX = rect.X;
				if (rect.Y < minY) minY = rect.Y;
				if (rect.X + rect.Width > maxX) maxX = rect.X + rect.Width;
				if (rect.Y + rect.Height > maxY) maxY = rect.Y + rect.Height;
			}

			items.Add(new OcrLineItem
			{
				Text = line.Text,
				X = minX,
				Y = minY,
				Width = Math.Max(0, maxX - minX),
				Height = Math.Max(0, maxY - minY)
			});
		}

		if (items.Count == 0) return string.Empty;
		if (items.Count == 1) return items[0].Text;

		// 兜底：若所有条目缺失几何包围盒（全为0），回退为原生顺序输出
		if (items.All(x => x.Width == 0 && x.Height == 0))
		{
			StringBuilder fallbackSb = new StringBuilder();
			foreach (var l in result.Lines) fallbackSb.AppendLine(l.Text);
			return fallbackSb.ToString().TrimEnd();
		}

		// 按纵向扫描线中心线 CenterY 升序排列，CenterY 相近时按横坐标 X 升序
		items.Sort((a, b) =>
		{
			int cyCmp = a.CenterY.CompareTo(b.CenterY);
			return cyCmp != 0 ? cyCmp : a.X.CompareTo(b.X);
		});

		List<VisualRow> rows = new List<VisualRow>();
		foreach (var item in items)
		{
			VisualRow? bestRow = null;
			double bestCenterDiff = double.MaxValue;

			foreach (var row in rows)
			{
				if (row.CanAccept(item))
				{
					double diff = Math.Abs(row.CenterY - item.CenterY);
					if (diff < bestCenterDiff)
					{
						bestCenterDiff = diff;
						bestRow = row;
					}
				}
			}

			if (bestRow != null)
			{
				bestRow.Add(item);
			}
			else
			{
				var newRow = new VisualRow();
				newRow.Add(item);
				rows.Add(newRow);
			}
		}

		// 对行进行自上而下排序
		rows.Sort((a, b) => a.MinY.CompareTo(b.MinY));

		StringBuilder sb = new StringBuilder();
		foreach (var row in rows)
		{
			if (row.Items.Count == 0) continue;

			// 行内条目按横向位置从左到右严格排序
			row.Items.Sort((a, b) => a.X.CompareTo(b.X));

			StringBuilder rowSb = new StringBuilder();
			for (int i = 0; i < row.Items.Count; i++)
			{
				var item = row.Items[i];
				if (i == 0)
				{
					rowSb.Append(item.Text);
				}
				else
				{
					var prev = row.Items[i - 1];
					double gap = item.X - prev.Right;
					double avgH = (prev.Height + item.Height) / 2.0;
					if (avgH <= 0.0) avgH = 16.0;


					// 横向间隙分析：若相邻两段间距大于 38px 且大于 1.6 倍行高，判定为表格跨列，插入制表符 '\t'；
					// 否则判定为同一句式后置着色/链接标签（如 "#73"），使用普通单个空格衔接
					if (gap >= Math.Max(38.0, avgH * 1.6))
					{
						rowSb.Append('\t');
					}
					else
					{
						rowSb.Append(' ');
					}
					rowSb.Append(item.Text);
				}
			}

			sb.AppendLine(rowSb.ToString());
		}

		return sb.ToString().TrimEnd();
	}
}
