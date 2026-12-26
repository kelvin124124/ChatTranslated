using ChatTranslated.Utils;
using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static ChatTranslated.Configuration;

namespace ChatTranslated.Translate;

internal static class DeepLTranslate
{
    public static async Task<(string, TranslationMode?)> Translate(string text, string targetLanguage, string iso, string key)
    {
        var requestBody = new { text = new[] { text }, target_lang = iso.ToUpperInvariant(), context = "FFXIV, MMORPG" };
        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "https://api-free.deepl.com/v2/translate")
        {
            Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json"),
            Headers = { { "Authorization", $"DeepL-Auth-Key {key}" } }
        };

        try
        {
            using var doc = await TranslationHandler.SendJsonAsync(requestMessage).ConfigureAwait(false);
            var textElement = doc.RootElement.GetProperty("translations")[0].GetProperty("text");
            return (TranslationHandler.RequireTranslatedText(textElement), TranslationMode.DeepL);
        }
        catch (Exception ex)
        {
            return await TranslationHandler.FallbackToMachine(text, targetLanguage,
                "DeepL Translate failed to translate. Falling back to machine translation.", ex);
        }
    }
}

internal static class DeepLxTranslate
{
    public static async Task<(string, TranslationMode?)> Translate(string message, string targetLanguage)
    {
        if (!LanguageDetector.NameToIsoCode.TryGetValue(targetLanguage, out var iso))
            return ("Target language not supported by DeepL.", null);

        var target = targetLanguage switch
        {
            "English" => "en-US",
            "Portuguese" => "pt-BR",
            "Chinese (Simplified)" => "zh-Hans",
            "Chinese (Traditional)" => "zh-Hant",
            _ => iso
        };
        var client = Service.deepLx;
        try
        {
            var translated = await client.TranslateAsync(message, target).ConfigureAwait(false);
            if (translated == message)
                throw new Exception("DeepLX returned an unchanged translation.");
            return (translated, TranslationMode.DeepL);
        }
        catch (Exception ex)
        {
            if (client.IsStopping) return (message, null);

            var key = Service.configuration.DeepL_API_Key;
            if (!string.IsNullOrWhiteSpace(key) && key != "YOUR-API-KEY:fx")
            {
                Service.pluginLog.Warning("DeepLX failed. Falling back to DeepL API.\n" + ex.Message);
                return await DeepLTranslate.Translate(message, targetLanguage, iso, key).ConfigureAwait(false);
            }
            return await TranslationHandler.FallbackToMachine(message, targetLanguage,
                "DeepLX failed. Falling back to machine translation.", ex).ConfigureAwait(false);
        }
    }
}
