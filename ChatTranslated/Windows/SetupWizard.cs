using ChatTranslated.Localization;
using ChatTranslated.Utils;
using ChatTranslated.Windows.ConfigTabs;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using System.Numerics;

namespace ChatTranslated.Windows;

public class SetupWizard : Window
{
    private const int TotalSteps = 6;

    private int step;
    private bool showSkipConfirm;
    private bool standard;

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
        // Preselect standard mode on the first run. Nothing downloads until the user leaves the mode step.
        standard = !Service.configuration.ShowedWizard || Service.configuration.UseLocalAssets;

        // Without source languages, chat is never translated. Tick the common ones now in case the user skips.
        if (!Service.configuration.ShowedWizard && Service.configuration.SelectedSourceLanguages.Count == 0)
        {
            Service.configuration.SelectedSourceLanguages = ["English", "Japanese", "German", "French",
                "Chinese (Simplified)", "Chinese (Traditional)", "Korean", "Spanish"];
            Service.configuration.Save();
        }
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
                case 1: DrawWelcome(); break;
                case 2: DrawMode(); break;
                case 3: DrawTargetLanguage(configuration); break;
                case 4: LanguagesTab.DrawSourceLanguages(configuration, true); break;
                case 5: DrawEngine(configuration); break;
                case 6: DrawFinish(); break;
            }
        }

        ImGui.Separator();
        DrawFooter(configuration);
    }

    private static void DrawWelcome()
    {
        ImGui.TextWrapped(Resources.Wizard_Welcome_Header);
        ImGui.Spacing();
        ImGui.TextWrapped(Resources.Wizard_Welcome_Body);
    }

    private void DrawMode()
    {
        ImGui.TextWrapped(Resources.Assets_Notice);
        ImGuiHelpers.ScaledDummy(8);
        AssetsTab.DrawModes(ref standard, showStatus: false);
    }

    private static void DrawTargetLanguage(Configuration configuration)
    {
        ImGui.TextUnformatted(Resources.Wizard_TargetLanguage_Header);
        ImGui.Spacing();
        ImGui.TextWrapped(Resources.Wizard_TargetLanguage_Body);
        ImGui.Spacing();

        ImGui.SetNextItemWidth(280);
        LanguagesTab.DrawTargetLanguageCombo(configuration, "##wizardTargetLang", LanguagesTab.SupportedLanguages.Length);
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

    private static void DrawFinish()
    {
        ImGui.TextUnformatted(Resources.Wizard_Finish_Header);
        ImGui.Spacing();
        ImGui.TextWrapped(Resources.Wizard_Finish_Body);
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
            if (ImGui.Button(Resources.Wizard_Skip + "##wizardSkip"))
            {
                showSkipConfirm = true;
                ImGui.OpenPopup("##wizardSkipConfirm");
            }
            ImGui.SameLine();
        }

        using (var popup = ImRaii.PopupModal("##wizardSkipConfirm", ref showSkipConfirm,
                   ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove))
        {
            if (popup)
            {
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
        }

        string rightLabel = step < TotalSteps ? Resources.Wizard_Next : Resources.Wizard_Finish;
        float rightButtonWidth = 80;
        ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - rightButtonWidth);
        if (ImGui.Button(rightLabel + "##wizardAdvance", new Vector2(rightButtonWidth, 0)))
        {
            if (step == 2) AssetsTab.SetMode(configuration, standard);
            if (step == TotalSteps) Complete(configuration);
            else step++;
        }
    }

    private void Complete(Configuration configuration)
    {
        configuration.ShowedWizard = true;
        configuration.Save();

        IsOpen = false;
    }
}
