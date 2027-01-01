using ChatTranslated.Chat;
using ChatTranslated.Localization;
using ChatTranslated.Utils;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using System;
using System.Globalization;
using System.Linq;

namespace ChatTranslated.Windows.ConfigTabs;

public static class GeneralTab
{
    private static readonly (string Name, string Culture)[] DisplayLanguages =
    [
        ("English", "en-US"),
        ("Japanese", "ja-JP"),
        ("German", "de-DE"),
        ("French", "fr-FR"),
        ("Chinese (Simplified)", "zh-CN"),
        ("Chinese (Traditional)", "zh-TW"),
        ("Korean", "ko-KR"),
        ("Spanish", "es-ES"),
    ];

    public static void Draw(Configuration configuration)
    {
        DrawPluginToggles(configuration);
        ImGui.Separator();
        DrawChatIntegrationSettings(configuration);
        ImGui.Separator();
        DrawPluginLangSelection(configuration);
    }

    private static void DrawPluginToggles(Configuration configuration)
    {
        if (ImGui.Checkbox(Resources.EnablePlugin, ref configuration.Enabled))
            configuration.Save();
    }

    private static void DrawChatIntegrationSettings(Configuration configuration)
    {
        if (ImGui.Checkbox(Resources.ChatIntegration, ref configuration.ChatIntegration))
            configuration.Save();

        if (configuration.ChatIntegration)
        {
            using (ImRaii.PushIndent(20f, scaled: false))
            {
                var hasChatTwo = ChatTwoDetector.IsLoaded;
                using (ImRaii.Disabled(hasChatTwo))
                {
                    if (ImGui.Checkbox(Resources.ChatIntegration_Inline, ref configuration.ChatIntegration_Inline))
                    {
                        configuration.Save();
                        if (configuration.ChatIntegration_Inline) InlineTranslation.Enable();
                        else InlineTranslation.Disable();
                    }
                }

                if (hasChatTwo)
                {
                    ImGui.SameLine();
                    ImGui.TextDisabled(Resources.NotAvailableInChatTwo);
                }

                if (ImGui.Checkbox(Resources.ChatIntegration_ColorTranslation, ref configuration.ChatIntegration_ColorTranslation))
                    configuration.Save();
            }
        }
    }

    private static void DrawPluginLangSelection(Configuration configuration)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(Resources.PluginUILanguage);

        int currentIndex = Array.FindIndex(DisplayLanguages, e => e.Name == configuration.SelectedPluginLanguage);
        if (currentIndex < 0) currentIndex = 0;

        string[] localizedNames = [.. DisplayLanguages.Select(e => Loc.T(e.Name))];
        if (ImGui.Combo("##pluginLanguage", ref currentIndex, localizedNames, DisplayLanguages.Length))
        {
            configuration.SelectedPluginLanguage = DisplayLanguages[currentIndex].Name;
            configuration.Save();
            SetLanguageCulture(configuration.SelectedPluginLanguage);
        }

        if (ImGui.Button("Help with localization!"))
        {
            Dalamud.Utility.Util.OpenLink("https://hosted.weblate.org/projects/chattranslated/");
        }
    }

    internal static void SetLanguageCulture(string langName)
    {
        var match = Array.FindIndex(DisplayLanguages, e => e.Name == langName);
        Resources.Culture = new CultureInfo(match >= 0 ? DisplayLanguages[match].Culture : "en-US");
    }
}
