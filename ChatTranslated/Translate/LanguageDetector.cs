using ChatTranslated.Utils;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ChatTranslated.Translate;

internal static class LanguageDetector
{
    // Preserve display names and ordering used by the saved settings and DeepL.
    internal static readonly Dictionary<string, string> NameToIsoCode = new()
    {
        ["English"] = "en", ["Japanese"] = "ja", ["German"] = "de", ["French"] = "fr",
        ["Chinese (Simplified)"] = "zh", ["Chinese (Traditional)"] = "zh",
        ["Korean"] = "ko", ["Spanish"] = "es", ["Arabic"] = "ar", ["Bulgarian"] = "bg",
        ["Czech"] = "cs", ["Danish"] = "da", ["Dutch"] = "nl", ["Estonian"] = "et",
        ["Finnish"] = "fi", ["Greek"] = "el", ["Hungarian"] = "hu", ["Indonesian"] = "id",
        ["Italian"] = "it", ["Latvian"] = "lv", ["Lithuanian"] = "lt", ["Norwegian Bokmal"] = "nb",
        ["Polish"] = "pl", ["Portuguese"] = "pt", ["Romanian"] = "ro", ["Russian"] = "ru",
        ["Slovak"] = "sk", ["Slovenian"] = "sl", ["Swedish"] = "sv", ["Turkish"] = "tr",
        ["Ukrainian"] = "uk"
    };

    internal static bool ShouldTranslate(Configuration config, string iso)
    {
        if (!config.SelectedSourceLanguages.Exists(name => NameToIsoCode.GetValueOrDefault(name) == iso))
            return false;
        var target = config.EffectiveTargetLanguage;
        if (NameToIsoCode.TryGetValue(target, out var targetIso)) return iso != targetIso;
        return !GTranslate.Language.TryGetLanguage(target, out var custom)
            || !iso.Equals(custom.ISO6391.Split('-')[0], StringComparison.OrdinalIgnoreCase);
    }

    internal static async Task<string[]> DetectAsync(string text)
    {
        try
        {
            var language = await MachineTranslate.G2Translator.DetectLanguageAsync(text).ConfigureAwait(false);
            return [language.ISO6391.Split('-')[0]];
        }
        catch (Exception ex)
        {
            Service.pluginLog.Warning($"Google language detection failed: {ex.Message}");
            return [];
        }
    }
}
