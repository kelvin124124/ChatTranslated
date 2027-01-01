using ChatTranslated.Chat;
using ChatTranslated.Utils;
using Dalamud.Networking.Http;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ChatTranslated.Translate;

internal static class TranslationHandler
{
    internal static readonly HttpClient HttpClient = CreateHttpClient();

    internal static HttpClient CreateHttpClient() => new(new SocketsHttpHandler
    {
        ConnectCallback = new HappyEyeballsCallback().ConnectCallback,
        AutomaticDecompression = DecompressionMethods.All
    })
    {
        DefaultRequestVersion = HttpVersion.Version30,
        DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        Timeout = TimeSpan.FromSeconds(20)
    };

    internal static async Task<JsonDocument> SendJsonAsync(HttpRequestMessage request)
    {
        using var response = await HttpClient.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream).ConfigureAwait(false);
    }

    internal static string RequireTranslatedText(JsonElement element)
    {
        var text = element.GetString()?.Trim();
        if (string.IsNullOrEmpty(text))
            throw new InvalidDataException("Translation not found in the expected structure.");
        return text;
    }

    internal static Task<(string, Configuration.TranslationMode?)> FallbackToMachine(
        string text, string targetLanguage, string label, Exception? ex = null)
    {
        Service.pluginLog.Warning(ex == null ? label : label + "\n" + ex.Message);
        return MachineTranslate.Translate(text, targetLanguage);
    }

    private const int MAX_CACHE_SIZE = 120;

    // Oldest entry first. Moving a hit costs at most 119 shifts.
    private static readonly OrderedDictionary<string, string> TranslationCache = [];
    private static readonly Lock TranslationCacheLock = new();

    private static string CacheFilePath =>
        Path.Combine(Service.pluginInterface.ConfigDirectory.FullName, "translation_cache.json");

    public static void LoadCache()
    {
        try
        {
            if (!File.Exists(CacheFilePath)) return;

            var entries = JsonSerializer.Deserialize<string[][]>(File.ReadAllText(CacheFilePath))!;
            lock (TranslationCacheLock)
            {
                foreach (var entry in entries) TranslationCache[entry[0]] = entry[1];
            }
            Service.pluginLog.Information($"[TranslationHandler] Loaded {entries.Length} cache entries.");
        }
        catch (Exception ex)
        {
            Service.pluginLog.Warning($"[TranslationHandler] Failed to load cache: {ex.Message}");
        }
    }

    public static void SaveCache()
    {
        try
        {
            lock (TranslationCacheLock)
            {
                var temp = CacheFilePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(TranslationCache.Select(pair => new[] { pair.Key, pair.Value })));
                File.Move(temp, CacheFilePath, overwrite: true);
            }
        }
        catch (Exception ex)
        {
            Service.pluginLog.Warning($"[TranslationHandler] Failed to save cache: {ex.Message}");
        }
    }

    private static void LogRequest(Message message, string processor, long started) =>
        Service.pluginLog.Debug($"source: {message.Source}, request processed by {processor} "
            + $"in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");

    public static async Task TranslateMessage(Message message, string? targetLanguage = null)
    {
        var started = Stopwatch.GetTimestamp();
        targetLanguage ??= Service.configuration.EffectiveTargetLanguage;

        var cacheEnabled = Service.configuration.EnableTranslationCache;
        var cacheKey = targetLanguage + "\0" + message.OriginalText;

        if (cacheEnabled)
        {
            lock (TranslationCacheLock)
            {
                if (TranslationCache.Remove(cacheKey, out var translation))
                {
                    TranslationCache.Add(cacheKey, translation); // now the newest entry
                    message.TranslatedContent = translation;
                    LogRequest(message, "Cache", started);
                    return;
                }
            }
        }

        var (translatedText, mode) = Service.configuration.UseCustomLanguage
            ? await MachineTranslate.Translate(message.OriginalText, targetLanguage)
            : (Service.configuration.SelectedTranslationEngine, Service.configuration.LLM_Provider) switch
            {
                (Configuration.TranslationEngine.DeepL, _) =>
                    await DeepLxTranslate.Translate(message, targetLanguage),
                (Configuration.TranslationEngine.LLM, 0) =>
                    await LLMProxyTranslate.Translate(message, targetLanguage),
                (Configuration.TranslationEngine.LLM, 1) =>
                    await OpenAITranslate.Translate(message, targetLanguage, Service.configuration.OpenAI_Model),
                (Configuration.TranslationEngine.LLM, 2) =>
                    await OpenAITranslate.Translate(
                        message, targetLanguage, Service.configuration.LLM_Model,
                        Service.configuration.LLM_API_endpoint, Service.configuration.LLM_API_Key),
                _ => (message.OriginalText, null)
            };

        message.TranslatedContent = translatedText;
        LogRequest(message, mode?.ToString() ?? "none (failed)", started);

        // a null mode means every translator failed; don't remember that
        if (cacheEnabled
            && message.Source != MessageSource.MainWindow
            && mode is not (null or Configuration.TranslationMode.MachineTranslate))
        {
            lock (TranslationCacheLock)
            {
                TranslationCache[cacheKey] = translatedText;
                if (TranslationCache.Count > MAX_CACHE_SIZE)
                    TranslationCache.RemoveAt(0);
            }
            _ = Task.Run(SaveCache);
        }
    }

    public static void ClearTranslationCache()
    {
        lock (TranslationCacheLock)
            TranslationCache.Clear();

        _ = Task.Run(SaveCache);
    }
}
