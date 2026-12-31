using ChatTranslated.Utils;
using System;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static ChatTranslated.Configuration;

namespace ChatTranslated.Translate;

internal static class DeepLTranslate
{
    public static async Task<(string, TranslationMode?)> Translate(string text, string targetLanguage, string targetCode, string key)
    {
        var requestBody = new { text = new[] { text }, target_lang = targetCode.ToUpperInvariant(), context = "FFXIV, MMORPG" };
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
    private static Process? process;

    // With two game clients, the second process exits because the port is taken, and both use the first.
    internal static void Start()
    {
        if (process is { HasExited: false }) return;
        process = Process.Start(new ProcessStartInfo(AssetManifest.DeepLx.FilePath, "-ip 127.0.0.1") { CreateNoWindow = true });
    }

    internal static void Stop()
    {
        if (process is { HasExited: false }) process.Kill();
        process = null;
    }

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
        try
        {
            if (process == null) throw new Exception("DeepLX is not running.");
            using var request = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:1188/translate")
            {
                Content = JsonContent.Create(new { text = message, target_lang = target })
            };
            using var json = await TranslationHandler.SendJsonAsync(request).ConfigureAwait(false);
            var translated = TranslationHandler.RequireTranslatedText(json.RootElement.GetProperty("data"));
            if (translated == message)
                throw new Exception("DeepLX returned an unchanged translation.");
            return (translated, TranslationMode.DeepL);
        }
        catch (Exception ex)
        {
            var key = Service.configuration.DeepL_API_Key;
            if (!string.IsNullOrWhiteSpace(key) && key != "YOUR-API-KEY:fx")
            {
                Service.pluginLog.Warning("DeepLX failed. Falling back to DeepL API.\n" + ex.Message);
                return await DeepLTranslate.Translate(message, targetLanguage, target, key).ConfigureAwait(false);
            }
            return await TranslationHandler.FallbackToMachine(message, targetLanguage,
                "DeepLX failed. Falling back to machine translation.", ex).ConfigureAwait(false);
        }
    }
}
