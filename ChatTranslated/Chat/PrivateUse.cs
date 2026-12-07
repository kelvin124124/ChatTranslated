using System.Text.RegularExpressions;

namespace ChatTranslated.Chat;

internal static partial class PrivateUse
{
    [GeneratedRegex(@"[\uE000-\uF8FF]+")]
    private static partial Regex Regex();

    public static string Strip(string text) => Regex().Replace(text, string.Empty);

    public static string ToReplacementChar(string text) => Regex().Replace(text, "\uFFFD");
}
