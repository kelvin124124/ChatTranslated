using ChatTranslated.Localization;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using System;
using System.Globalization;
using System.Linq;

namespace ChatTranslated.Windows.ConfigTabs;

public class GeneralTab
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

#if DEBUG
    private static string testInput = "";
#endif

    public void Draw(Configuration configuration)
    {
        void Toggle(string label, ref bool value)
        {
            if (ImGui.Checkbox(label, ref value)) configuration.Save();
        }

        Toggle(Resources.EnablePlugin, ref configuration.Enabled);
        Toggle(Resources.EnableInDuties, ref configuration.EnabledInDuty);
        ImGui.Separator();
        Toggle(Resources.ChatIntegration, ref configuration.ChatIntegration);
        if (configuration.ChatIntegration)
        {
            using var indent = ImRaii.PushIndent(20f, scaled: false);
            Toggle(Resources.ChatIntegration_HideOriginal, ref configuration.ChatIntegration_HideOriginal);
            Toggle(Resources.ChatIntegration_ShowColoredText, ref configuration.ChatIntegration_ShowColoredText);
            Toggle(Resources.ChatIntegration_UseEchoChannel, ref configuration.ChatIntegration_UseEchoChannel);
        }
        ImGui.Separator();
        DrawPluginLangSelection(configuration);

#if DEBUG
        ImGui.Separator();

        // input field for test text
        ImGui.InputText("##TestInput", ref testInput);

        // send for language detection
        if (ImGui.Button("Magic button"))
            Service.pluginLog.Info($"IsKnownLanguage returned: {LanguageDetector.IsKnownLanguageOrMeaningless(testInput)} for input: {testInput}");
#endif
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
