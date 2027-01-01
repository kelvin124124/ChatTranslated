using ChatTranslated.Utils;
using Microsoft.ML.OnnxRuntime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics.Tensors;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tokenizer = Tokenizers.HuggingFace.Tokenizer.Tokenizer;

namespace ChatTranslated.Translate;

internal sealed partial class MixLidRuntime : IDisposable
{
    private readonly string?[] languages;
    private readonly Tokenizer tokenizer;
    private readonly InferenceSession session;

    // Dalamud loads native libraries from a temporary copy and cannot delete it, so load them from the plugin folder.
    static MixLidRuntime()
    {
        OrtEnv.DisableDllImportResolver = true;
        foreach (var type in (Type[])[typeof(OrtEnv), typeof(Tokenizer)])
            NativeLibrary.SetDllImportResolver(type.Assembly, (name, _, _) =>
                NativeLibrary.Load(Path.Combine(Service.pluginInterface.AssemblyLocation.DirectoryName!, $"{name}.dll")));
    }

    internal MixLidRuntime(string directory)
    {
        using var config = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "config.json")));
        languages = config.RootElement.GetProperty("id2label").EnumerateObject()
            .OrderBy(label => int.Parse(label.Name))
            .Select(label => ToLanguage(label.Value.GetString()!))
            .ToArray();
        tokenizer = Tokenizer.FromFile(Path.Combine(directory, "tokenizer.json"));
        using var options = new SessionOptions { IntraOpNumThreads = 1, EnableCpuMemArena = false };
        session = new InferenceSession(Path.Combine(directory, "int8.onnx"), options);
    }

    internal string[] Predict(string message)
    {
        var text = DetectionText(message);
        if (text.Length == 0) return [];

        var encoding = tokenizer.Encode(text, addSpecialTokens: true, includeOffsets: true,
            includeSpecialTokensMask: true, charOffsets: false).First();
        var ids = encoding.Ids.Select(id => (long)id).ToArray();
        if (ids.Length > 512) return [];

        // Offsets count UTF-8 bytes. Several tokens can cover the same character, so count each span once.
        var bytes = Encoding.UTF8.GetBytes(text);
        HashSet<(int, int)> seen = [];
        List<int> voters = [];
        for (var i = 0; i < ids.Length; i++)
        {
            var start = (int)encoding.Offsets[i].Start;
            var end = (int)encoding.Offsets[i].End;
            if (encoding.SpecialTokensMask[i] == 0 && end > start && seen.Add((start, end))
                && !bytes.AsSpan(start..end).Trim((byte)' ').IsEmpty)
                voters.Add(i);
        }

        using var input = OrtValue.CreateTensorValueFromMemory(ids, [1, ids.Length]);
        using var options = new RunOptions();
        using var results = session.Run(options, ["ids"], [input], ["logits"]);
        return Vote(results[0].GetTensorDataAsSpan<float>(), voters);
    }

    // The primary language has the highest total probability. Others qualify with a strong unbroken run of tokens.
    private string[] Vote(ReadOnlySpan<float> logits, List<int> voters)
    {
        var totals = new Dictionary<string, double>();
        var secondary = new HashSet<string>();
        string? previous = null;
        double run = 0;
        var probabilities = new float[languages.Length];
        foreach (var index in voters)
        {
            TensorPrimitives.SoftMax(logits.Slice(index * languages.Length, languages.Length), probabilities);
            var winner = TensorPrimitives.IndexOfMax(probabilities);
            if (languages[winner] is not { } language) continue;

            for (var i = 0; i < languages.Length; i++)
                if (languages[i] is { } iso)
                    totals[iso] = totals.GetValueOrDefault(iso) + probabilities[i];

            run = (language == previous ? run : 0) + probabilities[winner];
            previous = language;
            if (run >= (language == "en" ? 4.0 : 2.5)) secondary.Add(language);
        }

        if (totals.Count == 0) return [];
        var primary = totals.MaxBy(pair => pair.Value).Key;
        secondary.Remove(primary);
        return [primary, .. secondary];
    }

    // Keep unrecognized languages in the vote. The chat gate rejects unsupported
    // winners instead of promoting the next supported language.
    // Their ISO 639-3 code can still be a reverse translation target in the main window.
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
        var other => other
    };

    // ASCII boundaries allow adjacent CJK text. Keep ambiguous words like
    // WAR and SAM, and require uppercase for the short tank abbreviations.
    [GeneratedRegex(@"(?<![A-Za-z0-9_])(?:(?i:pld|drk|gnb|whm|ast|sge|mnk|drg|nin|rpr|vpr|brd|mch|dnc|blm|smn|rdm|pct|blu|[ht][12]|d[1-4]|dps|[pmae](?:1[0-2]|[1-9])s)|MT|OT|ST)(?![A-Za-z0-9_])|(?i:<se\.(?:1[0-6]|[1-9])>)", RegexOptions.CultureInvariant)]
    private static partial Regex GameCodeRegex();

    // Match URL characters without swallowing adjacent Japanese or other CJK text.
    [GeneratedRegex(@"(?:https?://|www\.)[a-z0-9._~:/?#\[\]@!$&'()*+,;=%-]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlRegex();

    private static string DetectionText(string text)
    {
        var masked = UrlRegex().Replace(text, " ");
        masked = GameCodeRegex().Replace(masked, " ");
        if (masked == text) return text;
        return masked.EnumerateRunes().Any(Rune.IsLetter)
            ? string.Join(' ', masked.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            : string.Empty;
    }

    public void Dispose()
    {
        tokenizer.Dispose();
        session.Dispose();
    }
}
