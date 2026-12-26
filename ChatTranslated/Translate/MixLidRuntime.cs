using ChatTranslated.Utils;
using Microsoft.ML.OnnxRuntime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics.Tensors;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tokenizer = Tokenizers.HuggingFace.Tokenizer.Tokenizer;

namespace ChatTranslated.Translate;

/// <summary>Local single-window MixLID inference. The caller serializes loading, prediction and disposal.</summary>
internal sealed class MixLidRuntime : IDisposable
{
    private const int MaxTokens = 512;
    private readonly Tokenizer tokenizer;
    private readonly InferenceSession session;
    private readonly MixLidPolicy policy;

    internal MixLidRuntime(string directory)
    {
        var config = Path.Combine(directory, AssetManifest.Labels);
        using var document = JsonDocument.Parse(File.ReadAllBytes(config));
        var labels = document.RootElement.GetProperty("id2label").EnumerateObject()
            .OrderBy(p => int.Parse(p.Name))
            .Select(p => p.Value.GetString()!)
            .ToArray();
        policy = new MixLidPolicy(labels);

        using var options = new SessionOptions
        {
            IntraOpNumThreads = 1,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
        };
        options.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        session = new InferenceSession(Path.Combine(directory, AssetManifest.Graph), options);
        try
        {
            if (session.InputNames is not ["ids"] || session.OutputNames is not ["logits"]
                || session.OutputMetadata["logits"].Dimensions is not [1 or -1, _, var width] || width != labels.Length)
                throw new InvalidDataException("Incompatible MixLID graph.");
            tokenizer = Tokenizer.FromFile(Path.Combine(directory, AssetManifest.Tokenizer));
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    internal (long[] Ids, List<int> Kept) Encode(string text)
    {
        var encoding = tokenizer.Encode(text, addSpecialTokens: true, includeOffsets: true,
            includeSpecialTokensMask: true, charOffsets: false).First();
        if (encoding.Ids.Count > MaxTokens)
            throw new ArgumentOutOfRangeException(nameof(text), "Message exceeds MixLID chat token limit.");

        // Native byte offsets are into the original UTF-8 input, not .NET UTF-16.
        // Several fallback pieces can describe the same Unicode character.
        var bytes = Encoding.UTF8.GetBytes(text);
        HashSet<(int, int)> seen = [];
        List<int> kept = [];
        for (var i = 0; i < encoding.Ids.Count; i++)
        {
            var span = encoding.Offsets[i];
            var start = checked((int)span.Start);
            var end = checked((int)span.End);
            if (encoding.SpecialTokensMask[i] != 0 || end <= start || !seen.Add((start, end))
                || bytes.AsSpan(start, end - start).Trim((byte)' ').IsEmpty)
                continue;
            kept.Add(i);
        }
        return (encoding.Ids.Select(id => (long)id).ToArray(), kept);
    }

    internal IDisposableReadOnlyCollection<OrtValue> Run(long[] ids)
    {
        using var input = OrtValue.CreateTensorValueFromMemory(ids, [1, ids.Length]);
        using var options = new RunOptions();
        return session.Run(options, session.InputNames, [input], session.OutputNames);
    }

    internal string[] Predict(string text)
    {
        var (ids, kept) = Encode(text);
        if (kept.Count == 0) return [];

        using var results = Run(ids);
        var candidates = policy.Candidates(results[0].GetTensorDataAsSpan<float>(), kept);

        Service.pluginLog.Debug($"MixLID detected {string.Join(", ", candidates)} for {text}");

        return candidates;
    }

    public void Dispose()
    {
        tokenizer.Dispose();
        session.Dispose();
    }
}

internal sealed partial class MixLidPolicy(string[] labels)
{
    private const double SecondaryThreshold = 2.5;
    private const double SecondaryEnglishThreshold = 4.0;
    private readonly string?[] languages = labels.Select(ToLanguage).ToArray();

    // Keep unrecognized languages in the vote. The chat gate rejects unsupported
    // winners instead of promoting the next supported language.
    private static string? ToLanguage(string label) => label.Split('_')[0] switch
    {
        "NUM" or "PUNCT" or "SYM" => null,
        "eng" => "en", "jpn" => "ja", "deu" => "de", "fra" => "fr",
        "cmn" => "zh", "kor" => "ko", "spa" => "es", "ara" => "ar",
        "bul" => "bg", "ces" => "cs", "dan" => "da", "nld" => "nl",
        "ekk" => "et", "fin" => "fi", "ell" => "el", "hun" => "hu",
        "ind" => "id", "ita" => "it", "lvs" => "lv", "lit" => "lt",
        "nob" => "nb", "pol" => "pl", "por" => "pt", "ron" => "ro",
        "rus" => "ru", "slk" => "sk", "slv" => "sl", "swe" => "sv",
        "tur" => "tr", "ukr" => "uk",
        "lat" => "la", "hin" => "hi", "tha" => "th",
        _ => label
    };

    // ASCII boundaries allow adjacent CJK text. Keep ambiguous words like
    // WAR and SAM, and require uppercase for the short tank abbreviations.
    [GeneratedRegex(@"(?<![A-Za-z0-9_])(?:(?i:pld|drk|gnb|whm|ast|sge|mnk|drg|nin|rpr|vpr|brd|mch|dnc|blm|smn|rdm|pct|blu|[ht][12]|d[1-4]|dps|[pmae](?:1[0-2]|[1-9])s)|MT|OT|ST)(?![A-Za-z0-9_])|(?i:<se\.(?:1[0-6]|[1-9])>)", RegexOptions.CultureInvariant)]
    private static partial Regex GameCodeRegex();

    // Match URL characters without swallowing adjacent Japanese or other CJK text.
    [GeneratedRegex(@"(?:https?://|www\.)[a-z0-9._~:/?#\[\]@!$&'()*+,;=%-]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceRegex();

    internal static string DetectionText(string text)
    {
        var masked = UrlRegex().Replace(text, " ");
        masked = GameCodeRegex().Replace(masked, " ");
        if (masked == text) return text;
        return masked.EnumerateRunes().Any(Rune.IsLetter)
            ? SpaceRegex().Replace(masked, " ").Trim()
            : string.Empty;
    }

    internal string[] Candidates(ReadOnlySpan<float> logits, List<int> kept)
    {
        var totals = new Dictionary<string, double>();
        var secondary = new HashSet<string>();
        string? previous = null;
        double run = 0;
        Span<double> probabilities = stackalloc double[languages.Length];
        foreach (var index in kept)
        {
            var token = logits.Slice(index * languages.Length, languages.Length);
            var winner = TensorPrimitives.IndexOfMax(token);
            if (languages[winner] is not { } language) continue;

            for (var i = 0; i < token.Length; i++)
                probabilities[i] = token[i] - token[winner];
            TensorPrimitives.SoftMax<double>(probabilities, probabilities);

            // The primary vote includes the full distribution on each voting
            // token. Secondary evidence only counts tokens won by that language.
            for (var i = 0; i < token.Length; i++)
                if (languages[i] is { } iso)
                    totals[iso] = totals.GetValueOrDefault(iso) + probabilities[i];

            // Don't combine unrelated snippets across intervening language votes.
            run = (language == previous ? run : 0) + probabilities[winner];
            previous = language;
            if (run >= (language == "en" ? SecondaryEnglishThreshold : SecondaryThreshold))
                secondary.Add(language);
        }

        if (totals.Count == 0) return [];
        var primary = totals.OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal).First().Key;
        secondary.Remove(primary);
        return [primary, .. secondary];
    }
}
