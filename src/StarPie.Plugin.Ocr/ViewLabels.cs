using System.Windows.Controls;

namespace StarPie.Plugin.Ocr;

internal sealed partial class OcrViews
{
    private void ApplyLabels()
    {
        Get<TextBlock>("OcrHeaderTitleText").Text = T("OcrDialogHeader");
        Get<TextBlock>("OcrHeaderSubtitleText").Text = T("OcrDialogSubtitle");
        Get<TextBlock>("ProviderSectionText").Text = T("OcrProviderSection");
        Get<RadioButton>("ProviderLocalRadio").Content = T("OcrProviderLocal");
        Get<RadioButton>("ProviderAiRadio").Content = T("OcrProviderAi");
        Get<RadioButton>("ProviderCustomRadio").Content = T("OcrProviderCustom");
        Get<TextBlock>("LocalEngineTitleText").Text = T("OcrLocalTitle");
        Get<TextBlock>("LocalEngineDescText").Text = T("OcrLocalDesc");
        Get<TextBlock>("PriorityLangLabelText").Text = T("OcrPriorityLang");
        Get<TextBlock>("LocalLangStatusAlertText").Text = T("OcrLocalAlertNoLang");
        Get<Button>("OpenOptionalFeaturesButton").Content = T("OcrBtnOpenFeatures");
        Get<TextBlock>("AiEngineTitleText").Text = T("OcrAiTitle");
        Get<TextBlock>("AiEngineDescText").Text = T("OcrAiDesc");
        Get<TextBlock>("AiEndpointLabelText").Text = T("OcrAiEndpoint");
        Get<TextBlock>("AiApiKeyLabelText").Text = T("OcrAiApiKey");
        Get<TextBlock>("AiModelLabelText").Text = T("OcrAiModel");
        Get<TextBlock>("AiPromptModeLabelText").Text = T("OcrAiPromptMode");
        Get<ComboBoxItem>("AiModelPresetItemDefault").Content = T("OcrAiModelPresetDefault");
        Get<ComboBoxItem>("AiModelPresetItemGpt").Content = T("OcrAiModelPresetGpt");
        Get<ComboBoxItem>("AiModelPresetItemQwen").Content = T("OcrAiModelPresetQwen");
        Get<ComboBoxItem>("AiModelPresetItemOllama").Content = T("OcrAiModelPresetOllama");
        Get<ComboBoxItem>("AiModelPresetItemZhipu").Content = T("OcrAiModelPresetZhipu");
        Get<ComboBoxItem>("AiPromptModeItemText").Content = T("OcrAiPromptText");
        Get<ComboBoxItem>("AiPromptModeItemLatex").Content = T("OcrAiPromptLatex");
        Get<ComboBoxItem>("AiPromptModeItemMarkdown").Content = T("OcrAiPromptMarkdown");
        Get<ComboBoxItem>("AiPromptModeItemTranslate").Content = T("OcrAiPromptTranslate");
        Get<TextBlock>("CustomEngineTitleText").Text = T("OcrCustomTitle");
        Get<TextBlock>("CustomEngineDescText").Text = T("OcrCustomDesc");
        Get<TextBlock>("CustomHttpUrlLabelText").Text = T("OcrCustomUrl");
        Get<TextBlock>("BehaviorsSectionText").Text = T("OcrBehaviorsSection");
        Get<CheckBox>("AutoCopyCheckBox").Content = T("OcrBehaviorCopy");
        Get<CheckBox>("ShowResultWinCheckBox").Content = T("OcrBehaviorShowWin");
        Get<CheckBox>("RemoveCjkSpacesCheckBox").Content = T("OcrBehaviorRemoveSpaces");
        Get<CheckBox>("MergeLinesCheckBox").Content = T("OcrBehaviorMergeLines");
        Get<Button>("TestSnippetBtn").Content = T("OcrBtnTestSnippet");
        Get<Button>("TestSnippetBtn").ToolTip = T("OcrTipTestSnippet");
        Get<Button>("TestConnBtn").Content = T("OcrBtnTestConn");
        Get<Button>("TestConnBtn").ToolTip = T("OcrTipTestConn");
        Get<Button>("CancelBtn").Content = T("OcrBtnCancel");
        Get<Button>("SaveBtn").Content = T("OcrBtnSave");
        Get<CheckBox>("SearchCheckBox").Content = T("search");
        Get<Button>("ImportBtn").Content = T("import");
        Get<TextBlock>("NetworkNotice").Text = T("network");
    }
}
