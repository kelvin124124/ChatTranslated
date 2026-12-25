using ChatTranslated.Localization;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Components;
using System.Numerics;

namespace ChatTranslated.Windows.ConfigTabs.TranslationEngineTabs;

public static class CustomPromptEditor
{
    private static string CustomPromptInput = GetCustomPromptInput();

    public static void DrawSettings(Configuration configuration)
    {
        if (ImGui.Checkbox(Resources.UseCustomPrompt + "##UseCustomPromptCheckbox", ref configuration.UseCustomPrompt))
            configuration.Save();

        if (configuration.UseCustomPrompt)
            DrawEditor(configuration);
    }

    private static void DrawEditor(Configuration configuration)
    {
        ImGui.TextUnformatted(Resources.CustomSystemPrompt);
        ImGui.SameLine();
        ImGuiComponents.HelpMarker(Resources.CustomPromptTooltip);

        ImGui.InputTextMultiline("##CustomPrompt", ref CustomPromptInput, 10000, new Vector2(-1, 200));

        if (ImGui.Button("Apply##CustomPromptApply"))
            SavePrompt(configuration, CustomPromptInput, "Custom prompt saved successfully.");

        ImGui.SameLine();
        if (ImGui.Button("Reset to Default##CustomPromptReset"))
        {
            CustomPromptInput = OpenAITranslate.DefaultPrompt;
            SavePrompt(configuration, CustomPromptInput, "Prompt reset to default.");
        }
    }

    private static void SavePrompt(Configuration configuration, string prompt, string confirmation)
    {
        configuration.LLM_CustomPrompt = prompt;
        configuration.Save();
        TranslationHandler.ClearTranslationCache();
        Plugin.OutputChatLine(confirmation);
    }

    private static string GetCustomPromptInput() =>
        string.IsNullOrWhiteSpace(Service.configuration.LLM_CustomPrompt)
            ? OpenAITranslate.DefaultPrompt
            : Service.configuration.LLM_CustomPrompt;
}
