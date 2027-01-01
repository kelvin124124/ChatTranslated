using ChatTranslated.Localization;
using ChatTranslated.Translate;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility.Raii;
using GTranslate;
using System;
using System.Linq;
using System.Numerics;

namespace ChatTranslated.Windows.ConfigTabs;

public static class LanguagesTab
{
    internal static readonly string[] SupportedLanguages = [.. LanguageDetector.NameToIsoCode.Keys];
    private static readonly IGrouping<string, string>[] Sources =
        [.. SupportedLanguages.GroupBy(name => LanguageDetector.NameToIsoCode[name])];

    public static void Draw(Configuration configuration)
    {
        DrawSourceLanguages(configuration, false);
        ImGui.Separator();
        DrawTargetLangSelection(configuration);
    }

    internal static void DrawSourceLanguages(Configuration configuration, bool wizard)
    {
        ImGui.TextUnformatted(Resources.SourceLanguages_Header);
        ImGui.TextWrapped(LanguageDetector.Unavailable ? Resources.MixLid_Unavailable : Resources.MixLid_Help);
        var selected = configuration.SelectedSourceLanguages;
        if (ImGui.Button(Resources.Sources_All + "##allSources"))
        {
            selected.Clear();
            selected.AddRange(SupportedLanguages);
            configuration.Save();
        }
        ImGui.SameLine();
        if (ImGui.Button(Resources.Sources_None + "##noSources"))
        {
            selected.Clear();
            configuration.Save();
        }

        var height = wizard ? 0 : 8 * ImGui.GetFrameHeightWithSpacing();
        using var child = ImRaii.Child("SourceLanguages", new Vector2(-1, height), true);
        if (!child) return;

        var target = Sources.FirstOrDefault(group => LanguageDetector.IsTarget(configuration, group.Key));
        if (target != null)
        {
            var off = false;
            using (ImRaii.Disabled())
                ImGui.Checkbox($"{SourceLabel(target)} ({Resources.Source_Target})", ref off);
        }

        using var columns = ImRaii.Columns(2, "SourceColumns", false);
        foreach (var group in Sources)
        {
            if (group == target) continue;
            var enabled = group.Any(selected.Contains);
            if (ImGui.Checkbox(SourceLabel(group) + "##source" + group.Key, ref enabled))
            {
                if (enabled) selected.AddRange(group);
                else selected.RemoveAll(group.Contains);
                configuration.Save();
            }
            columns.Next();
        }
    }

    private static string SourceLabel(IGrouping<string, string> group) =>
        group.Key == "zh" ? Resources.Source_Chinese : Loc.T(group.First());

    private static void DrawTargetLangSelection(Configuration configuration)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(Resources.TargetLang);
        ImGui.SameLine();

        using (ImRaii.Disabled(configuration.UseCustomLanguage))
            DrawTargetLanguageCombo(configuration, "##targetLanguage", 7);

        if (ImGui.CollapsingHeader(Resources.CustomTargetLanguageHeader, ImGuiTreeNodeFlags.None))
        {
            if (ImGui.Checkbox(Resources.UseCustomTargetLanguage, ref configuration.UseCustomLanguage))
            {
                TranslationHandler.ClearTranslationCache();
                configuration.Save();
            }

            if (configuration.UseCustomLanguage)
            {
                using (ImRaii.PushIndent(20f, scaled: false))
                {
                    if (TranslationModeTab.DrawApplyField("##targetLanguageInput", ref configuration.CustomTargetLanguage,
                            "###ApplyCustomLanguage", 50))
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
            }
        }

        ImGui.TextDisabled("Regarding unsupported (=) characters");
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Unsupported characters can be rendered if Dalamud font is switch to anything except the default game font " +
                "\nThis only fixes texts in plugin windows." +
                "\nIn the chat log they are rewritten to their closest supported form (ş becomes s)," +
                "\nunless Chat 2 is running, which can draw them as they are.");
        }
    }

    internal static void DrawTargetLanguageCombo(Configuration configuration, string id, int popupHeight)
    {
        if (DrawLanguageCombo(id, configuration.SelectedTargetLanguage, popupHeight) is { } language)
        {
            configuration.SelectedTargetLanguage = language;
            TranslationHandler.ClearTranslationCache();
            configuration.Save();
        }
    }

    // Returns the language the user just picked, otherwise null.
    internal static string? DrawLanguageCombo(string id, string selected, int popupHeight)
    {
        var index = Array.IndexOf(SupportedLanguages, selected);
        string[] localizedNames = [.. SupportedLanguages.Select(Loc.T)];
        return ImGui.Combo(id, ref index, localizedNames, popupHeight) ? SupportedLanguages[index] : null;
    }
}
