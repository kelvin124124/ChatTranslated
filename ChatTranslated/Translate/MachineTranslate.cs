using ChatTranslated.Utils;
using GTranslate.Translators;
using System;
using System.Threading.Tasks;
using static ChatTranslated.Configuration;

namespace ChatTranslated.Translate;

internal static class MachineTranslate
{
    // GTranslate sets client-specific headers and base addresses and disposes each client.
    private static readonly GoogleTranslator2 Google = new(TranslationHandler.CreateHttpClient());
    private static readonly MicrosoftTranslator Microsoft = new(TranslationHandler.CreateHttpClient());
    private static readonly YandexTranslator Yandex = new(TranslationHandler.CreateHttpClient());

    private static readonly ITranslator[] Translators = [Microsoft, Google];
    private static readonly ITranslator[] Detectors = [Yandex, Google, Microsoft];

    internal static void Dispose()
    {
        Google.Dispose();
        Microsoft.Dispose();
        Yandex.Dispose();
    }

    internal static async Task<string?> DetectIsoAsync(string text, bool googleOnly = false)
    {
        foreach (var detector in Detectors)
        {
            if (googleOnly && detector != Google) continue;
            try
            {
                var language = await detector.DetectLanguageAsync(text).ConfigureAwait(false);
                var iso = language?.ISO6391?.Split('-')[0].ToLowerInvariant();
                if (!string.IsNullOrEmpty(iso)) return iso;
            }
            catch (Exception ex)
            {
                Service.pluginLog.Warning($"Online language detection failed: {ex.Message}");
            }
        }
        return null;
    }

    public static async Task<(string, TranslationMode?)> Translate(string text, string targetLanguage)
    {
        foreach (var translator in Translators)
        {
            try
            {
                var translation = (await translator.TranslateAsync(text, targetLanguage).ConfigureAwait(false)).Translation;
                if (!string.IsNullOrWhiteSpace(translation) && translation != text)
                    return (translation, TranslationMode.MachineTranslate);
                Service.pluginLog.Warning($"{translator.Name} Translate returned an invalid translation.");
            }
            catch (Exception ex)
            {
                Service.pluginLog.Warning($"{translator.Name} failed.\n{ex.Message}");
            }
        }

        return (text, null);
    }
}
