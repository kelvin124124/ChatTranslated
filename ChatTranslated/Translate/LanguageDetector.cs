using ChatTranslated.Utils;
using GTranslate.Translators;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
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

    // Disposing the model during inference would crash the game.
    private static readonly Lock Gate = new();
    private static volatile MixLidRuntime? runtime;

    internal static bool Unavailable => runtime == null;

    internal static bool ShouldTranslate(Configuration config, string iso) =>
        config.SelectedSourceLanguages.Exists(name => NameToIsoCode.GetValueOrDefault(name) == iso)
        && !IsTarget(config, iso);

    internal static bool IsTarget(Configuration config, string iso)
    {
        var target = config.EffectiveTargetLanguage;
        if (NameToIsoCode.TryGetValue(target, out var targetIso)) return iso == targetIso;
        return GTranslate.Language.TryGetLanguage(target, out var custom)
            && iso.Equals(custom.ISO6391.Split('-')[0], StringComparison.OrdinalIgnoreCase);
    }

    internal static void Load() =>
        runtime ??= new MixLidRuntime(Path.GetDirectoryName(AssetManifest.MixLid[0].FilePath)!);

    internal static Task<string[]> DetectAsync(string text) =>
        Unavailable ? DetectOnlineAsync(text) : Task.Run(() => Detect(text));

    private static string[] Detect(string text)
    {
        lock (Gate)
        {
            return runtime?.Predict(text) ?? [];
        }
    }

    private static async Task<string[]> DetectOnlineAsync(string text)
    {
        foreach (var translator in (ITranslator[])[MachineTranslate.MicrosoftTranslator, MachineTranslate.G2Translator])
        {
            try
            {
                var language = await translator.DetectLanguageAsync(text).ConfigureAwait(false);
                return [language.ISO6391.Split('-')[0]];
            }
            catch (Exception ex)
            {
                Service.pluginLog.Warning($"{translator.Name} language detection failed: {ex.Message}");
            }
        }

        return [];
    }

    internal static void Unload()
    {
        lock (Gate)
        {
            runtime?.Dispose();
            runtime = null;
        }
    }
}
