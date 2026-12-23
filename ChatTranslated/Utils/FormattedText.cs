using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using System;
using System.Numerics;
using System.Text.RegularExpressions;

namespace ChatTranslated.Utils;

internal static partial class FormattedText
{
    private const string OpenTag = "[hl]";
    private const string CloseTag = "[/hl]";

    private static readonly Vector4 HighlightColor = new(1.00f, 0.45f, 0.25f, 1.0f);

    [GeneratedRegex(@"\s+|\S+")]
    private static partial Regex TokenRegex();

    public static string Strip(string text) =>
        text.Replace(OpenTag, "").Replace(CloseTag, "");

    public static void Draw(string text)
    {
        float maxWidth = ImGui.GetContentRegionAvail().X;
        uint disabled = ImGui.GetColorU32(ImGuiCol.TextDisabled);
        uint accent = ImGui.GetColorU32(HighlightColor);
        float x = 0;
        bool firstOnLine = true;

        // Localized help alternates plain and highlighted spans.
        var spans = text.Split([OpenTag, CloseTag], StringSplitOptions.None);
        for (int i = 0; i < spans.Length; i++)
        {
            using var color = ImRaii.PushColor(ImGuiCol.Text, i % 2 == 0 ? disabled : accent);
            foreach (Match match in TokenRegex().Matches(spans[i]))
            {
                var token = match.Value;
                var width = ImGui.CalcTextSize(token).X;
                if (!firstOnLine && x + width > maxWidth)
                {
                    x = 0;
                    firstOnLine = true;
                    if (string.IsNullOrWhiteSpace(token)) continue;
                }

                if (!firstOnLine) ImGui.SameLine(0, 0);
                ImGui.TextUnformatted(token);
                firstOnLine = token.Contains('\n');
                x = firstOnLine ? 0 : x + width;
            }
        }
    }
}
