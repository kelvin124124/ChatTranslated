using ChatTranslated.Chat;
using ChatTranslated.Utils;
using Dalamud.Game.Chat;
using Lingua;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using LinguaLD = Lingua.LanguageDetector;

namespace ChatTranslated.Translate;

internal static class LanguageDetector
{
    private static volatile LinguaLD? _detector;
    private static readonly Lock _buildLock = new();

    private static readonly string[] NgramFiles =
        ["unigrams.json.br", "bigrams.json.br", "trigrams.json.br", "quadrigrams.json.br", "fivegrams.json.br"];

    private const string ModelBaseUrl =
        "https://raw.githubusercontent.com/searchpioneer/lingua-dotnet/1.0.5/src/Lingua/LanguageModels";

    // Core languages shipped with the plugin
    private static readonly HashSet<string> ShippedIsoCodes = ["en", "ja", "de", "fr", "zh", "ko", "es"];

    // display name, Lingua enum (ISO codes from LanguageInfo.IsoCode6391)
    public static readonly (string Name, Language Lang)[] LanguageTable =
    [
        ("English",               Language.English),
        ("Japanese",              Language.Japanese),
        ("German",                Language.German),
        ("French",                Language.French),
        ("Chinese (Simplified)",  Language.Chinese),
        ("Chinese (Traditional)", Language.Chinese),
        ("Korean",                Language.Korean),
        ("Spanish",               Language.Spanish),
        ("Arabic",                Language.Arabic),
        ("Bulgarian",             Language.Bulgarian),
        ("Czech",                 Language.Czech),
        ("Danish",                Language.Danish),
        ("Dutch",                 Language.Dutch),
        ("Estonian",              Language.Estonian),
        ("Finnish",               Language.Finnish),
        ("Greek",                 Language.Greek),
        ("Hungarian",             Language.Hungarian),
        ("Indonesian",            Language.Indonesian),
        ("Italian",               Language.Italian),
        ("Latvian",               Language.Latvian),
        ("Lithuanian",            Language.Lithuanian),
        ("Norwegian Bokmal",      Language.Bokmal),
        ("Polish",                Language.Polish),
        ("Portuguese",            Language.Portuguese),
        ("Romanian",              Language.Romanian),
        ("Russian",               Language.Russian),
        ("Slovak",                Language.Slovak),
        ("Slovenian",             Language.Slovene),
        ("Swedish",               Language.Swedish),
        ("Turkish",               Language.Turkish),
        ("Ukrainian",             Language.Ukrainian),
    ];

    private static string IsoOf(Language language) =>
        LanguageInfo.IsoCode6391(language).ToString().ToLowerInvariant();

    internal static readonly Dictionary<string, string> NameToIsoCode =
        LanguageTable.ToDictionary(e => e.Name, e => IsoOf(e.Lang));

    private static readonly Dictionary<XivChatType, (int Tick, string? Iso)> _lastChannelDetection = [];

    // Returns Lingua's top detected language as (confidence score, ISO 639-1 code).
    // Returns (0.0, null) for undetectable text (emoji, numbers, Language.Unknown).
    private static (double Score, string? Iso) GetLinguaResult(string text)
    {
        var detector = _detector;
        if (detector == null) return (0.0, null);

        var top = detector.ComputeLanguageConfidenceValues(text).FirstOrDefault();
        if (top.Key == Language.Unknown) return (0.0, null);
        return (top.Value, IsoOf(top.Key));
    }

    private static readonly ILookup<string, string> IsoToNames =
        NameToIsoCode.ToLookup(pair => pair.Value, pair => pair.Key);

    internal static bool ShouldTranslate(string? iso)
    {
        var config = Service.configuration;
        if (iso == null || !IsoToNames.Contains(iso) || NameToIsoCode.GetValueOrDefault(config.EffectiveTargetLanguage) == iso)
            return false;

        var selected = IsoToNames[iso].Any(config.ActiveLanguages.Contains);
        return config.IsInclusive ? selected : !selected;
    }

#if DEBUG
    public static bool IsKnownLanguageOrMeaningless(string text)
    {
        var language = _detector?.DetectLanguageOf(text) ?? Language.Unknown;
        return language == Language.Unknown || IsoToNames[IsoOf(language)].Any(Service.configuration.KnownLanguages.Contains);
    }
#endif

    internal static async Task<string?> DetectIsoAsync(Message message)
    {
        var text = message.CleanedContent;
        if (Service.configuration.SelectedDetectionSource == Configuration.DetectionSource.Online)
        {
            var iso = await MachineTranslate.DetectIsoAsync(text)
                ?? (await Task.Run(() => GetLinguaResult(text))).Iso;
            UpdateChannelCache(message.Type, iso);
            return iso;
        }

        var (reliability, linguaIso) = await ComputeReliabilityAsync(text, message.Type);
        if (reliability >= 0.40) return linguaIso;

        var fallback = await MachineTranslate.DetectIsoAsync(text, googleOnly: true);
        if (fallback != null) UpdateChannelCache(message.Type, fallback);
        return fallback ?? linguaIso;
    }

