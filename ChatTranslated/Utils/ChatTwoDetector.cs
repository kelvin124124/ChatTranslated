using Dalamud.Plugin;
using System;
using System.Linq;

namespace ChatTranslated.Utils;

// Chat 2 draws the log with its own font, so it can show what the game font cannot.
internal static class ChatTwoDetector
{
    // Placeholder: no release has the extra glyphs yet. Set the real version once this ships:
    // https://github.com/Infiziert90/ChatTwo/pull/192
    private static readonly Version MinimumGlyphCoverage = new(1, 50, 0);

    private static IExposedPlugin? ChatTwo => Service.pluginInterface.InstalledPlugins
        .FirstOrDefault(plugin => plugin.InternalName == "ChatTwo" && plugin.IsLoaded);

    public static bool IsLoaded => ChatTwo != null;

    // a local build keeps the old version number, so trust whoever compiled it
    public static bool HasGlyphCoverage =>
        ChatTwo is { } chatTwo && (chatTwo.Version >= MinimumGlyphCoverage || chatTwo.IsDev);
}
