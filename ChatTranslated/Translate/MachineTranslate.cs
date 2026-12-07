using ChatTranslated.Utils;
using GTranslate.Translators;
using System;
using System.Threading.Tasks;
using static ChatTranslated.Configuration;

namespace ChatTranslated.Translate;

internal static class MachineTranslate
{
    private static readonly Lazy<GoogleTranslator2> LazyG2Translator = new(() => new GoogleTranslator2(TranslationHandler.HttpClient));
    private static readonly Lazy<MicrosoftTranslator> LazyMicrosoftTranslator = new(() => new MicrosoftTranslator(TranslationHandler.HttpClient));
    private static readonly Lazy<YandexTranslator> LazyYTranslator = new(() => new YandexTranslator(TranslationHandler.HttpClient));

    public static GoogleTranslator2 G2Translator => LazyG2Translator.Value;
    public static MicrosoftTranslator MicrosoftTranslator => LazyMicrosoftTranslator.Value;
    public static YandexTranslator YTranslator => LazyYTranslator.Value;

    // Try Microsoft first, then Google2 as fallback
    private static readonly (string Name, Func<ITranslator> Get)[] Translators =
    [
        ("Microsoft", () => MicrosoftTranslator),
        ("Google2", () => G2Translator),
    ];

    public static async Task<(string, TranslationMode?)> Translate(string text, string targetLanguage)
    {
        foreach (var (name, get) in Translators)
        {
            try
            {
                var translation = (await get().TranslateAsync(text, targetLanguage).ConfigureAwait(false)).Translation;
                if (!string.IsNullOrWhiteSpace(translation) && translation != text)
                    return (translation, TranslationMode.MachineTranslate);
                Service.pluginLog.Warning($"{name} Translate returned an invalid translation.");
            }
            catch (Exception ex)
            {
                Service.pluginLog.Warning($"{name} failed.\n{ex.Message}");
            }
        }

        return (text, null);
    }
}
