using ChatTranslated.Utils;
using Dalamud.Utility;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static ChatTranslated.Configuration;

namespace ChatTranslated.Translate;

internal static class DeepLTranslate
{
    public static async Task<(string, TranslationMode?)> Translate(string text, string targetLanguage)
    {
        if (!LanguageDetector.NameToIsoCode.TryGetValue(targetLanguage, out var iso))
            return ("Target language not supported by DeepL.", null);

        var requestBody = new { text = new[] { text }, target_lang = iso.ToUpperInvariant(), context = "FFXIV, MMORPG" };
        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "https://api-free.deepl.com/v2/translate")
        {
            Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json"),
            Headers = { { "Authorization", $"DeepL-Auth-Key {Service.configuration.DeepL_API_Key}" } }
        };

        try
        {
            using var doc = await TranslationHandler.SendJsonAsync(requestMessage).ConfigureAwait(false);
            return (ReadTranslation(doc), TranslationMode.DeepL);
        }
        catch (Exception ex)
        {
            return await TranslationHandler.FallbackToMachine(text, targetLanguage,
                "DeepL Translate failed to translate. Falling back to machine translation.", ex);
        }
    }

    internal static string ReadTranslation(JsonDocument doc)
    {
        var translated = doc.RootElement.GetProperty("translations")[0].GetProperty("text").GetString()?.Trim();
        if (translated.IsNullOrWhitespace())
            throw new Exception("Translation not found in the expected JSON structure.");
        return translated;
    }
}

// Based on DeepLX: https://github.com/OwO-Network/DeepLX
internal static class DeeplsTranslate
{
    private const string BaseUrl = "https://oneshot-free.www.deepl.com/v1/translate";
    private static readonly string InstanceId = Guid.NewGuid().ToString();

    private static readonly Dictionary<string, string> NameToOneshotLang = new(LanguageDetector.NameToIsoCode)
    {
        ["English"] = "en-US",
        ["Portuguese"] = "pt-BR",
        ["Chinese (Simplified)"] = "zh-Hans",
        ["Chinese (Traditional)"] = "zh-Hant"
    };

    private static readonly (string Key, string Value)[] StaticHeaders =
    [
        ("Authorization", "None"),
        ("Accept", "*/*"),
        ("Accept-Language", "en-US,en;q=0.9"),
        ("Accept-Encoding", "gzip, deflate, br"),
        ("Origin", "chrome-extension://cofdbpoegempjloogbagkncekinflcnj"),
        ("Sec-Fetch-Dest", "empty"),
        ("Sec-Fetch-Mode", "cors"),
        ("Sec-Fetch-Site", "cross-site"),
        ("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"),
    ];

    public static async Task<(string, TranslationMode?)> Translate(string message, string targetLanguage)
    {
        if (!NameToOneshotLang.TryGetValue(targetLanguage, out var targetLang))
            return ("Target language not supported by DeepL.", null);

        var requestBody = new
        {
            text = new[] { message },
            target_lang = targetLang,
            usage_type = "Translate",
            app_information = new
            {
                os = "brex_macOS",
                os_version = "brex_chrome_120.0.0.0",
                app_version = "1.86.0",
                app_build = "chrome_web_store",
                instance_id = InstanceId
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl)
        {
            Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json")
        };
        foreach (var (key, value) in StaticHeaders)
            request.Headers.TryAddWithoutValidation(key, value);

        try
        {
            using var jsonDoc = await TranslationHandler.SendJsonAsync(request).ConfigureAwait(false);
            var translated = DeepLTranslate.ReadTranslation(jsonDoc);
            if (translated == message)
                throw new Exception("Translation is the same as the original text.");
            return (translated, TranslationMode.DeepL);
        }
        catch (Exception ex)
        {
            if (Service.configuration.DeepL_API_Key != "YOUR-API-KEY:fx")
            {
                Service.pluginLog.Warning("DeeplsTranslate failed. Falling back to DeepL API.\n" + ex.Message);
                return await DeepLTranslate.Translate(message, targetLanguage);
            }
            return await TranslationHandler.FallbackToMachine(message, targetLanguage,
                "DeeplsTranslate failed. Falling back to machine translation.", ex);
        }
    }
}
