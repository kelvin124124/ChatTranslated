using ChatTranslated.Translate;
using ChatTranslated.Utils;
using Dalamud.Configuration;
using Dalamud.Game.Text;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ChatTranslated;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 9;

    public enum TranslationEngine
    {
        DeepL,
        LLM
    }

    public enum TranslationMode
    {
        MachineTranslate,
        DeepL,
        OpenAI,
        LLMProxy
    }

    // Version 8 and earlier only. Read the old settings without writing them back.
    public enum LanguageSelectionMode
    {
        Inclusive,
        Exclusive
    }

    public TranslationEngine SelectedTranslationEngine { get; set; } = TranslationEngine.DeepL;
    public List<string> SelectedSourceLanguages { get; set; } = [];

    public LanguageSelectionMode SelectedLanguageSelectionMode { private get; set; }
    public List<string> KnownLanguages { private get; set; } = [];

    internal void MigrateSourceLanguages()
    {
        if (Version >= 9 || SelectedLanguageSelectionMode != LanguageSelectionMode.Exclusive)
            return;

        // Both Chinese display names share one source ISO code.
        if (Version < 7) KnownLanguages = [SelectedTargetLanguage];
        var known = KnownLanguages.Select(name => LanguageDetector.NameToIsoCode.GetValueOrDefault(name)).ToHashSet();
        SelectedSourceLanguages = [.. LanguageDetector.NameToIsoCode
            .Where(pair => !known.Contains(pair.Value)).Select(pair => pair.Key)];
    }

    public bool ShowedWizard = false;
    public bool AcceptedAssetNotice { get; set; }

    public string SelectedTargetLanguage { get; set; } = "English";
    public string SelectedMainWindowTargetLanguage { get; set; } = "Japanese";
    public string SelectedPluginLanguage { get; set; } = "English";

    public bool Enabled = true;
    public bool ChatIntegration = true;
    public bool ChatIntegration_HideOriginal = false;
    public bool ChatIntegration_ShowColoredText = false;
    public bool ChatIntegration_UseEchoChannel = false;
    public bool EnabledInDuty = false;

    public string CustomTargetLanguage = "";
    public bool UseCustomLanguage = false;

    public string EffectiveTargetLanguage =>
        UseCustomLanguage && !string.IsNullOrWhiteSpace(CustomTargetLanguage)
            ? CustomTargetLanguage
            : SelectedTargetLanguage;

    public List<XivChatType> SelectedChatTypes { get; set; } = null!;

    public short LLM_Provider { get; set; } = 0;
    public string OpenAI_API_Key { get; set; } = "sk-YOUR-API-KEY";
    public string OpenAI_Model { get; set; } = "gpt-6-luna";
    public string OpenAI_ReasoningEffort { get; set; } = "low";
    public string DeepL_API_Key { get; set; } = "YOUR-API-KEY:fx";
    public string Proxy_Url { get; set; } = "https://cfv5.kelpcc.com";
    public string Proxy_API_Key { get; set; } = "YOUR-API-KEY";
    public string LLM_API_Key { get; set; } = "YOUR-API-KEY";
    public string LLM_API_endpoint { get; set; } = "https://openrouter.ai/api/v1/chat/completions";
    public string LLM_Model { get; set; } = "google/gemini-2.0-flash-001";
    public bool UseContext = true;
    public bool UseCustomPrompt = false;
    public string LLM_CustomPrompt { get; set; } = "";

    public bool EnableTranslationCache = true;

    public void Save() => Service.pluginInterface.SavePluginConfig(this);
}
