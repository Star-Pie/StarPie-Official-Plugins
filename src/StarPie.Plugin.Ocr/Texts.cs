
namespace StarPie.Plugin.Ocr;

internal static class Texts
{
    internal static void Register(II18nRegistry i18n)
    {
        var tw = new Dictionary<string, string>();
        var ja = new Dictionary<string, string>();
        void Add(string key, string cn, string traditional, string en, string japanese)
        {
            i18n.Register(key, cn, en);
            tw.Add(key, traditional);
            ja.Add(key, japanese);
        }
        Add("ActionTypeOcrShort", "截屏识字 (OCR)", "截圖識字 (OCR)", "Screen OCR", "画面OCR");
        Add("OcrCardTitle", "OCR 截屏文字识别与智能接口配置", "OCR 截圖文字辨識與智慧介面配置", "OCR Text Recognition & AI Model Setup", "OCR 画面文字認識と AI モデル設定");
        Add("OcrBadgeLocalEngine", "Windows 本地离线引擎", "Windows 本地離線引擎", "Windows Local OCR", "Windows ローカルOCR");
        Add("BtnConfigOcr", "⚙️ 配置接口与模型...", "⚙️ 配置介面與模型...", "⚙️ Setup Engine & API...", "⚙️ エンジンとAPI設定...");
        Add("OcrDialogTitle", "StarPie - OCR 截屏文字识别与智能接口设置", "StarPie - OCR 螢幕截圖文字識別與智慧介面設定", "StarPie - OCR Text Recognition & Engine Settings", "StarPie - OCR 画面文字認識＆エンジン設定");
        Add("OcrDialogHeader", "OCR 截屏文字识别与接口配置", "OCR 螢幕截圖文字識別與介面設定", "OCR Text Recognition & API Setup", "OCR 画面文字認識とAPI設定");
        Add("OcrDialogSubtitle", "支持 Windows 本地原生引擎、AI 视觉多模态大模型与私有化 HTTP 接口", "支援 Windows 本機原生引擎、AI 視覺多模態大模型與私有化 HTTP 介面", "Supports Windows Native OCR, Vision LLMs, and Private HTTP APIs", "Windows ネイティブ、AI ビジョン LLM、プライベート HTTP をサポート");
        Add("OcrProviderSection", "识别引擎服务商 (Provider):", "識別引擎服務商 (Provider):", "Recognition Engine Provider:", "認識エンジンプロバイダー:");
        Add("OcrProviderLocal", "🖥️ 本地离线引擎", "🖥️ 本機離線引擎", "🖥️ Local Offline Engine", "🖥️ ローカルオフライン");
        Add("OcrProviderAi", "🤖 AI 视觉大模型", "🤖 AI 視覺大模型", "🤖 AI Vision LLM", "🤖 AI ビジョンモデル");
        Add("OcrProviderCustom", "🌐 自定义 HTTP", "🌐 自訂 HTTP", "🌐 Custom HTTP", "🌐 カスタム HTTP");
        Add("OcrLocalTitle", "🖥️ Windows 10/11 本地原生 OCR (Windows.Media.Ocr)", "🖥️ Windows 10/11 本機原生 OCR (Windows.Media.Ocr)", "🖥️ Windows 10/11 Native OCR (Windows.Media.Ocr)", "🖥️ Windows 10/11 ネイティブ OCR (Windows.Media.Ocr)");
        Add("OcrLocalDesc", "• 原生离线硬件加速，零延迟 (~15ms)，完全不上云，极致保护本地隐私安全。", "• 原生離線硬體加速，零延遲 (~15ms)，完全不上雲，極致保護本機隱私安全。", "• Native hardware acceleration, ~15ms latency, 100% offline, maximum privacy protection.", "• ネイティブHW加速、低遅延 (~15ms)、クラウド非送信でローカルプライバシーを完全保護。");
        Add("OcrPriorityLang", "优先识别语言:", "優先識別語言:", "Priority Language:", "優先認識言語:");
        Add("OcrLocalAlertNoLang", "⚠️ 当前系统未安装本地 OCR 语言包", "⚠️ 目前系統未安裝本機 OCR 語言套件", "⚠️ Local OCR language pack is not installed on this system", "⚠️ システムにローカル OCR 言語パックがインストールされていません");
        Add("OcrBtnOpenFeatures", "打开系统功能", "開啟系統功能", "Open System Features", "システム機能を開く");
        Add("OcrAiTitle", "🤖 OpenAI 兼容多模态视觉模型 (Vision LLM)", "🤖 OpenAI 相容多模態視覺模型 (Vision LLM)", "🤖 OpenAI-Compatible Vision LLM", "🤖 OpenAI 互換マルチモーダルビジョン (Vision LLM)");
        Add("OcrAiDesc", "• 支持 OpenAI、硅基流动、Ollama、智谱 GLM、DeepSeek-VL 等多模态视觉端点。", "• 支援 OpenAI、矽基流動、Ollama、智譜 GLM、DeepSeek-VL 等多模態視覺端點。", "• Supports OpenAI, SiliconFlow, Ollama, Zhipu GLM, DeepSeek-VL, and other vision endpoints.", "• OpenAI、SiliconFlow、Ollama、Zhipu GLM、DeepSeek-VL などのビジョンエンドポイントに対応。");
        Add("OcrAiEndpoint", "API 端点:", "API 端點:", "API Endpoint:", "API エンドポイント:");
        Add("OcrAiApiKey", "API Key:", "API Key:", "API Key:", "API キー:");
        Add("OcrAiModel", "模型名称:", "模型名稱:", "Model Name:", "モデル名:");
        Add("OcrAiModelPresetDefault", "预设模型...", "預設模型...", "Preset Models...", "プリセットモデル...");
        Add("OcrAiModelPresetGpt", "GPT-4o Mini (推荐)", "GPT-4o Mini (推薦)", "GPT-4o Mini (Recommended)", "GPT-4o Mini (推奨)");
        Add("OcrAiModelPresetQwen", "通义千问 Qwen2.5-VL", "通義千問 Qwen2.5-VL", "Qwen2.5-VL", "Qwen2.5-VL");
        Add("OcrAiModelPresetOllama", "Ollama Llama 3.2 Vision", "Ollama Llama 3.2 Vision", "Ollama Llama 3.2 Vision", "Ollama Llama 3.2 Vision");
        Add("OcrAiModelPresetZhipu", "智谱 GLM-4V", "智譜 GLM-4V", "Zhipu GLM-4V", "Zhipu GLM-4V");
        Add("OcrAiPromptMode", "输出解析模式:", "輸出解析模式:", "Output Mode:", "出力解析モード:");
        Add("OcrAiPromptText", "纯文本提取 (保持原排版)", "純文字擷取 (保持原排版)", "Plain Text (Preserve Layout)", "プレーンテキスト抽出 (レイアウト保持)");
        Add("OcrAiPromptLatex", "LaTeX 数学公式还原 ($$...$$)", "LaTeX 數學公式還原 ($$...$$)", "LaTeX Math Formulas ($$...$$)", "LaTeX 数式復元 ($$...$$)");
        Add("OcrAiPromptMarkdown", "Markdown 表格与结构还原", "Markdown 表格與結構還原", "Markdown Tables & Formatting", "Markdown テーブル・構造復元");
        Add("OcrAiPromptTranslate", "自动多语言智能互译 (Smart Translation)", "自動多語言智能互譯 (Smart Translation)", "Smart Multi-Language Translation", "スマート多言語自動翻訳");
        Add("OcrCustomTitle", "🌐 自定义本地/内网 HTTP OCR 微服务", "🌐 自訂本機/內部網路 HTTP OCR 微服務", "🌐 Custom Local/LAN HTTP OCR Microservice", "🌐 カスタムローカル/LAN HTTP OCR サービス");
        Add("OcrCustomDesc", "• 支持 Umi-OCR、PaddleOCR-json 等本地 HTTP 离线服务接口。", "• 支援 Umi-OCR、PaddleOCR-json 等本機 HTTP 離線服務介面。", "• Supports local offline HTTP services like Umi-OCR and PaddleOCR-json.", "• Umi-OCR や PaddleOCR-json などのローカル HTTP サービスに対応。");
        Add("OcrCustomUrl", "服务 URL:", "服務 URL:", "Service URL:", "サービス URL:");
        Add("OcrBehaviorsSection", "识别完成后的处理行为:", "識別完成後的處理行為:", "Actions After Recognition:", "認識後の自動アクション:");
        Add("OcrBehaviorCopy", "📋 自动复制文本到剪贴板", "📋 自動複製文字到剪貼簿", "📋 Copy text to clipboard automatically", "📋 認識テキストを自動的にクリップボードにコピー");
        Add("OcrBehaviorShowWin", "🪟 弹出识别结果悬浮窗", "🪟 彈出識別結果懸浮窗", "🪟 Show recognition result popup window", "🪟 認識結果ポップアップウィンドウを表示");
        Add("OcrBehaviorRemoveSpaces", "✨ 自动去除中文词间多余空格", "✨ 自動去除中文詞間多餘空格", "✨ Remove redundant spaces between CJK words", "✨ CJK 文字間の余分な空白を自動削除");
        Add("OcrBehaviorMergeLines", "📄 智能合并断行段落", "📄 智慧合併斷行段落", "📄 Merge line breaks into paragraphs smartly", "📄 改行をインテリジェントに結合");
        Add("OcrBtnTestSnippet", "✂️ 截屏测试", "✂️ 截圖測試", "✂️ Snippet Test", "✂️ キャプチャテスト");
        Add("OcrTipTestSnippet", "直接启动全屏选区测试识别", "直接啟動全螢幕選區測試識別", "Launch area selection to test recognition directly", "範囲選択を起動して認識をテスト");
        Add("OcrBtnTestConn", "⚡ 测试接口", "⚡ 測試介面", "⚡ Test Connection", "⚡ 接続テスト");
        Add("OcrTipTestConn", "测试当前所选引擎的连通性", "測試目前所選引擎的連通性", "Test connection of the currently selected engine", "選択中エンジンの接続性をテスト");
        Add("OcrBtnCancel", "取消", "取消", "Cancel", "キャンセル");
        Add("OcrBtnSave", "保存并生效", "儲存並生效", "Save & Apply", "保存して適用");
        Add("OcrMsgTesting", "⏳ 测试中...", "⏳ 測試中...", "⏳ Testing...", "⏳ テスト中...");
        Add("OcrMsgLocalReady", "✓ 本地语言包已就绪，支持原生极速识别", "✓ 本機語言套件已就緒，支援原生極速識別", "✓ Local language pack is ready for instant native recognition", "✓ ローカル言語パック準備完了、高速認識に対応");
        Add("OcrMsgLocalNotInstalled", "⚠️ 当前语言 [{0}] 未安装，可用语言包数: {1}", "⚠️ 目前語言 [{0}] 未安裝，可用語言套件數: {1}", "⚠️ Language [{0}] not installed, available packs: {1}", "⚠️ 言語 [{0}] は未インストールです、利用可能な言語数: {1}");
        Add("OcrMsgEndpointOk", "✓ 接口端点连通正常 (HTTP {0})", "✓ 介面端點連通正常 (HTTP {0})", "✓ Endpoint connected successfully (HTTP {0})", "✓ エンドポイント接続成功 (HTTP {0})");
        Add("OcrMsgEndpointErr", "⚠️ 端点响应异常 (HTTP {0})", "⚠️ 端點回應異常 (HTTP {0})", "⚠️ Endpoint response abnormal (HTTP {0})", "⚠️ エンドポイント応答異常 (HTTP {0})");
        Add("OcrMsgCustomOk", "✓ 微服务已连通 (HTTP {0})", "✓ 微服務已連通 (HTTP {0})", "✓ Microservice connected successfully (HTTP {0})", "✓ サービス接続成功 (HTTP {0})");
        Add("OcrMsgTestFailed", "✕ 连通失败: {0}", "✕ 連通失敗: {0}", "✕ Connection failed: {0}", "✕ 接続失敗: {0}");
        Add("OcrAlertNoAvailableLanguages", "⚠️ 系统未检测到本地 OCR 语言包。建议安装「光学字符识别」可选功能，或切换至上方「AI 视觉模型」。", "⚠️ 系統未偵測到本機 OCR 語言套件。建議安裝「光學字元辨識」選用功能，或切換至上方「AI 視覺模型」。", "⚠️ No local OCR language packs found. Please install the Windows OCR optional feature, or switch to AI Vision LLM above.", "⚠️ ローカル OCR 言語パックが見つかりません。Windows の OCR 機能をインストールするか、AI ビジョンモデルに切り替えてください。");
        Add("OcrResultTitle", "StarPie OCR 识别结果", "StarPie OCR 識別結果", "StarPie OCR Result", "StarPie OCR 認識結果");
        Add("OcrResultHeader", "StarPie OCR 文字识别结果", "StarPie OCR 文字識別結果", "StarPie OCR Text Result", "StarPie OCR テキスト認識結果");
        Add("OcrResultCharCountFmt", "提取文本 (共 {0} 字符):", "擷取文字 (共 {0} 字元):", "Extracted Text ({0} characters):", "抽出テキスト (計 {0} 文字):");
        Add("OcrResultCopiedAuto", "已自动存入系统剪贴板", "已自動存入系統剪貼簿", "Copied to clipboard automatically", "自動的にクリップボードにコピーされました");
        Add("OcrResultCopiedManual", "✓ 已重新复制到剪贴板", "✓ 已重新複製到剪貼簿", "✓ Copied to clipboard again", "✓ クリップボードに再コピーしました");
        Add("OcrResultBtnCopy", "📋 复制文本", "📋 複製文字", "📋 Copy Text", "📋 テキストをコピー");
        Add("OcrResultBtnSearch", "🔍 网页搜索", "🔍 網頁搜尋", "🔍 Web Search", "🔍 ウェブ検索");
        Add("OcrResultBtnSettings", "⚙️ 接口设置", "⚙️ 介面設定", "⚙️ OCR Settings", "⚙️ OCR 設定");
        Add("OcrResultBtnDone", "完成 [ESC]", "完成 [ESC]", "Done [ESC]", "完了 [ESC]");
        Add("about", "框选识别文字。默认离线；可选 AI 或自定义 HTTP 服务会发送选区图像。", "框選辨識文字。預設離線；選用 AI 或自訂 HTTP 服務會傳送選區影像。", "Recognize selected text offline. Optional AI or HTTP providers receive the selected image.", "選択範囲をオフラインで読み取ります。AI または HTTP を選ぶと範囲の画像を送信します。");
        Add("failed", "识别失败，请检查设置或选区大小。", "辨識失敗，請檢查設定或選區大小。", "Recognition failed. Check your settings or the selected area.", "認識できませんでした。設定と選択範囲を確認してください。");
        Add("empty", "未识别到文字。", "未辨識到文字。", "No text found.", "文字が見つかりません。");
        Add("busy", "OCR 正在运行。", "OCR 正在執行。", "OCR is already running.", "OCR は実行中です。");
        Add("saveError", "无法保存设置。请检查接口地址与数据目录。", "無法儲存設定。請檢查介面位址與資料目錄。", "Could not save settings. Check the endpoint and data folder.", "設定を保存できません。接続先とデータフォルダーを確認してください。");
        Add("import", "导入旧配置…", "匯入舊設定…", "Import old settings…", "旧設定を読み込む…");
        Add("imported", "已导入偏好，请核对地址并重新输入密钥。保存后生效。", "已匯入偏好，請核對位址並重新輸入金鑰。儲存後生效。", "Review the imported endpoint and re-enter the key before saving.", "接続先を確認し、キーを再入力して保存してください。");
        Add("badImport", "没有可用的旧 OCR 配置。", "沒有可用的舊 OCR 設定。", "No usable legacy OCR settings.", "有効な旧 OCR 設定がありません。");
        Add("search", "自动将识别文字发送至必应搜索", "自動將辨識文字傳送到 Bing 搜尋", "Automatically send recognized text to Bing Search", "認識結果を Bing 検索に自動送信する");
        Add("notCopied", "未复制", "未複製", "Not copied", "未コピー");
        Add("noKey", "密钥不可用，请重新输入。", "金鑰無法使用，請重新輸入。", "Key unavailable. Please re-enter it.", "キーを再入力してください。");
        Add("network", "选区图像会发送到下方地址，请确认可信后再使用。", "選區影像會傳送至下方位址，請先確認可信。", "The selected image will be sent to this endpoint. Use only a trusted service.", "選択範囲の画像が送信されます。信頼できる接続先のみ使用してください。");
        i18n.RegisterTable("zh-TW", tw);
        i18n.RegisterTable("ja", ja);
    }
}
