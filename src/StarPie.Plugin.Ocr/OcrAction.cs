using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace StarPie.Plugin.Ocr;

public sealed class OcrPlugin : IStarPiePlugin
{
    private readonly List<IDisposable> _tokens = new();
    public void Initialize(IPluginContext context)
    {
        if (context is not IImageCapturePluginContext capture || context is not ITextResultPluginContext results)
            throw new PluginContractException("OCR requires the host image and text services.");
        Texts.Register(context.I18n);
        var session = new OcrSession(context, capture.Images, results.TextResults);
        _tokens.Add(context.Actions.Register(new OcrAction(context, session, false)));
        _tokens.Add(context.Actions.Register(new OcrAction(context, session, true)));
        _tokens.Add(context.SettingsPage.Register(new SettingsPageDescriptor
        {
            TitleKey = "OcrCardTitle", Title = context.I18n.T("OcrCardTitle"),
            DescriptionKey = "about", Description = context.I18n.T("about"), ActionIds = ["configure", "recognize"],
        }));
    }

    public void Shutdown()
    {
        foreach (var token in _tokens) token.Dispose();
        _tokens.Clear();
    }
}

internal sealed class OcrAction(IPluginContext context, OcrSession session, bool settings) : IActionContribution
{
    private string Label => settings ? "BtnConfigOcr" : "ActionTypeOcrShort";
    public ActionDescriptor Descriptor => new()
    {
        Id = settings ? "configure" : "recognize", Kind = ActionKind.Background, TimeoutSeconds = 300,
        DisplayName = context.I18n.T(Label), DisplayNameKey = Label, DescriptionKey = "about",
        Description = context.I18n.T("about"), IconKey = "Screenshot", ShowInActionPicker = !settings,
    };
    public IReadOnlyList<ParameterField> Parameters => [];
    public string? Validate(IReadOnlyDictionary<string, string> parameters) => null;
    public string Preview(IReadOnlyDictionary<string, string> parameters) => context.I18n.T(Label);
    public Task<ActionResult> ExecuteAsync(PluginActionInput input, CancellationToken cancellationToken) =>
        session.RunAsync(settings, cancellationToken);
}

internal sealed class OcrSession(IPluginContext context, IHostImageCaptureService images, IHostTextResultService results)
{
    private int _busy;
    internal async Task<ActionResult> RunAsync(bool configure, CancellationToken token)
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0) return Notice("busy");
        try
        {
            token.ThrowIfCancellationRequested();
            if (!context.Info.HasCapability(PluginCapability.Ui)) return Notice("failed");
            OcrSettings settings;
            try { settings = OcrSettings.Load(context.DataDirectory); }
            catch when (configure) { settings = new(); }
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (configure)
                {
                    var draft = await OcrViews.ConfigureAsync(context, settings, token).ConfigureAwait(false);
                    if (draft == null) return ActionResult.Empty;
                    settings = draft; // Explicit test with the unsaved draft, never an initialization side effect.
                }
                if (settings.Provider == "Ai" && settings.KeyUnavailable) return Notice("noKey");
                if (settings.Provider != "Local" && !context.Info.HasCapability(PluginCapability.Network)) return Notice("failed");
                token.ThrowIfCancellationRequested();
                var image = await images.SelectRegionAsync(token).ConfigureAwait(false);
                if (image == null)
                {
                    if (configure) continue; // Esc during a trial returns to the unsaved draft.
                    return ActionResult.Empty;
                }
                var sw = Stopwatch.StartNew();
                var (text, engine) = await RecognizeAsync(image, settings, token).ConfigureAwait(false);
                image = null;
                token.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(text))
                {
                    if (!configure) return Notice("empty");
                    context.Notify.Notify(context.I18n.T("ActionTypeOcrShort"), context.I18n.T("empty"));
                    continue;
                }
                bool copied = settings.AutoCopyToClipboard && await CopyAsync(results, text, token).ConfigureAwait(false);
                if (settings.SearchInBrowser) await SearchAsync(results, text, token).ConfigureAwait(false);
                if (!configure && !settings.ShowResultWindow && (copied || !settings.AutoCopyToClipboard)) return ActionResult.Empty;
                // The shared clipboard service is bounded. Never truncate a long result or discard it silently.
                if (!configure && !settings.ShowResultWindow && text.Length <= 8192) return Notice("notCopied");
                bool editRequested = await OcrViews.ShowResultAsync(context, results, text, $"{engine} · {sw.ElapsedMilliseconds} ms", copied, token).ConfigureAwait(false);
                if (!configure && !editRequested) return ActionResult.Empty;
                configure = true;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return ActionResult.Empty; }
        catch (NotSupportedException) { return Notice("OcrAlertNoAvailableLanguages"); }
        catch (Exception ex)
        {
            context.Log.Warn($"OCR failed ({ex.GetType().Name})");
            return Notice("failed");
        }
        finally { Volatile.Write(ref _busy, 0); }
    }

    private ActionResult Notice(string key) => ActionResult.Ok(context.I18n.T(key), silent: false);

    private async Task<(string Text, string Engine)> RecognizeAsync(CapturedImage image, OcrSettings settings, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var bitmap = ToBitmap(image);
        string text, engine;
        if (settings.Provider == "Local")
        {
            (text, string language) = await WindowsOcrProvider.RecognizeAsync(bitmap, settings, token).ConfigureAwait(false);
            engine = context.I18n.T("OcrBadgeLocalEngine") + " · " + language;
        }
        else
        {
            using var http = HttpOcrProvider.CreateClient();
            (text, engine) = settings.Provider switch
            {
                "Ai" => (await HttpOcrProvider.AiAsync(http, bitmap, settings, token).ConfigureAwait(false), settings.AiModel),
                "Custom" => (await HttpOcrProvider.CustomAsync(http, bitmap, settings, token).ConfigureAwait(false), context.I18n.T("OcrProviderCustom")),
                _ => throw new InvalidOperationException(),
            };
        }
        token.ThrowIfCancellationRequested();
        text = TextProcessing.PostProcessText(text, settings.RemoveSpacesBetweenCjk);
        if (settings.Provider == "Local" && settings.MergeLines) text = TextProcessing.MergeWrappedLines(text);
        return (text, engine);
    }

    internal static Bitmap ToBitmap(CapturedImage image)
    {
        var bmp = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
        try
        {
            var data = bmp.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = checked(image.Width * 4);
                for (int row = 0; row < image.Height; row++)
                    Marshal.Copy(image.Bgra32, row * stride, IntPtr.Add(data.Scan0, row * data.Stride), stride);
            }
            finally { bmp.UnlockBits(data); }
            return bmp;
        }
        catch { bmp.Dispose(); throw; }
    }

    internal static async Task<bool> CopyAsync(IHostTextResultService service, string text, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return text.Length <= 8192 && await service.CopyAsync(text, token).ConfigureAwait(false);
    }

    internal static Task<bool> SearchAsync(IHostTextResultService service, string text, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string query = text.Trim();
        if (query.Length > 80) query = query[..80];
        return query.Length == 0 ? Task.FromResult(false) : service.OpenWebUrlAsync("https://www.bing.com/search?q=" + Uri.EscapeDataString(query), token);
    }
}
