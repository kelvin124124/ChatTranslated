using ChatTranslated.Utils;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ChatTranslated.Translate;

internal static class LanguageDetector
{
    // Preserve display names and ordering used by the saved settings and DeepL.
    internal static readonly Dictionary<string, string> NameToIsoCode = new()
    {
        ["English"] = "en", ["Japanese"] = "ja", ["German"] = "de", ["French"] = "fr",
        ["Chinese (Simplified)"] = "zh", ["Chinese (Traditional)"] = "zh",
        ["Korean"] = "ko", ["Spanish"] = "es", ["Arabic"] = "ar", ["Bulgarian"] = "bg",
        ["Czech"] = "cs", ["Danish"] = "da", ["Dutch"] = "nl", ["Estonian"] = "et",
        ["Finnish"] = "fi", ["Greek"] = "el", ["Hungarian"] = "hu", ["Indonesian"] = "id",
        ["Italian"] = "it", ["Latvian"] = "lv", ["Lithuanian"] = "lt", ["Norwegian Bokmal"] = "nb",
        ["Polish"] = "pl", ["Portuguese"] = "pt", ["Romanian"] = "ro", ["Russian"] = "ru",
        ["Slovak"] = "sk", ["Slovenian"] = "sl", ["Swedish"] = "sv", ["Turkish"] = "tr",
        ["Ukrainian"] = "uk"
    };

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static volatile MixLidRuntime? runtime;
    private static volatile bool disposed;

    internal static bool Unavailable => runtime == null;

    internal static bool ShouldTranslate(Configuration config, string iso)
    {
        if (!config.SelectedSourceLanguages.Exists(name => NameToIsoCode.GetValueOrDefault(name) == iso))
            return false;
        var target = config.EffectiveTargetLanguage;
        if (NameToIsoCode.TryGetValue(target, out var targetIso)) return iso != targetIso;
        return !GTranslate.Language.TryGetLanguage(target, out var custom)
            || !iso.Equals(custom.ISO6391.Split('-')[0], StringComparison.OrdinalIgnoreCase);
    }

    internal static async Task InitializeAsync(string directory)
    {
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (disposed || runtime != null) return;
            runtime = new MixLidRuntime(directory);
        }
        catch (Exception ex)
        {
            Service.pluginLog.Error(ex, "MixLID could not start. Check the model files and native dependencies.");
        }
        finally
        {
            Gate.Release();
        }
    }

    internal static async Task<string[]> DetectAsync(string cleaned)
    {
        var text = MixLidPolicy.DetectionText(cleaned);
        if (text.Length == 0 || disposed) return [];
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (disposed || runtime == null) return [];
            return await Task.Run(() => runtime.Predict(text)).ConfigureAwait(false);
        }
        catch (ArgumentOutOfRangeException)
        {
            Service.pluginLog.Warning("Chat message exceeds the MixLID token limit. Skipping translation.");
            return [];
        }
        catch (Exception ex)
        {
            Service.pluginLog.Warning($"MixLID inference failed ({ex.GetType().Name}). Skipping translation.");
            return [];
        }
        finally
        {
            Gate.Release();
        }
    }

    public static void Dispose()
    {
        disposed = true;
        Gate.Wait();
        try
        {
            runtime?.Dispose();
            runtime = null;
        }
        finally
        {
            Gate.Release();
        }
    }
}
