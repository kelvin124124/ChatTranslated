using ChatTranslated.Localization;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using ChatTranslated.Windows.ConfigTabs;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using System.Numerics;

namespace ChatTranslated.Windows;

public class SetupWizard : Window
{
    private const int TotalSteps = 6;

    private int step;
    private bool showSkipConfirm;

    public SetupWizard() : base(
        Resources.Wizard_Title + "##ChatTranslatedSetupWizard",
        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking)
    {
        Size = new Vector2(560, 460);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void OnOpen()
    {
        step = 1;
        showSkipConfirm = false;
    }

    public override void Draw()
    {
        var configuration = Service.configuration;

        ImGui.TextDisabled(string.Format(Resources.Wizard_Step_Format, step, TotalSteps));
        ImGui.Separator();

        using (ImRaii.Child("WizardBody", new Vector2(-1, -36), true))
        {
            switch (step)
            {
                case 1: DrawIntro(Resources.Wizard_Welcome_Header, Resources.Wizard_Welcome_Body); break;
                case 2: DrawTargetLanguage(configuration); break;
                case 3: DrawDetectionConfig(configuration); break;
                case 4: DrawLanguagesList(configuration); break;
                case 5: DrawEngine(configuration); break;
                case 6: DrawIntro(Resources.Wizard_Finish_Header, Resources.Wizard_Finish_Body); break;
            }
        }

        ImGui.Separator();
        DrawFooter(configuration);
    }

    private static void DrawIntro(string header, string body)
    {
        ImGui.TextUnformatted(header);
        ImGui.Spacing();
        ImGui.TextWrapped(body);
    }

    private static void DrawTargetLanguage(Configuration configuration)
    {
        DrawIntro(Resources.Wizard_TargetLanguage_Header, Resources.Wizard_TargetLanguage_Body);
        ImGui.Spacing();
        ImGui.SetNextItemWidth(280);
        LanguagesTab.DrawTargetLanguageCombo(configuration, "##wizardTargetLang", LanguagesTab.SupportedLanguages.Length);
    }

    private static void DrawDetectionConfig(Configuration configuration)
    {
        DrawIntro(Resources.Wizard_Behavior_Header, Resources.Wizard_Behavior_Body);
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        LanguagesTab.DrawDetectionSettings(configuration, wizard: true);
    }

    private static void DrawLanguagesList(Configuration configuration)
    {
        var inclusive = configuration.IsInclusive;
        DrawIntro(inclusive ? Resources.Wizard_Languages_Inclusive_Header : Resources.Wizard_Languages_Exclusive_Header,
            inclusive ? Resources.Wizard_Languages_Inclusive_Body : Resources.Wizard_Languages_Exclusive_Body);
        ImGui.Spacing();

        var idSuffix = inclusive ? "##wizardSrcLang" : "##wizardKnownLang";
        using (ImRaii.Child("WizardLanguageList", new Vector2(-1, 0), true))
        {
            using var columns = ImRaii.Columns(2, "WizardLangCols", false);
            foreach (var language in LanguagesTab.SupportedLanguages)
            {
                var label = Loc.T(language);
                if (ConfigWindow.DrawListCheckbox(label + idSuffix + language, configuration.ActiveLanguages, language))
                    configuration.Save();
                columns.Next();
            }
        }
    }

    private static void DrawEngine(Configuration configuration)
    {
        ImGui.TextUnformatted(Resources.Wizard_Engine_Header);

        TranslationModeTab.DrawEngineSelection(configuration);

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        TranslationModeTab.DrawEngineSettings(configuration);
    }

    private void DrawFooter(Configuration configuration)
    {
        if (step > 1)
        {
            if (ImGui.Button(Resources.Wizard_Back + "##wizardBack", new Vector2(80, 0)))
                step--;
            ImGui.SameLine();
        }

        if (step < TotalSteps)
        {
            if (ImGui.Button(Resources.Wizard_Skip + "##wizardSkip", new Vector2(80, 0)))
            {
                showSkipConfirm = true;
                ImGui.OpenPopup("##wizardSkipConfirm");
            }
            ImGui.SameLine();
        }

        DrawSkipConfirmation(configuration);

        string rightLabel = step < TotalSteps ? Resources.Wizard_Next : Resources.Wizard_Finish;
        float rightButtonWidth = 80;
        ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - rightButtonWidth);
        if (ImGui.Button(rightLabel + "##wizardAdvance", new Vector2(rightButtonWidth, 0)))
        {
            if (step < TotalSteps) step++;
            else Complete(configuration);
        }
    }

    private void DrawSkipConfirmation(Configuration configuration)
    {
        using var popup = ImRaii.PopupModal("##wizardSkipConfirm", ref showSkipConfirm,
            ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove);
        if (!popup) return;

        ImGui.TextUnformatted(Resources.Wizard_Skip_Confirm);
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        if (ImGui.Button(Resources.Wizard_Back + "##confirmBack", new Vector2(120, 0)))
            ImGui.CloseCurrentPopup();
        ImGui.SameLine();
        if (ImGui.Button("OK##confirmOk", new Vector2(120, 0)))
        {
            ImGui.CloseCurrentPopup();
            Complete(configuration);
        }
    }

    private void Complete(Configuration configuration)
    {
        configuration.ShowedWizard = true;
        configuration.Save();

        _ = LanguageDetector.RebuildDetectorAsync();

        IsOpen = false;
    }
}
