using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Windows.Globalization;
using Windows.Media.Ocr;

namespace StarPie.Plugin.Ocr;

// Load only assembly-owned markup; no host assembly reference or pack URI lookup in the default ALC.
internal sealed partial class OcrViews
{
    private readonly IPluginContext _context;
    private readonly Window _window;
    private readonly CancellationToken _token;
    private Task _pending = Task.CompletedTask;
    private OcrSettings? _test;
    private bool _configure;
    private string T(string key) => _context.I18n.T(key);
    private TControl Get<TControl>(string name) where TControl : class => (TControl)(_window.FindName(name) ?? throw new InvalidDataException(name));

    private OcrViews(IPluginContext context, bool settings, CancellationToken token)
    {
        _context = context;
        _token = token;
        _window = LoadWindow(settings);
        _window.Title = T(settings ? "OcrDialogTitle" : "OcrResultTitle");
        _window.KeyDown += (_, e) => { if (e.Key == Key.Escape) _window.Close(); };
        _window.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) _window.DragMove(); };
    }

    internal static Window LoadWindow(bool settings)
    {
        string name = settings ? "OcrSettingsDialog" : "OcrResultWindow";
        using var stream = typeof(OcrViews).Assembly.GetManifestResourceStream($"StarPie.Plugin.Ocr.Views.{name}.xaml")
            ?? throw new InvalidDataException(name);
        var window = (Window)XamlReader.Load(stream);
        var defaults = new (string Key, object Value)[]
        {
            ("TextPrimaryBrush", SystemColors.WindowTextBrush), ("TextSecondaryBrush", SystemColors.WindowTextBrush),
            ("TextMutedBrush", SystemColors.GrayTextBrush), ("CardBackgroundBrush", SystemColors.WindowBrush),
            ("SubtleCardBrush", SystemColors.ControlBrush), ("ItemHoverBrush", SystemColors.ControlLightBrush),
            ("CardBorderBrush", SystemColors.ControlDarkBrush), ("InputBorderBrush", SystemColors.ControlDarkBrush),
            ("InputBackgroundBrush", SystemColors.WindowBrush), ("AccentPrimaryBrush", SystemColors.HighlightBrush),
            ("NavTabActiveBgBrush", SystemColors.ControlBrush), ("ArtBorderThickness", new Thickness(1)), ("ControlCornerRadius", new CornerRadius(6)),
        };
        foreach (var (key, fallback) in defaults)
            window.Resources[key] = Application.Current?.MainWindow?.TryFindResource(key) ?? window.TryFindResource(key) ?? fallback;
        return window;
    }

    internal static async Task<OcrSettings?> ConfigureAsync(IPluginContext context, OcrSettings settings, CancellationToken token)
    {
        var view = await ShowAsync(context, true, v => v.Configure(settings), token).ConfigureAwait(false);
        return view._test;
    }

    internal static async Task<bool> ShowResultAsync(IPluginContext context, IHostTextResultService results, string text,
        string engine, bool copied, CancellationToken token)
    {
        var view = await ShowAsync(context, false, v => v.Result(results, text, engine, copied), token).ConfigureAwait(false);
        return view._configure;
    }

    private static async Task<OcrViews> ShowAsync(IPluginContext context, bool settings, Action<OcrViews> bind, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dispatcher = Application.Current?.Dispatcher ?? throw new InvalidOperationException();
        var view = await dispatcher.InvokeAsync(() =>
        {
            token.ThrowIfCancellationRequested();
            var view = new OcrViews(context, settings, token);
            bind(view);
            view._window.Closed += (_, _) => closed.TrySetResult();
            token.ThrowIfCancellationRequested();
            view._window.Show();
            return view;
        }, System.Windows.Threading.DispatcherPriority.Normal, token);
        using var cancel = token.Register(() =>
        {
            if (!closed.Task.IsCompleted && !dispatcher.HasShutdownStarted)
                dispatcher.BeginInvoke(new Action(() => { if (view._window.IsVisible) view._window.Close(); }));
        });
        await closed.Task.ConfigureAwait(false);
        await view._pending.ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return view;
    }

    private void BindCommand(string name, Func<Task> command, TextBlock status)
    {
        Get<Button>(name).Click += (_, _) =>
        {
            if (!_pending.IsCompleted || _token.IsCancellationRequested) return;
            _pending = Run();
            async Task Run()
            {
                try { await command(); }
                catch (OperationCanceledException) when (_token.IsCancellationRequested) { }
                catch { status.Text = T("failed"); }
            }
        };
    }

    private void Result(IHostTextResultService service, string text, string engine, bool copied)
    {
        var box = Get<TextBox>("ResultTextBox");
        var status = Get<TextBlock>("ClipboardStatusText");
        Get<TextBlock>("EngineText").Text = engine;
        Get<TextBlock>("ResultHeaderTitleText").Text = T("OcrResultHeader");
        status.Text = copied ? T("OcrResultCopiedAuto") : T("notCopied");
        box.TextChanged += (_, _) => Get<TextBlock>("CharCountText").Text = string.Format(T("OcrResultCharCountFmt"), box.Text.Length);
        box.Text = text;
        box.SelectAll();
        foreach (var (name, key) in new[] { ("CopyButton", "Copy"), ("SearchButton", "Search"), ("SettingsButton", "Settings"), ("CloseDoneButton", "Done") })
            Get<Button>(name).Content = T("OcrResultBtn" + key);
        BindCommand("CopyButton", async () => status.Text = T(await OcrSession.CopyAsync(service, box.Text, _token) ? "OcrResultCopiedManual" : "notCopied"), status);
        BindCommand("SearchButton", async () => { if (!await OcrSession.SearchAsync(service, box.Text, _token)) status.Text = T("failed"); }, status);
        Get<Button>("SettingsButton").Click += (_, _) => { _configure = true; _window.Close(); };
        Get<Button>("CloseDoneButton").Click += (_, _) => _window.Close();
        Get<Button>("CloseIcon").Click += (_, _) => _window.Close();
    }

    private void Configure(OcrSettings settings)
    {
        ApplyLabels();
        var status = Get<TextBlock>("TestResultLabel");
        var key = Get<PasswordBox>("AiApiKeyBox");
        var endpoint = Get<TextBox>("AiEndpointTextBox");
        var model = Get<TextBox>("AiModelTextBox");
        var custom = Get<TextBox>("CustomHttpUrlTextBox");
        var language = Get<ComboBox>("LocalLangComboBox");
        var prompt = Get<ComboBox>("AiPromptModeComboBox");
        var presets = Get<ComboBox>("AiModelPresetComboBox");
        var radio = new[] { "Local", "Ai", "Custom" }.ToDictionary(id => id, id => Get<RadioButton>("Provider" + id + "Radio"));
        string Provider() => radio.First(p => p.Value.IsChecked == true).Key;
        bool Checked(string name) => Get<CheckBox>(name + "CheckBox").IsChecked == true;
        void Set(string name, bool value) => Get<CheckBox>(name + "CheckBox").IsChecked = value;
        void Refresh()
        {
            foreach (var (id, button) in radio)
                Get<Border>(id + "EngineSettingsPanel").Visibility = button.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            Get<TextBlock>("NetworkNotice").Visibility = radio["Local"].IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
        }
        static void Select(ComboBox box, string value) => box.SelectedItem = box.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(i => string.Equals(i.Tag as string, value, StringComparison.OrdinalIgnoreCase)) ?? box.Items[0];
        void Load(OcrSettings config)
        {
            radio[radio.ContainsKey(config.Provider) ? config.Provider : "Local"].IsChecked = true;
            Select(language, config.LocalLanguage); Select(prompt, config.AiPromptMode);
            endpoint.Text = config.AiEndpoint; key.Password = config.AiApiKey; model.Text = config.AiModel; custom.Text = config.CustomHttpUrl;
            Set("AutoCopy", config.AutoCopyToClipboard); Set("ShowResultWin", config.ShowResultWindow); Set("Search", config.SearchInBrowser);
            Set("MergeLines", config.MergeLines); Set("RemoveCjkSpaces", config.RemoveSpacesBetweenCjk);
            if (config.KeyUnavailable) status.Text = T("noKey");
            Refresh();
        }
        OcrSettings Draft() => new()
        {
            Provider = Provider(), LocalLanguage = (string)((ComboBoxItem)language.SelectedItem).Tag,
            AiEndpoint = endpoint.Text.Trim(), AiApiKey = key.Password.Trim(), AiModel = model.Text.Trim(),
            AiPromptMode = (string)((ComboBoxItem)prompt.SelectedItem).Tag, CustomHttpUrl = custom.Text.Trim(),
            AutoCopyToClipboard = Checked("AutoCopy"), ShowResultWindow = Checked("ShowResultWin"), SearchInBrowser = Checked("Search"),
            MergeLines = Checked("MergeLines"), RemoveSpacesBetweenCjk = Checked("RemoveCjkSpaces"),
        };
        Load(settings);
        try { Get<Border>("LocalLangStatusAlertBorder").Visibility = OcrEngine.AvailableRecognizerLanguages.Count == 0 ? Visibility.Visible : Visibility.Collapsed; }
        catch { Get<Border>("LocalLangStatusAlertBorder").Visibility = Visibility.Visible; }
        foreach (var button in radio.Values) button.Checked += (_, _) => Refresh();
        endpoint.TextChanged += (_, _) => key.Clear(); // Never send a previously saved key to an edited endpoint.
        presets.SelectionChanged += (_, _) => { if (presets.SelectedItem is ComboBoxItem { Tag: string id }) model.Text = id; };
        Get<Button>("OpenOptionalFeaturesButton").Click += (_, _) =>
        {
            if (_token.IsCancellationRequested || !_context.Info.HasCapability(PluginCapability.Process)) return;
            try { Process.Start(new ProcessStartInfo("ms-settings:optionalfeatures") { UseShellExecute = true }); }
            catch { status.Text = T("failed"); }
        };
        Get<Button>("ImportBtn").Click += (_, _) =>
        {
            if (_token.IsCancellationRequested || !_context.Info.HasCapability(PluginCapability.FileSystem)) return;
            try
            {
                var picker = new Microsoft.Win32.OpenFileDialog { Filter = "JSON (*.json)|*.json" };
                if (picker.ShowDialog(_window) != true || _token.IsCancellationRequested) return;
                using var stream = File.OpenRead(picker.FileName);
                if (stream.Length > 32 * 1024 * 1024) throw new InvalidDataException();
                Load(OcrSettings.Import(stream));
                status.Text = T("imported");
            }
            catch { status.Text = T("badImport"); }
        };
        BindCommand("TestConnBtn", async () =>
        {
            var cfg = Draft();
            status.Text = T("OcrMsgTesting");
            if (cfg.Provider == "Local")
            {
                bool supported = OcrEngine.IsLanguageSupported(new Language(cfg.LocalLanguage));
                status.Text = supported ? T("OcrMsgLocalReady") : string.Format(T("OcrMsgLocalNotInstalled"), cfg.LocalLanguage, OcrEngine.AvailableRecognizerLanguages.Count);
                Get<Border>("LocalLangStatusAlertBorder").Visibility = supported ? Visibility.Collapsed : Visibility.Visible;
                return;
            }
            if (!_context.Info.HasCapability(PluginCapability.Network)) { status.Text = T("failed"); return; }
            using var client = HttpOcrProvider.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(8);
            bool ai = cfg.Provider == "Ai";
            var url = ai ? HttpOcrProvider.AiEndpoint(cfg.AiEndpoint.TrimEnd('/') + "/models", cfg.AiApiKey) : HttpOcrProvider.Endpoint(cfg.CustomHttpUrl);
            if (ai && cfg.AiApiKey.Length > 0) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", cfg.AiApiKey);
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, _token);
            status.Text = string.Format(T(response.IsSuccessStatusCode ? "OcrMsgEndpointOk" : "OcrMsgEndpointErr"), (int)response.StatusCode);
        }, status);
        Get<Button>("TestSnippetBtn").Click += (_, _) =>
        {
            if (!_pending.IsCompleted || _token.IsCancellationRequested) return;
            _test = Draft();
            _window.Close();
        };
        Get<Button>("SaveBtn").Click += (_, _) =>
        {
            if (_token.IsCancellationRequested) return;
            try { Draft().Save(_context.DataDirectory); _window.Close(); }
            catch { status.Text = T("saveError"); }
        };
        Get<Button>("CancelBtn").Click += (_, _) => _window.Close();
        Get<Button>("OcrCloseButton").Click += (_, _) => _window.Close();
    }
}
