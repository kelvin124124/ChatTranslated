using Dalamud.Interface.GameFonts;
using System.Collections.Frozen;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ChatTranslated.Utils;

// The game draws anything missing from AXIS as '=', so swap those letters for the closest match.
internal static partial class GlyphFolder
{
    private static readonly FrozenSet<char> SupportedChars =
        new FdtReader(Service.dataManager.GetFile("common/font/axis_12.fdt")!.Data).Glyphs
            .Where(glyph => glyph.CharInt <= char.MaxValue).Select(glyph => glyph.Char).ToFrozenSet();

    // letters with no sensible substitute are left untouched
    public static string Fold(string text)
    {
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
        c < 0x80 || char.IsWhiteSpace(c) || c is >= '\uE000' and <= '\uF8FF' || SupportedChars.Contains(c);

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
