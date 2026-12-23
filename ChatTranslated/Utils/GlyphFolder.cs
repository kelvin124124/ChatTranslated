using Dalamud.Interface.GameFonts;
using Dalamud.Plugin;
using System;
using System.Collections.Frozen;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ChatTranslated.Utils;

// The game draws anything missing from AXIS as '=', so swap those letters for the closest match.
internal static partial class GlyphFolder
{
    private const string AxisPath = "common/font/axis_12.fdt";

    private static readonly Lazy<FrozenSet<char>> SupportedChars = new(LoadAxisGlyphs);

    private static FrozenSet<char> LoadAxisGlyphs()
    {
        try
        {
            var file = Service.dataManager.GetFile(AxisPath);
            if (file == null)
            {
                Service.pluginLog.Warning($"[GlyphFolder] {AxisPath} not found, folding disabled.");
                return FrozenSet<char>.Empty;
            }

            return new FdtReader(file.Data).Glyphs
                .Where(glyph => glyph.CharInt <= char.MaxValue)
                .Select(glyph => glyph.Char).ToFrozenSet();
        }
        catch (Exception ex)
        {
            Service.pluginLog.Warning($"[GlyphFolder] Failed to read game glyphs, folding disabled: {ex.Message}");
            return FrozenSet<char>.Empty;
        }
    }

    private static readonly Version MinimumChatTwoVersion = new(1, 40, 7);

    private static bool HasGlyphCoverage(IExposedPlugin plugin) =>
        plugin.InternalName == "ChatTwo" && plugin.IsLoaded && (plugin.IsDev || plugin.Version >= MinimumChatTwoVersion);

    // letters with no sensible substitute are left untouched
    public static string Fold(string text)
    {
        if (string.IsNullOrEmpty(text) || Service.pluginInterface.InstalledPlugins.Any(HasGlyphCoverage) || SupportedChars.Value.Count == 0)
            return text;

        var folded = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (IsRenderable(c))
                folded.Append(c);
            else if (TryLookalike(c, out var lookalike) && IsRenderable(lookalike))
                folded.Append(lookalike);
            else
                folded.Append(StripDiacritics(c) ?? c.ToString());
        }
        return folded.ToString();
    }

    // private use area holds the game's own icons
    private static bool IsRenderable(char c) =>
        c < 0x80 || char.IsWhiteSpace(c) || c is >= '\uE000' and <= '\uF8FF' || SupportedChars.Value.Contains(c);

    // drop the accent, keep the base letter
    private static string? StripDiacritics(char c)
    {
        // Normalize rejects anything that is not a valid character on its own: half of a
        // surrogate pair, or an unassigned code point. Neither has a decomposition anyway.
        if (CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.Surrogate or UnicodeCategory.OtherNotAssigned)
            return null;

        var stripped = string.Concat(c.ToString().Normalize(NormalizationForm.FormD)
            .Where(d => CharUnicodeInfo.GetUnicodeCategory(d) != UnicodeCategory.NonSpacingMark));
        return stripped.Length > 0 && stripped.All(IsRenderable) ? stripped : null;
    }
}
