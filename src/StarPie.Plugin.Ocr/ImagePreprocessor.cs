using System.Drawing;
using System.Drawing.Imaging;

namespace StarPie.Plugin.Ocr;

internal static class ImagePreprocessor
{
	/// <summary>
	/// 智能采样图像四周 1px 外轮廓（Perimeter）的颜色直方图众数（Mode）。
	/// 避免 8 点采样命中文字笔画导致的底色计算污染，确保四周外扩留白（Padding）与原图背景 100% 无缝衔接。
	/// </summary>
	public static System.Drawing.Color SamplePerimeterBackground(Bitmap src)
	{
		if (src == null || src.Width <= 0 || src.Height <= 0)
		{
			return System.Drawing.Color.White;
		}

		if (src.Width == 1 && src.Height == 1)
		{
			System.Drawing.Color p = src.GetPixel(0, 0);
			return System.Drawing.Color.FromArgb(255, p.R, p.G, p.B);
		}

		Dictionary<int, int> counts = new Dictionary<int, int>();
		void AddPixel(int x, int y)
		{
			System.Drawing.Color c = src.GetPixel(x, y);
			int rgb = (c.R << 16) | (c.G << 8) | c.B;
			counts[rgb] = counts.TryGetValue(rgb, out int cnt) ? cnt + 1 : 1;
		}

		int w = src.Width;
		int h = src.Height;

		for (int x = 0; x < w; x++)
		{
			AddPixel(x, 0);
			if (h > 1)
			{
				AddPixel(x, h - 1);
			}
		}

		for (int y = 1; y < h - 1; y++)
		{
			AddPixel(0, y);
			if (w > 1)
			{
				AddPixel(w - 1, y);
			}
		}

		int dominantRgb = 0xFFFFFF;
		int maxCount = -1;
		foreach (var kvp in counts)
		{
			if (kvp.Value > maxCount)
			{
				maxCount = kvp.Value;
				dominantRgb = kvp.Key;
			}
		}

		return System.Drawing.Color.FromArgb(255, (dominantRgb >> 16) & 0xFF, (dominantRgb >> 8) & 0xFF, dominantRgb & 0xFF);
	}

