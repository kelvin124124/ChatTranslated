using ChatTranslated.Chat;
using ChatTranslated.Utils;
using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static ChatTranslated.Configuration;

namespace ChatTranslated.Translate;

internal static class DeepLTranslate
{
    public static async Task<(string, TranslationMode?)> Translate(string text, string? context, string targetLanguage, string targetCode, string key)
    {
        var requestBody = new { text = new[] { text }, target_lang = targetCode.ToUpperInvariant(), context = "FFXIV, MMORPG\n" + context };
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
    // DeepL copies placeholders like this unchanged, and players do not type them.
    private const string Separator = "<x/>";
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

    public static async Task<(string, TranslationMode?)> Translate(Message message, string targetLanguage)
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
        var text = message.OriginalText;
        var context = message.Source == MessageSource.Chat ? message.Context : null;
        try
        {
            if (process == null) throw new Exception("DeepLX is not running.");
            // DeepLX has no context field, so the earlier lines are translated too and cut off at the separator.
            // DeepL refuses more than 1500 characters, so the oldest ones are dropped.
            string[] parts = string.IsNullOrEmpty(context)
                ? []
                : (await RequestAsync($"{string.Concat(context.TakeLast(1450 - text.Length))}\n{Separator}\n{text}", target).ConfigureAwait(false)).Split(Separator);
            var translated = parts.Length == 2 ? parts[1].Trim() : await RequestAsync(text, target).ConfigureAwait(false);
            if (translated.Length == 0 || translated == text)
                throw new Exception("DeepLX returned an unchanged translation.");
            return (translated, TranslationMode.DeepL);
        }
        catch (Exception ex)
        {
            var key = Service.configuration.DeepL_API_Key;
            if (!string.IsNullOrWhiteSpace(key) && key != "YOUR-API-KEY:fx")
            {
                Service.pluginLog.Warning("DeepLX failed. Falling back to DeepL API.\n" + ex.Message);
                return await DeepLTranslate.Translate(text, context, targetLanguage, target, key).ConfigureAwait(false);
            }
            return await TranslationHandler.FallbackToMachine(text, targetLanguage,
                "DeepLX failed. Falling back to machine translation.", ex).ConfigureAwait(false);
        }
    }

    private static async Task<string> RequestAsync(string text, string target, bool retry = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:1188/translate")
        {
            Content = JsonContent.Create(new { text, target_lang = target })
        };
        try
        {
            using var json = await TranslationHandler.SendJsonAsync(request).ConfigureAwait(false);
            return TranslationHandler.RequireTranslatedText(json.RootElement.GetProperty("data"));
        }
        catch (HttpRequestException ex) when (retry && ex.StatusCode == HttpStatusCode.TooManyRequests)
        {
            // DeepL often accepts the same request a moment later.
            await Task.Delay(2000).ConfigureAwait(false);
            return await RequestAsync(text, target, retry: false).ConfigureAwait(false);
        }
    }
}
