using ChatTranslated.Utils;
using GTranslate.Translators;
using System;
using System.Threading.Tasks;
using static ChatTranslated.Configuration;

namespace ChatTranslated.Translate;

internal static class MachineTranslate
{
    // GTranslate configures and disposes each translator's client.
    internal static readonly GoogleTranslator2 G2Translator = new(TranslationHandler.CreateHttpClient());
    internal static readonly MicrosoftTranslator MicrosoftTranslator = new(TranslationHandler.CreateHttpClient());

    public static void Dispose()
    {
        G2Translator.Dispose();
        MicrosoftTranslator.Dispose();
    }

    public static async Task<(string, TranslationMode?)> Translate(string text, string targetLanguage)
    {
        foreach (var translator in (ITranslator[])[G2Translator, MicrosoftTranslator])
        {
            try
            {
                var translation = (await translator.TranslateAsync(text, targetLanguage).ConfigureAwait(false)).Translation;
                if (!string.IsNullOrWhiteSpace(translation) && translation != text)
                    return (translation, TranslationMode.MachineTranslate);
                Service.pluginLog.Warning($"{translator.Name} returned an invalid translation.");
            }
            catch (Exception ex)
            {
                Service.pluginLog.Warning($"{translator.Name} failed.\n{ex.Message}");
            }
        }

        return (text, null);
    }
}
