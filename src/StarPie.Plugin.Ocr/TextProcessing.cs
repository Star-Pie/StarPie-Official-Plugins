using System.Text;
using System.Text.RegularExpressions;

namespace StarPie.Plugin.Ocr;

internal static class TextProcessing
{
    // Only join clear CJK continuations, never table cells, paragraph boundaries, lists or code.
    internal static string MergeWrappedLines(string text)
    {
        if (!text.Contains('\n') || text.Contains('\t')) return text;
        return Regex.Replace(text, @"(?<=[\u3400-\u9fff，、])\r?\n(?=[\u3400-\u9fff])", "");
    }

	/// <summary>
	/// 智能排版后处理：清洗多余空格、合并切断符号、对齐标点、规范化中英文排版。
	/// 严格保护换行符 \r\n，杜绝正则跨行误删换行导致的跨行文本粘连。
	/// </summary>
	public static string PostProcessText(string text, bool removeCjkSpaces = true)
	{
		if (string.IsNullOrWhiteSpace(text)) return text;

		string[] rawLines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
		List<string> processedLines = new List<string>(rawLines.Length);

		foreach (string rawLine in rawLines)
		{
			string line = rawLine;

			// 若当前行包含制表符（来自几何重构判定的表格列），逐列单元格清洗并严格保留 '\t'
			// 但如果是命令行参数内部误插制表符（如 git log -n 5\t--oneline），恢复为空格
			if (line.Contains('\t') && Regex.IsMatch(line, @"^\s*(?:git|dotnet|cargo|npm|pnpm|yarn|docker|kubectl|pip)\b", RegexOptions.IgnoreCase))
			{
				line = Regex.Replace(line, @"\t+(?=[—–―－−一\-]+[a-zA-Z0-9])", " ");
			}

			if (line.Contains('\t'))
			{
				string[] cells = line.Split('\t');
				for (int c = 0; c < cells.Length; c++)
				{
					cells[c] = ProcessSingleLineOrCell(cells[c], removeCjkSpaces);
				}
				processedLines.Add(string.Join("\t", cells));
			}
			else
			{
				processedLines.Add(ProcessSingleLineOrCell(line, removeCjkSpaces));
			}
		}

		return string.Join("\r\n", processedLines);
	}

