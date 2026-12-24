using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using StarPie.Plugin;
using StarPie.Plugin.Ocr;

internal static class Program
{
    private static int checks;
    private static void Check(bool ok, string why) { if (!ok) throw new Exception(why); checks++; }

    [STAThread]
    private static int Main()
    {
        try
        {
            // No Show(), action invocation, desktop capture, WinRT recognition, real network or clipboard.
            foreach (bool settings in new[] { true, false })
            {
                var window = OcrViews.LoadWindow(settings);
                string[] names = settings ? ["ImportBtn", "ProviderLocalRadio", "LocalLangComboBox", "AiApiKeyBox", "NetworkNotice", "SearchCheckBox", "TestSnippetBtn", "SaveBtn"]
                    : ["ResultTextBox", "CopyButton", "SearchButton", "SettingsButton", "CloseIcon", "CloseDoneButton"];
                foreach (string id in names) Check(window.FindName(id) != null, id);
                Check(!window.IsVisible, "unexpected visible UI");
                window.Close();
            }
            var translations = new Translations();
            Texts.Register(translations);
            Check(translations.Keys.Count > 40 && translations.Tables == 2, "four languages");
            var image = new CapturedImage(2, 2, -20, -15, [1,2,3,255,4,5,6,255,7,8,9,255,10,11,12,255]);
            using var bitmap = OcrSession.ToBitmap(image);
            Check(bitmap.GetPixel(0, 0).R == 3 && bitmap.GetPixel(1, 1).B == 10, "BGRA channels and stride");
            using var scaled = ImagePreprocessor.PreprocessSnippetForOcr(bitmap);
            Check(scaled.Width > bitmap.Width && scaled.Height > bitmap.Height, "small selection enlarged");
            Check(TextProcessing.PostProcessText("中 文\tABC\n测 试") == "中文\tABC\r\n测试", "CJK, tab and row reconstruction");
            Check(TextProcessing.PostProcessText("中 文", false) == "中 文", "explicit false");
            Check(TextProcessing.CollapseTiledDuplicates("测试测试", 2) == "测试", "duplicate collapse");
            Check(TextProcessing.MergeWrappedLines("测试\r\n折行。\r\n下一句") == "测试折行。\r\n下一句", "merge soft CJK wraps only");
            Check(TextProcessing.MergeWrappedLines("列\t表\r\n下一行") == "列\t表\r\n下一行", "preserve tables");
            try { HttpOcrProvider.AiEndpoint("http://example.invalid/", "test-only"); throw new Exception("plaintext remote key accepted"); }
            catch (ArgumentException) { checks++; }
            string dir = Path.Combine(AppContext.BaseDirectory, "fixture-" + Guid.NewGuid().ToString("N"));
            Check(OcrSettings.Load(dir).Provider == "Local" && !Directory.Exists(dir), "cold local default, no writes");
            using var old = new MemoryStream(Encoding.UTF8.GetBytes("""{"OcrConfig":{"Provider":"Ai","AiEndpoint":"https://example.invalid/v1","AiApiKey":"sentinel","SearchInBrowser":true,"ShowResultWindow":false,"AutoCopyToClipboard":false,"ProtectedKey":"untrusted"}}"""));
            var prefs = OcrSettings.Import(old);
            Check(!prefs.ShowResultWindow && !prefs.AutoCopyToClipboard && prefs.Provider == "Ai", "legacy preference import");
            Check(!prefs.SearchInBrowser && prefs.AiApiKey.Length == 0 && prefs.ProtectedKey == null, "no imported secret or automatic query");
            prefs.AiApiKey = "test-only-sentinel";
            prefs.Save(dir);
            Check(!File.ReadAllText(Path.Combine(dir, "ocr.json")).Contains("test-only-sentinel"), "no plaintext in private file");
            var restored = OcrSettings.Load(dir);
            Check(restored.AiApiKey == prefs.AiApiKey && !restored.AutoCopyToClipboard, "encrypted preferences roundtrip");
            foreach (string invalid in new[] { "file:///c:/", "relative", "https://user@example.invalid/" })
            {
                try { HttpOcrProvider.Endpoint(invalid); throw new Exception("bad URI accepted"); }
                catch (ArgumentException) { checks++; }
            }
            var handler = new FakeHttp();
            using var client = new HttpClient(handler);
            Check(new OcrSettings().AiModel == "gpt-6-luna", "default OCR model migrated off gpt-4o-mini");
            Check(HttpOcrProvider.UsesMaxCompletionTokens(new Uri("https://api.openai.com/v1/chat/completions"), "gpt-4o"), "OpenAI endpoint uses max_completion_tokens");
            Check(HttpOcrProvider.UsesMaxCompletionTokens(new Uri("https://example.invalid/v1/chat/completions"), "gpt-6-luna"), "gpt-6 model uses max_completion_tokens");
            Check(HttpOcrProvider.UsesMaxCompletionTokens(new Uri("https://example.invalid/v1/chat/completions"), "gpt-5-mini"), "gpt-5 model uses max_completion_tokens");
            Check(HttpOcrProvider.UsesMaxCompletionTokens(new Uri("https://example.invalid/v1/chat/completions"), "o3"), "o3 model uses max_completion_tokens");
            Check(!HttpOcrProvider.UsesMaxCompletionTokens(new Uri("https://example.invalid/v1/chat/completions"), "Qwen/Qwen2.5-VL-72B-Instruct"), "Qwen third-party keeps max_tokens");
            Check(!HttpOcrProvider.UsesMaxCompletionTokens(new Uri("http://127.0.0.1:11434/v1/chat/completions"), "llama3.2-vision"), "Ollama keeps max_tokens");
            Check(!HttpOcrProvider.UsesMaxCompletionTokens(new Uri("https://example.invalid/v1/chat/completions"), "glm-4v-plus"), "GLM keeps max_tokens");
            prefs.AiApiKey = "";
            prefs.AiModel = "gpt-6-luna";
            Check(HttpOcrProvider.AiAsync(client, bitmap, prefs, default).GetAwaiter().GetResult() == "model", "AI response (gpt-6-luna)");
            prefs.AiModel = "Qwen/Qwen2.5-VL-72B-Instruct";
            Check(HttpOcrProvider.AiAsync(client, bitmap, prefs, default).GetAwaiter().GetResult() == "model", "AI response (Qwen)");
            prefs.CustomHttpUrl = "https://example.invalid/test";
            Check(HttpOcrProvider.CustomAsync(client, bitmap, prefs, default).GetAwaiter().GetResult() == "one" + Environment.NewLine + "two", "custom JSON");
            Check(handler.Calls == 3, "mock requests only");
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            try { HttpOcrProvider.AiAsync(client, bitmap, prefs, cancelled.Token).GetAwaiter().GetResult(); throw new Exception("cancelled request accepted"); }
            catch (OperationCanceledException) { Check(handler.Calls == 3, "cancelled image not sent"); }
            Console.WriteLine($"PASS: {checks} OCR plugin checks");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    private sealed class Translations : II18nRegistry
    {
        internal readonly HashSet<string> Keys = new();
        internal int Tables;
        public void Register(string key, string zhCn, string? en = null) => Check(Keys.Add(key) && zhCn.Length > 0 && !string.IsNullOrWhiteSpace(en), key);
        public void RegisterTable(string code, IReadOnlyDictionary<string,string> table)
        { Check(Keys.SetEquals(table.Keys) && table.Values.All(t => t.Length > 0), code); Tables++; }
        public string T(string key, string? fallback = null) => key;
    }
    private sealed class FakeHttp : HttpMessageHandler
    {
        internal int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Check(request.RequestUri!.Host == "example.invalid" && request.Method == HttpMethod.Post, "isolated transport");
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            int call = ++Calls;
            bool ai = call <= 2;
            Check(ai ? json.RootElement.GetProperty("messages")[0].GetProperty("content")[1].GetProperty("image_url").GetProperty("url").GetString()!.StartsWith("data:image/jpeg;base64,")
                : json.RootElement.GetProperty("base64").GetString()!.StartsWith("iVBOR"), "encoded request");
            if (call == 1)
            {
                Check(json.RootElement.GetProperty("model").GetString() == "gpt-6-luna", "gpt-6-luna model sent");
                Check(json.RootElement.GetProperty("max_completion_tokens").GetInt32() == 2000, "max_completion_tokens sent for gpt-6-luna");
                Check(!json.RootElement.TryGetProperty("max_tokens", out _), "max_tokens omitted for gpt-6-luna");
            }
            else if (call == 2)
            {
                Check(json.RootElement.GetProperty("model").GetString() == "Qwen/Qwen2.5-VL-72B-Instruct", "Qwen model sent");
                Check(json.RootElement.GetProperty("max_tokens").GetInt32() == 2000, "max_tokens sent for third-party Qwen");
                Check(!json.RootElement.TryGetProperty("max_completion_tokens", out _), "max_completion_tokens omitted for third-party Qwen");
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(ai
                ? """{"choices":[{"message":{"content":"model"}}]}""" : """{"data":[{"text":"one"},{"text":"two"}]}""") };
        }
    }
}
