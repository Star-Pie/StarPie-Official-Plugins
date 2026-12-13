using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StarPie.Plugin.Ocr;

internal sealed class OcrSettings
{
    public string Provider { get; set; } = "Local";
    public string LocalLanguage { get; set; } = "zh-Hans";
    public string AiEndpoint { get; set; } = "https://api.openai.com/v1";
    public string AiModel { get; set; } = "gpt-4o-mini";
    public string AiPromptMode { get; set; } = "text";
    public string CustomHttpUrl { get; set; } = "http://127.0.0.1:1224/api/ocr";
    public bool AutoCopyToClipboard { get; set; } = true;
    public bool ShowResultWindow { get; set; } = true;
    public bool SearchInBrowser { get; set; }
    public bool MergeLines { get; set; } = true;
    public bool RemoveSpacesBetweenCjk { get; set; } = true;
    [JsonIgnore] public string AiApiKey { get; set; } = "";
    public string? ProtectedKey { get; set; }

    internal static OcrSettings Import(Stream stream)
    {
        using var json = JsonDocument.Parse(stream, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        foreach (var property in json.RootElement.EnumerateObject())
        {
            if (!property.Name.Equals("OcrConfig", StringComparison.OrdinalIgnoreCase)) continue;
            var settings = property.Value.Deserialize(OcrJson.Default.OcrSettings) ?? throw new InvalidDataException();
            // User-selected legacy files are untrusted: never import credentials or silently opt into online search.
            settings.ProtectedKey = null;
            settings.SearchInBrowser = false;
            if (settings.Provider is not ("Ai" or "Custom")) settings.Provider = "Local";
            return settings;
        }
        throw new InvalidDataException();
    }

    internal static OcrSettings Load(string directory)
    {
        string path = Path.Combine(directory, "ocr.json");
        if (!File.Exists(path)) return new();
        var settings = JsonSerializer.Deserialize(File.ReadAllBytes(path), OcrJson.Default.OcrSettings) ?? throw new InvalidDataException();
        if (settings.ProtectedKey is { Length: > 0 } encrypted)
        {
            try
            {
                var bytes = ProtectedData.Unprotect(Convert.FromBase64String(encrypted), null, DataProtectionScope.CurrentUser);
                try { settings.AiApiKey = Encoding.UTF8.GetString(bytes); }
                finally { CryptographicOperations.ZeroMemory(bytes); }
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException) { settings.KeyUnavailable = true; }
        }
        return settings;
    }

    [JsonIgnore] internal bool KeyUnavailable { get; private set; }

    internal void Save(string directory)
    {
        if (Provider == "Ai") HttpOcrProvider.AiEndpoint(AiEndpoint, AiApiKey);
        if (Provider == "Custom") HttpOcrProvider.Endpoint(CustomHttpUrl);
        var bytes = Encoding.UTF8.GetBytes(AiApiKey);
        try
        {
            ProtectedKey = bytes.Length == 0 ? null : Convert.ToBase64String(ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser));
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "ocr.json");
        string temp = path + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this, OcrJson.Default.OcrSettings));
        File.Move(temp, path, true);
    }
}

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, WriteIndented = true)]
[JsonSerializable(typeof(OcrSettings))]
internal partial class OcrJson : JsonSerializerContext { }
