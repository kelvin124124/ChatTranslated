using ChatTranslated.Chat;
using ChatTranslated.Utils;
using Dalamud.Networking.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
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

    internal static HttpRequestMessage JsonPost(string url, object body, JsonSerializerOptions? options = null) =>
        new(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, options), Encoding.UTF8, "application/json")
        };

    internal static async Task<JsonElement> SendJsonAsync(HttpRequestMessage request)
    {
        using var response = await HttpClient.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>().ConfigureAwait(false);
    }

    internal static string RequireTranslation(JsonElement value, string? original = null)
    {
        var text = value.GetString()?.Trim();
        if (string.IsNullOrEmpty(text) || text == original)
            throw new JsonException("No translation returned.");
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
            var path = CacheFilePath;
            if (!File.Exists(path)) return;

            var json = File.ReadAllText(path);
            var entries = JsonSerializer.Deserialize<List<string[]>>(json);
            if (entries == null) return;

            lock (TranslationCacheLock)
            {
                TranslationCache.Clear();
                foreach (var pair in entries.TakeLast(MAX_CACHE_SIZE))
                {
                    // language\0text; drop legacy text-only keys
                    if (pair is [var key, var translation] && key.Contains('\0'))
                        TranslationCache.TryAdd(key, translation);
                }
                Service.pluginLog.Information($"[TranslationHandler] Loaded {TranslationCache.Count} cache entries.");
            }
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
                var path = CacheFilePath;
                var entries = TranslationCache.Select(pair => new[] { pair.Key, pair.Value });
                var tempPath = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
                try
                {
                    File.WriteAllText(tempPath, JsonSerializer.Serialize(entries));
                    File.Move(tempPath, path, overwrite: true);
                }
                finally
                {
                    File.Delete(tempPath);
                }
            }
        }
        catch (Exception ex)
        {
            Service.pluginLog.Warning($"[TranslationHandler] Failed to save cache: {ex.Message}");
        }
    }

    // Called under TranslationCacheLock.
    private static bool TryRefreshEntry(string key, out string? translation)
    {
        if (!TranslationCache.Remove(key, out translation)) return false;
        TranslationCache.Add(key, translation);
        return true;
    }

    private static string CacheKey(string targetLanguage, string originalText) =>
        targetLanguage + "\0" + originalText;

    public static async Task TranslateMessage(Message message, string? targetLanguage = null)
    {
        var config = Service.configuration;
        targetLanguage ??= config.EffectiveTargetLanguage;

        var cacheKey = config.EnableTranslationCache ? CacheKey(targetLanguage, message.OriginalText) : null;
        if (cacheKey != null)
        {
            lock (TranslationCacheLock)
            {
                if (TryRefreshEntry(cacheKey, out var translation))
                {
                    message.TranslatedContent = translation;
                    return;
                }
            }
        }

        var (translatedText, mode) = config.UseCustomLanguage
            ? await MachineTranslate.Translate(message.OriginalText, targetLanguage)
            : (config.SelectedTranslationEngine, config.LLM_Provider) switch
            {
                (Configuration.TranslationEngine.DeepL, _) =>
                    await DeeplsTranslate.Translate(message.OriginalText, targetLanguage),
                (Configuration.TranslationEngine.LLM, 0) =>
                    await LLMProxyTranslate.Translate(message, targetLanguage),
                (Configuration.TranslationEngine.LLM, 1) =>
                    await OpenAITranslate.Translate(message, targetLanguage, config.OpenAI_Model),
                (Configuration.TranslationEngine.LLM, 2) =>
                    await OpenAITranslate.Translate(
                        message, targetLanguage, config.LLM_Model,
                        config.LLM_API_endpoint, config.LLM_API_Key),
                _ => (message.OriginalText, null)
            };

        message.TranslatedContent = translatedText;
        message.TranslationMode = mode;

        if (cacheKey == null || message.Source == MessageSource.MainWindow
            || mode is null or Configuration.TranslationMode.MachineTranslate) return;

        lock (TranslationCacheLock)
        {
            // A concurrent request may have finished first.
            if (TryRefreshEntry(cacheKey, out _)) return;
            TranslationCache.Add(cacheKey, translatedText);
            if (TranslationCache.Count > MAX_CACHE_SIZE)
                TranslationCache.RemoveAt(0);
        }
        _ = Task.Run(SaveCache);
    }

    public static void ClearTranslationCache()
    {
        lock (TranslationCacheLock)
            TranslationCache.Clear();

        _ = Task.Run(SaveCache);
    }
}
