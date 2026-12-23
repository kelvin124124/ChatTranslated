using ChatTranslated.Localization;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility.Raii;
using GTranslate;
using System;
using System.Linq;
using System.Numerics;

namespace ChatTranslated.Windows.ConfigTabs;

public class LanguagesTab
{
    internal static readonly string[] SupportedLanguages =
        [.. LanguageDetector.LanguageTable.Select(entry => entry.Name)];

    public void Draw(Configuration configuration)
    {
        DrawDetectionSettings(configuration, wizard: false);
        ImGui.Separator();
        DrawLanguageListSelection(configuration);
        ImGui.Separator();
        DrawTargetLangSelection(configuration);
    }

    internal static void DrawDetectionSettings(Configuration configuration, bool wizard)
    {
        int source = (int)configuration.SelectedDetectionSource;
        if (Combo(Resources.DetectionSource_Label, wizard ? "##wizardDetectionSource" : "##DetectionSourceCombo",
                [Resources.DetectionSource_Local, Resources.DetectionSource_Online], ref source))
        {
            configuration.SelectedDetectionSource = (Configuration.DetectionSource)source;
            configuration.Save();
        }
        Help(configuration.SelectedDetectionSource == Configuration.DetectionSource.Online
            ? Resources.DetectionSource_Online_Help : Resources.DetectionSource_Local_Help);

        if (wizard) ImGui.Spacing();
        ImGui.Separator();
        if (wizard) ImGui.Spacing();

        int mode = (int)configuration.SelectedLanguageSelectionMode;
        if (Combo(Resources.SelectionMode_Label, wizard ? "##wizardSelectionMode" : "##SelectionModeCombo",
                [Resources.SelectionMode_Inclusive, Resources.SelectionMode_Exclusive], ref mode))
        {
            configuration.SelectedLanguageSelectionMode = (Configuration.LanguageSelectionMode)mode;
            configuration.Save();
            if (!wizard) _ = LanguageDetector.RebuildDetectorAsync();
        }
        Help(configuration.IsInclusive ? Resources.SelectionMode_Inclusive_Help : Resources.SelectionMode_Exclusive_Help);

        bool Combo(string label, string id, string[] options, ref int selected)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            ImGui.SameLine();
            if (wizard) ImGui.SetNextItemWidth(280);
            return ImGui.Combo(id, ref selected, options, options.Length);
        }

        void Help(string text)
        {
            if (!wizard)
                ImGui.TextDisabled(FormattedText.Strip(text));
            else
                using (ImRaii.PushIndent(20f, scaled: false))
                    FormattedText.Draw(text);
        }
    }

    private static void DrawLanguageListSelection(Configuration configuration)
    {
        var isInclusive = configuration.IsInclusive;
        string header = isInclusive ? Resources.SourceLanguages_Header : Resources.My_Languages;
        string explanation = isInclusive ? Resources.SourceLanguages_Explanation : Resources.My_Languages_Explanation;
        string idSuffix = isInclusive ? "##sourceLangSelection" : "##KnownLanguagesSelection";
        string checkboxSuffix = isInclusive ? "##source" : "##known";

        if (ImGui.CollapsingHeader(header + idSuffix, ImGuiTreeNodeFlags.DefaultOpen))
        {
            using var child = ImRaii.Child("languageList" + idSuffix, new Vector2(0, 7 * ImGui.GetFrameHeightWithSpacing()), true);
            foreach (var language in SupportedLanguages)
            {
                if (!ConfigWindow.DrawListCheckbox(language + checkboxSuffix, configuration.ActiveLanguages, language)) continue;
                configuration.Save();
                _ = LanguageDetector.RebuildDetectorAsync();
            }
        }

        ImGui.TextDisabled(explanation);
    }

    private static void DrawTargetLangSelection(Configuration configuration)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(Resources.TargetLang);
        ImGui.SameLine();

        using (ImRaii.Disabled(configuration.UseCustomLanguage))
            DrawTargetLanguageCombo(configuration, "##targetLanguage", 7);

        if (ImGui.CollapsingHeader(Resources.CustomTargetLanguageHeader))
            DrawCustomLanguage(configuration);

        ImGui.TextDisabled("Regarding unsupported (=) characters");
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Unsupported characters can be rendered if Dalamud font is switch to anything except the default game font " +
                "\nThis only fixes texts in plugin windows." +
                "\nIn the chat log they are rewritten to their closest supported form (ş becomes s)," +
                "\nunless Chat 2 is running, which can draw them as they are.");
        }
    }

    private static void DrawCustomLanguage(Configuration configuration)
    {
        if (ImGui.Checkbox(Resources.UseCustomTargetLanguage, ref configuration.UseCustomLanguage))
        {
            TranslationHandler.ClearTranslationCache();
            configuration.Save();
        }
        if (!configuration.UseCustomLanguage) return;

        using var indent = ImRaii.PushIndent(20f, scaled: false);
        ImGui.InputText("##targetLanguageInput", ref configuration.CustomTargetLanguage, 50);
        ImGui.SameLine();
        if (ImGui.Button(Resources.Apply + "###ApplyCustomLanguage"))
        {
            if (Language.TryGetLanguage(configuration.CustomTargetLanguage, out _))
            {
                Plugin.OutputChatLine("Language applied successfully.");
                TranslationHandler.ClearTranslationCache();
                configuration.Save();
            }
            else
            {
                configuration.CustomTargetLanguage = "";
                Plugin.OutputChatLine("Invalid language.");
            }
        }
        ImGui.SameLine();
        ImGuiComponents.HelpMarker(Resources.CustomTargetLanguageExplanation);

        if (ImGui.Button(Resources.SeeLanguageList))
            Dalamud.Utility.Util.OpenLink("https://github.com/d4n3436/GTranslate/blob/master/src/GTranslate/LanguageDictionary.cs#L164");
    }

    internal static void DrawTargetLanguageCombo(Configuration configuration, string id, int popupHeight)
    {
        var selected = DrawLanguageCombo(id, configuration.SelectedTargetLanguage, popupHeight);
        if (selected == null) return;
        configuration.SelectedTargetLanguage = selected;
        TranslationHandler.ClearTranslationCache();
        configuration.Save();
    }

    internal static string? DrawLanguageCombo(string id, string current, int popupHeight, bool resetUnknown = false)
    {
        var index = Array.IndexOf(SupportedLanguages, current);
        var reset = resetUnknown && index < 0;
        index = Math.Max(0, index);
        string[] names = [.. SupportedLanguages.Select(Loc.T)];
        return ImGui.Combo(id, ref index, names, popupHeight) || reset ? SupportedLanguages[index] : null;
    }
}