	/// <summary>
	/// 图像原生保真预处理管道（满足 PROJECT.md 接口规范）：
	/// 1. 彻底移除 6464b04 的 ColorMatrix 全图反色与反色底色填充，杜绝次像素彩边反转与偏旁部首切碎（如“钅 嘏”）；
	/// 2. 采用 1px 外轮廓直方图众数（SamplePerimeterBackground）无缝填充真实环境底色；
	/// 3. 保守型动态超分（限制在 1.3x~1.6x），防止 19 笔画复杂汉字（如“警”）内部细微空隙粘连导致形近字误识（如“鼕”）；
	/// 4. 自适应构造宽画幅（Wide-Aspect Canvas），为 WinRT 文本行检测器提供清晰的水平走向基准线。
	/// </summary>
	public static Bitmap PreprocessSnippetForOcr(Bitmap src, double scaleFactor = 0.0, int padX = -1, int padY = -1)
	{
		if (src == null) throw new ArgumentNullException(nameof(src));

		// 1. 采样图像四周 1px 外轮廓，计算真实环境底色（直方图众数，免疫笔画穿透）
		System.Drawing.Color trueBg = SamplePerimeterBackground(src);

		// 2. 动态字高超分：保守型放大，防止 1px 细笔画空隙在双三次插值下过度模糊粘连
		if (scaleFactor <= 0.0)
		{
			scaleFactor = 1.0;
			if (src.Width > 200 && src.Height < 80)
			{
				// 单行终端命令行代码（如 dotnet build ... -c Release）-> 放大 2.0 倍确保尾部参数与单词清晰分割
				scaleFactor = 2.0;
			}
			else if (src.Height <= 45 && src.Width <= 90)
			{
				// 单字/超微小短词选区（如 60x40 贴边截取“警告”）-> 放大 2.0 倍
				scaleFactor = 2.0;
			}
			else if (src.Height <= 65 && src.Width <= 120)
			{
				// 单行短词/微小选区（如 99x59 框选“警告”）-> 放大 1.6 倍
				scaleFactor = 1.6;
			}
			else if (src.Height <= 55)
			{
				// 单行长句（如 0 警告，0 错误。）-> 保留 1.5 倍
				scaleFactor = 1.5;
			}
			else if (src.Height < 100)
			{
				// 2~3 行小字号控制台文字 -> 保守放大 1.4 倍
				scaleFactor = 1.4;
			}
		}

		// 尺寸上限保护：防止超大截图被过度放大超过 WinRT 纹理上限
		if (src.Width * scaleFactor > 3200 || src.Height * scaleFactor > 3200)
		{
			scaleFactor = Math.Min(3200.0 / src.Width, 3200.0 / src.Height);
			if (scaleFactor < 1.0) scaleFactor = 1.0;
		}

		int targetContentW = Math.Max(1, (int)Math.Round(src.Width * scaleFactor));
		int targetContentH = Math.Max(1, (int)Math.Round(src.Height * scaleFactor));

		// 3. 构造自适应横向宽画幅（Wide-Aspect Canvas）
		int calculatedPadY;
		if (padY >= 0)
		{
			calculatedPadY = padY;
		}
		else if (src.Height <= 70 && src.Width <= 120)
		{
			calculatedPadY = 20;
		}
		else
		{
			calculatedPadY = 32;
		}
		int targetH = targetContentH + calculatedPadY * 2;

		int calculatedPadX;
		if (padX >= 0)
		{
			calculatedPadX = padX;
		}
		else if (src.Height <= 52 && src.Width <= 75)
		{
			calculatedPadX = 32;
		}
		else if (src.Height <= 70 && src.Width <= 120)
		{
			calculatedPadX = 60;
		}
		else
		{
			// 强制画布横纵比达到 2.5:1 以上，为行检测器提供明确的水平走向基准线
			int minTargetW = Math.Max(targetContentW + 64, (int)Math.Round(targetH * 2.5));
			calculatedPadX = Math.Max(32, (minTargetW - targetContentW) / 2);
		}

		int targetW = targetContentW + calculatedPadX * 2;

		// 4. 自适应低对比度暗底自适应增强（针对深色背景暗字，如 #2D2D2D 底上的 #909090 文字）：
		// 当背景较暗 (lum < 128) 且文字与背景对比度不足 (< 130) 时，
		// 线性拉伸前景笔画亮度，同时严格保持原生底色不变与 ClearType 次像素彩边比例，绝不反色。
		double bgLum = 0.299 * trueBg.R + 0.587 * trueBg.G + 0.114 * trueBg.B;
		float contrastScale = 1.0f;
		float offsetR = 0f, offsetG = 0f, offsetB = 0f;

		if (bgLum < 128.0)
		{
			double maxFgLum = bgLum;
			int stepX = Math.Max(1, src.Width / 15);
			int stepY = Math.Max(1, src.Height / 15);
			for (int y = 0; y < src.Height; y += stepY)
			{
				for (int x = 0; x < src.Width; x += stepX)
				{
					System.Drawing.Color c = src.GetPixel(x, y);
					double lum = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
					if (lum > maxFgLum) maxFgLum = lum;
				}
			}

			double contrast = maxFgLum - bgLum;
			if (contrast > 25.0 && contrast < 130.0)
			{
				contrastScale = (float)Math.Min(2.5, 180.0 / contrast);
				float bgNormR = trueBg.R / 255.0f;
				float bgNormG = trueBg.G / 255.0f;
				float bgNormB = trueBg.B / 255.0f;
				offsetR = bgNormR * (1.0f - contrastScale);
				offsetG = bgNormG * (1.0f - contrastScale);
				offsetB = bgNormB * (1.0f - contrastScale);
			}
		}

		Bitmap prepared = new Bitmap(targetW, targetH, PixelFormat.Format32bppArgb);
		using (Graphics g = Graphics.FromImage(prepared))
		{
			using (System.Drawing.Brush bgBrush = new System.Drawing.SolidBrush(trueBg))
			{
				g.FillRectangle(bgBrush, 0, 0, targetW, targetH);
			}

			g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
			g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
			g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

			Rectangle destRect = new Rectangle(calculatedPadX, calculatedPadY, targetContentW, targetContentH);
			using (ImageAttributes ia = new ImageAttributes())
			{
				ia.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
				if (contrastScale > 1.01f)
				{
					ColorMatrix cm = new ColorMatrix(new float[][]
					{
						new float[] { contrastScale, 0f, 0f, 0f, 0f },
						new float[] { 0f, contrastScale, 0f, 0f, 0f },
						new float[] { 0f, 0f, contrastScale, 0f, 0f },
						new float[] { 0f, 0f, 0f, 1f, 0f },
						new float[] { offsetR, offsetG, offsetB, 0f, 1f }
					});
					ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
				}
				g.DrawImage(src, destRect, 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
			}
		}

		return prepared;
	}

	private static Rectangle GetForegroundBounds(Bitmap src, System.Drawing.Color bg, int tolerance = 8)
	{
		int minX = src.Width, minY = src.Height, maxX = -1, maxY = -1;
		int w = src.Width, h = src.Height;

		for (int y = 0; y < h; y++)
		{
			for (int x = 0; x < w; x++)
			{
				System.Drawing.Color c = src.GetPixel(x, y);
				int diff = Math.Abs(c.R - bg.R) + Math.Abs(c.G - bg.G) + Math.Abs(c.B - bg.B);
				if (diff >= tolerance)
				{
					if (x < minX) minX = x;
					if (x > maxX) maxX = x;
					if (y < minY) minY = y;
					if (y > maxY) maxY = y;
				}
			}
		}

		if (maxX < minX || maxY < minY)
		{
			return new Rectangle(0, 0, w, h);
		}

		minX = Math.Max(0, minX - 4);
		minY = Math.Max(0, minY - 4);
		maxX = Math.Min(w - 1, maxX + 4);
		maxY = Math.Min(h - 1, maxY + 4);

		return new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
	}

	/// <summary>
	/// 微小短词/单字选区水平双联重叠构造 (Micro-Rescue Tiling Pipeline)：
	/// 通过横向平铺 [src] [gap] [src]，突破 WinRT 文本行检测器 (Line Detector) 对超短文本、低长宽比与单字特征词的噪点丢弃阈值，
	/// 结合 CollapseTiledDuplicates 彻底解决微小选区漏检为 [未识别到有效文字内容] 的问题。
	/// </summary>
	public static Bitmap PreprocessTiledSnippetForOcr(Bitmap src, double scaleFactor = 1.5, int copies = 2, int gap = 15, int pad = 35)
	{
		if (src == null) throw new ArgumentNullException(nameof(src));

		System.Drawing.Color bg = SamplePerimeterBackground(src);

		Bitmap tileSrc = src;
		bool disposeTileSrc = false;
		bool isTinySquare = (src.Width <= 35 && src.Height <= 35);
		if (!isTinySquare)
		{
			Rectangle fg = GetForegroundBounds(src, bg);
			if (fg.Width > 0 && fg.Height > 0 &&
			    (fg.Width < src.Width * 0.90 || fg.Height < src.Height * 0.90))
			{
				tileSrc = src.Clone(fg, src.PixelFormat);
				disposeTileSrc = true;
			}
		}

		try
		{
			if (scaleFactor <= 0.0)
			{
				scaleFactor = 1.5;
			}
			if (isTinySquare)
			{
				scaleFactor = Math.Max(scaleFactor, 2.0);
			}
			else if (tileSrc.Height * scaleFactor < 36.0)
			{
				scaleFactor = Math.Min(2.5, 38.0 / Math.Max(1, tileSrc.Height));
			}

			int copyW = Math.Max(1, (int)Math.Round(tileSrc.Width * scaleFactor));
			int copyH = Math.Max(1, (int)Math.Round(tileSrc.Height * scaleFactor));
			int actualGap = isTinySquare ? Math.Clamp(copyH / 4, 6, 12) : Math.Max(8, gap);
			int actualPad = isTinySquare ? Math.Clamp((116 - copyH) / 2, 26, 30) : pad;
			int contentW = copyW * copies + actualGap * (copies - 1);
			int totalH = copyH + actualPad * 2;
			int minTotalW = Math.Max(contentW + actualPad * 2, (int)Math.Round(totalH * 2.5));
			int totalW = minTotalW;
			int offsetX = (totalW - contentW) / 2;

			Bitmap tiled = new Bitmap(totalW, totalH, PixelFormat.Format32bppArgb);
			using (Graphics g = Graphics.FromImage(tiled))
			{
				using (System.Drawing.Brush bgBrush = new System.Drawing.SolidBrush(bg))
				{
					g.FillRectangle(bgBrush, 0, 0, totalW, totalH);
				}

				g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
				g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
				g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

				using (ImageAttributes ia = new ImageAttributes())
				{
					ia.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
					for (int i = 0; i < copies; i++)
					{
						int destX = offsetX + i * (copyW + actualGap);
						int destY = actualPad;
						Rectangle destRect = new Rectangle(destX, destY, copyW, copyH);
						g.DrawImage(tileSrc, destRect, 0, 0, tileSrc.Width, tileSrc.Height, GraphicsUnit.Pixel, ia);
					}
				}
			}

			return tiled;
		}
		finally
		{
			if (disposeTileSrc)
			{
				tileSrc.Dispose();
			}
		}
	}
}
