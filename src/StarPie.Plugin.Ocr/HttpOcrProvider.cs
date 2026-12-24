using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace StarPie.Plugin.Ocr;

internal static class HttpOcrProvider
{
    internal static Uri Endpoint(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.UserInfo) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)) throw new ArgumentException();
        return uri;
    }

    // Remote credentials require TLS. A loopback endpoint can serve a local model without TLS.
    internal static Uri AiEndpoint(string value, string key)
    {
        Uri endpoint = Endpoint(value);
        if (!string.IsNullOrWhiteSpace(key) && !endpoint.IsLoopback && endpoint.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException();
        return endpoint;
    }

    internal static HttpClient CreateClient() => new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = TimeSpan.FromSeconds(25), MaxResponseContentBufferSize = 4 * 1024 * 1024 };

    internal static bool UsesMaxCompletionTokens(Uri endpoint, string model)
    {
        string host = endpoint.Host;
        if (host.Equals("api.openai.com", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".openai.com", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".openai.azure.com", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return model.StartsWith("gpt-6", StringComparison.OrdinalIgnoreCase) ||
               model.StartsWith("gpt-5", StringComparison.OrdinalIgnoreCase) ||
               model.StartsWith("o1", StringComparison.OrdinalIgnoreCase) ||
               model.StartsWith("o3", StringComparison.OrdinalIgnoreCase) ||
               model.StartsWith("o4", StringComparison.OrdinalIgnoreCase);
    }

	/// <summary>2. OpenAI 兼容 / 本地 Ollama 多模态视觉模型 API</summary>
	internal static async Task<string> AiAsync(HttpClient client, Bitmap bmp, OcrSettings config, CancellationToken token)
	{
		string endpoint = config.AiEndpoint?.Trim() ?? "https://api.openai.com/v1";
		if (!endpoint.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
		{
			endpoint = endpoint.TrimEnd('/') + "/chat/completions";
		}

		token.ThrowIfCancellationRequested();
		Uri requestUri = AiEndpoint(endpoint, config.AiApiKey);
		string model = string.IsNullOrWhiteSpace(config.AiModel) ? "gpt-6-luna" : config.AiModel.Trim();
		string base64Image;
		using (MemoryStream ms = new MemoryStream())
		{
			bmp.Save(ms, ImageFormat.Jpeg);
			base64Image = Convert.ToBase64String(ms.ToArray());
		}

		string prompt = config.AiPromptMode switch
		{
			"latex" => "请提取图片中的全部数学公式与文字，将数学公式转换为标准 LaTeX 格式（如 $$...$$ 或 $...$）。仅输出公式与文本，不要包含多余开场白。",
			"markdown" => "请提取图片中的文字与表格结构，将表格转换为标准 Markdown 表格格式。不要包含多余寒暄。",
			"translate" => "请提取图片中的文字并直接翻译为流畅的简体中文。仅输出翻译结果。",
			_ => "请精确提取图片中的全部文字。保持原有行结构，不要包含任何前缀或解释说明。"
		};

        // Avoid caching plugin-owned anonymous types in the host JSON reflection cache.
        using var payload = new MemoryStream();
        using (var writer = new Utf8JsonWriter(payload))
        {
            writer.WriteStartObject();
            writer.WriteString("model", model);
            writer.WriteStartArray("messages");
            writer.WriteStartObject();
            writer.WriteString("role", "user");
            writer.WriteStartArray("content");
            writer.WriteStartObject();
            writer.WriteString("type", "text");
            writer.WriteString("text", prompt);
            writer.WriteEndObject();
            writer.WriteStartObject();
            writer.WriteString("type", "image_url");
            writer.WriteStartObject("image_url");
            writer.WriteString("url", $"data:image/jpeg;base64,{base64Image}");
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteNumber(UsesMaxCompletionTokens(requestUri, model) ? "max_completion_tokens" : "max_tokens", 2000);
            writer.WriteEndObject();
        }

		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, requestUri);
		if (!string.IsNullOrWhiteSpace(config.AiApiKey))
		{
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.AiApiKey.Trim());
		}
		request.Content = new ByteArrayContent(payload.GetBuffer(), 0, (int)payload.Length);
		request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

		using HttpResponseMessage response = await client.SendAsync(request, token);
		string responseJson = await response.Content.ReadAsStringAsync(token);

		if (!response.IsSuccessStatusCode)
		{
			throw new HttpRequestException("OCR provider rejected the request.");
		}

		using JsonDocument doc = JsonDocument.Parse(responseJson);
		if (doc.RootElement.TryGetProperty("choices", out JsonElement choices) && choices.GetArrayLength() > 0)
		{
			JsonElement firstChoice = choices[0];
			if (firstChoice.TryGetProperty("message", out JsonElement message) && message.TryGetProperty("content", out JsonElement content))
			{
				return content.GetString()?.Trim() ?? "";
			}
		}

		throw new InvalidDataException();
	}

	/// <summary>3. 自定义 HTTP 私有化 OCR (PaddleOCR / Umi-OCR)</summary>
	internal static async Task<string> CustomAsync(HttpClient client, Bitmap bmp, OcrSettings config, CancellationToken token)
	{
		string url = config.CustomHttpUrl?.Trim() ?? "http://127.0.0.1:1224/api/ocr";
		using MemoryStream ms = new MemoryStream();
		bmp.Save(ms, ImageFormat.Png);
		string base64 = Convert.ToBase64String(ms.ToArray());

		var requestJson = "{\"base64\":\"" + base64 + "\"}";
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Endpoint(url))
		{
			Content = new StringContent(requestJson, Encoding.UTF8, "application/json")
		};

		using HttpResponseMessage resp = await client.SendAsync(req, token);
		string resText = await resp.Content.ReadAsStringAsync(token);
		if (!resp.IsSuccessStatusCode)
		{
			throw new HttpRequestException("OCR provider rejected the request.");
		}

		try
		{
			using JsonDocument doc = JsonDocument.Parse(resText);
			if (doc.RootElement.TryGetProperty("data", out JsonElement data))
			{
				if (data.ValueKind == JsonValueKind.String) return data.GetString() ?? "";
				if (data.ValueKind == JsonValueKind.Array)
				{
					StringBuilder sb = new StringBuilder();
					foreach (var item in data.EnumerateArray())
					{
						if (item.TryGetProperty("text", out JsonElement txt)) sb.AppendLine(txt.GetString());
					}
					return sb.ToString().TrimEnd();
				}
			}
		}
		catch
		{
		}

		return resText;
	}
}