    private static async Task<(double Reliability, string? Iso)> ComputeReliabilityAsync(string text, XivChatType channel)
    {
        var (confidence, linguaIso) = await Task.Run(() => GetLinguaResult(text));

        if (linguaIso == "en" && PhraseFilter.HasEnToken(text))
            confidence = Math.Min(confidence + 0.10, 1.0);

        double lengthFactor = Math.Clamp((text.Length + text.Count(IsCJK) * 2) / 20.0, 0.0, 1.0);  // length of incoming text, higher is better, 3x for CJK chars
        double channelBoost = GetChannelBoost(channel, linguaIso, lengthFactor); // +boost if Lingua result consistent with recent detection, -boost if inconsistent
        double reliability = Math.Clamp((confidence * lengthFactor) + (channelBoost * (1.0 - lengthFactor) * 0.5), 0.0, 1.0);

        Service.pluginLog.Debug($"Confidence for '{text}': {reliability:F2} (lingua={confidence:F2} [{linguaIso ?? "?"}], length={lengthFactor:F2}, channelBoost={channelBoost:F2})");
        return (reliability, linguaIso);
    }

    internal static bool IsCJK(char c) =>
        c >= '\u2E80' && c <= '\u9FFF' || c >= '\uAC00' && c <= '\uD7AF' || c >= '\uFF65' && c <= '\uFF9F';

    private static double GetChannelBoost(XivChatType channel, string? linguaIso, double lengthFactor)
    {
        if (linguaIso == null || !_lastChannelDetection.TryGetValue(channel, out var cache) || cache.Iso == null)
            return 0.0;

        var elapsed = Environment.TickCount - cache.Tick;
        if (elapsed >= 300_000)  // 5 mins
            return 0.0;

        double decay = Math.Exp(-elapsed * Math.Log(2) / 150_000);
        return cache.Iso == linguaIso
            ? +decay * Math.Max(1.0 - lengthFactor, 0.15) * 0.7  // agrees
            : -decay * (1.0 - lengthFactor) * 0.15;  // disagrees
    }

    internal static void UpdateChannelCache(XivChatType channel, string? iso)
        => _lastChannelDetection[channel] = (Environment.TickCount, iso);

    private static Language[] ModelLanguages(List<string> selected) =>
        LanguageTable.Where(e => ShippedIsoCodes.Contains(NameToIsoCode[e.Name]) || selected.Contains(e.Name))
            .Select(e => e.Lang).Distinct().ToArray();

    public static async Task RebuildDetectorAsync()
    {
        try
        {
            var languages = ModelLanguages(Service.configuration.ActiveLanguages);
            var modelsDir = Path.Combine(Service.pluginInterface.AssemblyLocation.DirectoryName!, "Lingua", "LanguageModels");
            foreach (var iso in languages.Select(IsoOf).Except(ShippedIsoCodes))
                await DownloadLanguageModelAsync(iso, Path.Combine(modelsDir, iso)).ConfigureAwait(false);

            lock (_buildLock)
            {
                var old = _detector;
                _detector = LanguageDetectorBuilder
                    .FromLanguages(languages)
                    .WithMinimumRelativeDistance(0.2)
                    .WithLanguageModelsDirectory(modelsDir)
                    .WithPreloadedLanguageModels()
                    .Build();
                old?.UnloadLanguageModels();
            }

            Service.pluginLog.Info($"Lingua detector rebuilt with {languages.Length} languages.");
        }
        catch (Exception ex)
        {
            Service.pluginLog.Error(ex, "Failed to build Lingua detector.");
        }
    }

    private static async Task DownloadLanguageModelAsync(string isoCode, string langDir)
    {
        if (NgramFiles.All(f => File.Exists(Path.Combine(langDir, f)))) return;

        Service.pluginLog.Info($"Downloading language model for '{isoCode}'...");
        Directory.CreateDirectory(langDir);

        foreach (var ngramFile in NgramFiles)
        {
            var url = $"{ModelBaseUrl}/{isoCode}/{ngramFile}";
            var filePath = Path.Combine(langDir, ngramFile);

            try
            {
                var bytes = await TranslationHandler.HttpClient.GetByteArrayAsync(url);
                await File.WriteAllBytesAsync(filePath, bytes);
            }
            catch (HttpRequestException ex)
            {
                Service.pluginLog.Warning($"Failed to download {url}: {ex.Message}");
            }
        }
    }

    public static void Dispose()
    {
        lock (_buildLock)
        {
            _detector?.UnloadLanguageModels();
            _detector = null;
        }
    }
}
