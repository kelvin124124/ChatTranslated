namespace ChatTranslated.Localization;

internal static class Loc
{
    public static string T(string key) =>
        Resources.ResourceManager.GetString(key, Resources.Culture) ?? key;
}