	private static string ProcessSingleLineOrCell(string text, bool removeCjkSpaces)
	{
		if (string.IsNullOrWhiteSpace(text)) return text.Trim();

		string line = text;

		// 1. 清理行首装饰性圆点符号 (·, •, ●, ◆, ▪ 等)
		line = Regex.Replace(line, @"^\s*[·•●◆▪]\x20*", "");

		// 1.5 快捷键连接符规范化 (如 Ctrl + C -> Ctrl+C, Alt + Space -> Alt+Space, Ctrl + Shift + O -> Ctrl+Shift+O)
		line = Regex.Replace(line, @"(?i)(?<=\b(?:Ctrl|Alt|Shift|Win))\s*\+\s*", "+");
		line = Regex.Replace(line, @"(?i)(?<=\+)\s*(?=[a-zA-Z0-9])", "");
		line = Regex.Replace(line, @"(?i)(?<=\+)\s*(?=Space|Enter|Tab|Esc|Delete|Insert|Home|End)\b", "");

		// 2. 修复形如 vl · 7 · 2 一 beta · 2 或 v1 . 7 . 2 或 vl，7 的版本号错切
		line = Regex.Replace(line, @"\b[vV]\s*([0-9lI])\s*[.·，,]\s*(\d+)(?:\s*[.·，,]\s*(\d+))?(?:\s*[-—一~]\s*([a-zA-Z]+)\s*[.·]\s*(\d+))?", m =>
		{
			string major = m.Groups[1].Value;
			if (major.Equals("l", StringComparison.OrdinalIgnoreCase) || major.Equals("I", StringComparison.OrdinalIgnoreCase))
			{
				major = "1";
			}
			string minor = m.Groups[2].Value;
			string? patch = m.Groups[3].Success ? m.Groups[3].Value : null;
			string res = patch != null ? $"v{major}.{minor}.{patch}" : $"v{major}.{minor}";
			if (m.Groups[4].Success)
			{
				string pre = m.Groups[4].Value;
				string preVer = m.Groups[5].Value;
				res += $"-{pre}.{preVer}";
			}
			return res;
		});

		// 2.1 修复版本号与后续中文字符之间的多余空格 (如 v1.7.2-beta.2 优化 -> v1.7.2-beta.2优化)
		line = Regex.Replace(line, @"(?<=v\d+\.\d+(?:\.\d+)?(?:-[a-zA-Z0-9.]+)?)\x20+(?=[\u4e00-\u9fa5])", "");

		// 3. 常见系统与软件名词错切修复 (如 Wi nd ows -> Windows)
		line = Regex.Replace(line, @"\bWi\s*nd\s*ow\s*s\b", "Windows", RegexOptions.IgnoreCase);

		// 4. 合并常见大写缩写中被切碎的字母 (如 OC R -> OCR, A P I -> API, D P I -> DPI)
		line = Regex.Replace(line, @"\bO\s*C\s*R\b", "OCR", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bC\s*A\s*D\b", "CAD", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bD\s*P\s*I\b", "DPI", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bA\s*P\s*I\b", "API", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bU\s*I\b", "UI", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bU\s*X\b", "UX", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"(?<=\b[A-Z]{2,4})\x20+(?=[A-Z]\b)", "");

		// 5. 循环合并连续被切碎的数字 (如 1 2 -> 12, 1 0 0 -> 100)
		for (int i = 0; i < 3; i++)
		{
			string next = Regex.Replace(line, @"(?<=\b\d+)\x20+(?=\d\b)", "");
			if (next == line) break;
			line = next;
		}

		// 6. 修复 Issue / 标签号被多余空格切开 (如 # 73 -> #73, # 7 8 -> #78)
		line = Regex.Replace(line, @"(?<=#)\x20+(?=\d)", "");

		// 6.1 终端命令行参数与关键字规范化 (CLI Flag & Command Normalization)
		line = Regex.Replace(line, @"\bdot\s*net\b", "dotnet", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bbui\s*[lI1t-]\s*[dt]\b", "build", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bpub\s*[lL1I]\s*ish\b", "publish", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bg\s*it\s+(?:1|l|t)[0oO]g\b", "git log", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bFi[lI1]es\b", "Files", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bRe[lL1I-]\s*ease\b", "Release", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bDebu\s*[gG9]\b", "Debug", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\bwin[—–―－−一](x64|x86|arm64)\b", "win-$1", RegexOptions.IgnoreCase);
		line = Regex.Replace(line, @"\s*[.．·]\s*(exe|dll|json|xml|txt|png|jpg|zip|cmd|ps1|bat)\b", ".$1", RegexOptions.IgnoreCase);

		// 双短横参数规范化 (--help, --no-build, --self-contained, --silent)
		line = Regex.Replace(line, @"(?<=^|\s)[—–―－−一]{2}\s*(?=[a-zA-Z0-9])", "--");

		// 单短横参数规范化 (-c, -p, -o, -v, -r 等)
		line = Regex.Replace(line, @"(?<=^|\s)[—–―－−一]\s*(?=[a-zA-Z0-9])", "-");

		// 单词内部连接符规范化 (如 win-x64, self-contained)
		line = Regex.Replace(line, @"(?<=[a-zA-Z0-9])[—–―－−](?=[a-zA-Z0-9])", "-");

		// CLI 参数大小写规范化与常见误识修复 (-C -> -c, -V -> -v, -no-build -> --no-build, -silent -> --silent)
		line = Regex.Replace(line, @"(?<=^|\s)-C\b", "-c");
		line = Regex.Replace(line, @"(?<=^|\s)-V\b", "-v");
		line = Regex.Replace(line, @"(?<=^|\s)-(no-build|no-buitd|self-contained|silent)\b", m => m.Value.Contains("bui") ? "--no-build" : "--" + m.Groups[1].Value);

		// 6.2 常见 OCR 汉字偏旁部首与形近字自动拼合修复 (Universal Radical & Glyph Repair)
		// A. 错误与警告专项高优先级合并 (针对编译日志 "0 警告，0 错误。")
		line = Regex.Replace(line, @"(?<=^|[\s，,])ø(?=\s*个?(?:警\s*告|错\s*误|警告|错误|[警告错误]))", "0");
		line = Regex.Replace(line, @"(?<=^|\s)[eE]\s*(?=告)", "0 警");
		line = Regex.Replace(line, @"[已己]\s*[成]?\s*力\s*生\s*成", "已成功生成");
		line = Regex.Replace(line, @"警\s*[！!]\s*告", "警告");
		line = Regex.Replace(line, @"警\s*叾", "警告");
		line = Regex.Replace(line, @"警\s*舌", "警告");
		line = Regex.Replace(line, @"(?<=^|\s)[宀冖]\x20*[口凵](?=[\s，,。.]|$)", "警告");
		line = Regex.Replace(line, @"^[宀冖曰日]\s*[口凵]$", "警告");
		line = Regex.Replace(line, @"^土\s*[.．·]$", "警告");
		line = Regex.Replace(line, @"[．.·]\s*叾", "警");
		line = Regex.Replace(line, @"亻\s*[訁言]", "信");
		line = Regex.Replace(line, @"[，,]\s*皂\s*[、.]?", "息");
		line = Regex.Replace(line, @"(?<=(?:^|[\s，,]))警\s*亻\s*訁\s*[，,]\s*皂\b", "警告信息");
		line = Regex.Replace(line, @"(?<=(?:^|[\s，,]))警\s*亻\s*訁", "警告信");
		line = Regex.Replace(line, @"亻\x20*自", "信");
		line = Regex.Replace(line, @"信\s*[，,]\s*皂", "信息");
		line = Regex.Replace(line, @"信\x20*皂", "信息");
		line = Regex.Replace(line, @"钅\x20*昔\x20*讠\x20*吴", "错误");
		line = Regex.Replace(line, @"钅\x20*昔\x20*误", "错误");
		line = Regex.Replace(line, @"昔\x20*讠\x20*吴", "错误");
		line = Regex.Replace(line, @"昔\x20*误", "错误");
		line = Regex.Replace(line, @"钅\x20*嘏", "错");
		line = Regex.Replace(line, @"钅\x20*昔", "错");
		line = Regex.Replace(line, @"钅\x20*吴", "错误");
		line = Regex.Replace(line, @"讠\x20*吴", "误");
		line = Regex.Replace(line, @"讠\x20*引", "误");
		line = Regex.Replace(line, @"鼕\x20*告", "警告");
		line = Regex.Replace(line, @"(?<=\b\d+\s*)鼕(?=[\s，,个项]|$)", "警告");
		line = Regex.Replace(line, @"(?<=(?:^|[\s，,]))\b(\d+)\s*告(?=[\s，,])", "$1 警告");
		line = Regex.Replace(line, @"(?<=^|\s)土(?=\s*\d+\s*错\s*误)", "0 警告，");
		line = Regex.Replace(line, @"(?<=^|\s)土\s*(?=\d+\s*个?错)", "0 警告，");
		line = Regex.Replace(line, @"(?<=(?:[，,]\s*)?\b\d+\s*个?\s*)误(?=[\s。.]|$)", "错误");
		line = Regex.Replace(line, @"(?<=[，,]\s*)误(?=[\s。.]|$)", "0 错误");
		line = Regex.Replace(line, @"(?<=[，,]\s*)0\s*误(?=[\s。.]|$)", "0 错误");

		// B. 常见界面交互词部首修复 (取消、测试、设置、代码、终端等)
		line = Regex.Replace(line, @"快\s*捷\s*[撻撻建]", "快捷键");
		line = Regex.Replace(line, @"取\x20*氵\x20*肖", "取消");
		line = Regex.Replace(line, @"\b已\s*消\b", "已取消");
		line = Regex.Replace(line, @"(?<=^|\s)已\s*消(?=[\s，,。.]|$)", "已取消");
		line = Regex.Replace(line, @"氵\x20*肖", "消");
		line = Regex.Replace(line, @"测\x20*讠\x20*式", "测试");
		line = Regex.Replace(line, @"讠\x20*式", "试");
		line = Regex.Replace(line, @"设\x20*讠\x20*殳", "设置");
		line = Regex.Replace(line, @"讠\x20*殳", "设");
		line = Regex.Replace(line, @"讠\x20*十", "计");
		line = Regex.Replace(line, @"鼠\x20*木\x20*示", "鼠标");
		line = Regex.Replace(line, @"木\x20*示", "标");
		line = Regex.Replace(line, @"面\x20*木\x20*反", "面板");
		line = Regex.Replace(line, @"木\x20*反", "板");
		line = Regex.Replace(line, @"文\x20*木\x20*当", "文档");
		line = Regex.Replace(line, @"木\x20*当", "档");
		line = Regex.Replace(line, @"代\x20*石\x20*马", "代码");
		line = Regex.Replace(line, @"石\x20*马", "码");
		line = Regex.Replace(line, @"终\x20*立\x20*耑", "终端");
		line = Regex.Replace(line, @"立\x20*耑", "端");
		line = Regex.Replace(line, @"系\x20*纟\x20*充", "系统");
		line = Regex.Replace(line, @"纟\x20*充", "统");
		line = Regex.Replace(line, @"编\x20*纟\x20*扁", "编译");
		line = Regex.Replace(line, @"缤\s*译", "编译");
		line = Regex.Replace(line, @"纟\x20*扁", "编");
		line = Regex.Replace(line, @"讠\x20*泽", "译");

		// C. 通用偏旁拼合字典 (言字旁、三点水、木字旁、口字旁、提手旁、禾木旁、绞丝旁等)
		line = Regex.Replace(line, @"讠\x20*成", "诚");
		line = Regex.Replace(line, @"讠\x20*吾", "语");
		line = Regex.Replace(line, @"讠\x20*论", "论");
		line = Regex.Replace(line, @"讠\x20*言", "誉");
		line = Regex.Replace(line, @"讠\x20*正", "证");
		line = Regex.Replace(line, @"讠\x20*果", "课");
		line = Regex.Replace(line, @"讠\x20*卖", "读");
		line = Regex.Replace(line, @"讠\x20*周", "调");
		line = Regex.Replace(line, @"讠\x20*平", "评");
		line = Regex.Replace(line, @"讠\x20*司", "词");
		line = Regex.Replace(line, @"讠\x20*射", "谢");
		line = Regex.Replace(line, @"氵\x20*台", "治");
		line = Regex.Replace(line, @"氵\x20*去", "法");
		line = Regex.Replace(line, @"氵\x20*每", "海");
		line = Regex.Replace(line, @"氵\x20*青", "清");
		line = Regex.Replace(line, @"氵\x20*吉", "洁");
		line = Regex.Replace(line, @"木\x20*每", "梅");
		line = Regex.Replace(line, @"木\x20*寸", "村");
		line = Regex.Replace(line, @"女\x20*也", "她");
		line = Regex.Replace(line, @"口\x20*合", "哈");
		line = Regex.Replace(line, @"口\x20*马", "吗");
		line = Regex.Replace(line, @"口\x20*巴", "吧");
		line = Regex.Replace(line, @"日\x20*月", "明");
		line = Regex.Replace(line, @"土\x20*也", "地");
		line = Regex.Replace(line, @"扌\x20*安", "按");
		line = Regex.Replace(line, @"扌\x20*丁", "打");
		line = Regex.Replace(line, @"扌\x20*包", "抱");
		line = Regex.Replace(line, @"禾\x20*中", "种");
		line = Regex.Replace(line, @"纟\x20*吉", "结");
		line = Regex.Replace(line, @"纟\x20*工", "红");
		line = Regex.Replace(line, @"纟\x20*田", "细");
		line = Regex.Replace(line, @"纟\x20*及", "级");

		// 7. 移除汉字与汉字之间的空格 (如 功 能 方 向 -> 功能方向)
		if (removeCjkSpaces)
		{
			line = Regex.Replace(line, @"(?<=[\u4e00-\u9fa5\u3400-\u4dbf])\x20+(?=[\u4e00-\u9fa5\u3400-\u4dbf])", "");
		}

		// 8. 移除中文标点符号两侧的多余空格 (如 模式 ， 轻点 -> 模式，轻点)
		line = Regex.Replace(line, @"\x20+(?=[，、。！？；：）》】”’])", "");
		line = Regex.Replace(line, @"(?<=[，、。！？；：（《【“‘])\x20+", "");

		// 9. 压缩连续多余空格为单个空格
		line = Regex.Replace(line, @"[ ]{2,}", " ");

		return line.Trim();
	}

	/// <summary>
	/// 对双联/多联平铺识别出的重复文本进行折叠去重。
	/// 支持按行折叠、空格/制表符分隔序列折叠及紧凑重复折叠，若未检测到重复则安全返回原文本。
	/// </summary>
	public static string CollapseTiledDuplicates(string rawText, int copies = 2)
	{
		if (string.IsNullOrWhiteSpace(rawText)) return rawText;

		string text = rawText.Trim();

		// 多行完全重复检测 (如行 0 == 行 1 == 行 2)
		string[] lines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
		if (lines.Length == 2 && string.Equals(lines[0].Trim(), lines[1].Trim(), StringComparison.OrdinalIgnoreCase))
		{
			return CollapseTiledDuplicates(lines[0].Trim(), copies);
		}
		if (lines.Length == 3 && string.Equals(lines[0].Trim(), lines[1].Trim(), StringComparison.OrdinalIgnoreCase) &&
		    string.Equals(lines[1].Trim(), lines[2].Trim(), StringComparison.OrdinalIgnoreCase))
		{
			return CollapseTiledDuplicates(lines[0].Trim(), copies);
		}

		List<string> collapsedLines = new List<string>(lines.Length);
		foreach (var line in lines)
		{
			string trimmedLine = line.Trim();
			if (string.IsNullOrEmpty(trimmedLine))
			{
				collapsedLines.Add(line);
				continue;
			}

			// 模式 1：正则匹配由空白/制表符分隔的重复子句：^(.+?)(?:[\s\t]+\1)+$
			var match = Regex.Match(trimmedLine, @"^(.+?)(?:[\s\t]+\1)+$", RegexOptions.Singleline);
			if (match.Success && !string.IsNullOrWhiteSpace(match.Groups[1].Value))
			{
				collapsedLines.Add(match.Groups[1].Value.Trim());
				continue;
			}

			// 模式 2：词元对称二等分/三等分对比 (容忍词元内部空格变化)
			var tokens = trimmedLine.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
			if (tokens.Length >= 2 && tokens.Length % 2 == 0)
			{
				int half = tokens.Length / 2;
				bool halfMatch = true;
				for (int i = 0; i < half; i++)
				{
					if (!string.Equals(tokens[i], tokens[i + half], StringComparison.OrdinalIgnoreCase))
					{
						halfMatch = false;
						break;
					}
				}
				if (halfMatch)
				{
					collapsedLines.Add(string.Join(" ", tokens.Take(half)));
					continue;
				}
			}
			if (tokens.Length >= 3 && tokens.Length % 3 == 0)
			{
				int oneThird = tokens.Length / 3;
				bool thirdMatch = true;
				for (int i = 0; i < oneThird; i++)
				{
					if (!string.Equals(tokens[i], tokens[i + oneThird], StringComparison.OrdinalIgnoreCase) ||
					    !string.Equals(tokens[i], tokens[i + oneThird * 2], StringComparison.OrdinalIgnoreCase))
					{
						thirdMatch = false;
						break;
					}
				}
				if (thirdMatch)
				{
					collapsedLines.Add(string.Join(" ", tokens.Take(oneThird)));
					continue;
				}
			}

			// 模式 3：无空格直接字符重复对半/三分折叠 (如 "警告警告" -> "警告", "错错错" -> "错")
			if (trimmedLine.Length >= 2 && trimmedLine.Length % 2 == 0)
			{
				int halfLen = trimmedLine.Length / 2;
				string firstHalf = trimmedLine.Substring(0, halfLen);
				string secondHalf = trimmedLine.Substring(halfLen);
				if (string.Equals(firstHalf, secondHalf, StringComparison.OrdinalIgnoreCase))
				{
					collapsedLines.Add(firstHalf);
					continue;
				}
			}
			if (trimmedLine.Length >= 3 && trimmedLine.Length % 3 == 0)
			{
				int oneThird = trimmedLine.Length / 3;
				string s1 = trimmedLine.Substring(0, oneThird);
				string s2 = trimmedLine.Substring(oneThird, oneThird);
				string s3 = trimmedLine.Substring(oneThird * 2, oneThird);
				if (string.Equals(s1, s2, StringComparison.OrdinalIgnoreCase) &&
				    string.Equals(s1, s3, StringComparison.OrdinalIgnoreCase))
				{
					collapsedLines.Add(s1);
					continue;
				}
			}

			collapsedLines.Add(trimmedLine);
		}

		return string.Join("\r\n", collapsedLines);
	}
}
