using ChatTranslated.Localization;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using Dalamud.Bindings.ImGui;
using System;
using System.Numerics;

namespace ChatTranslated.Windows.ConfigTabs.TranslationEngineTabs;

public static class OpenAISettings
{
    private static string OpenAIApiKeyInput = Service.configuration.OpenAI_API_Key;

    // current Chat Completions models, most capable first; luna is the cheap high-volume tier
    // todo: remove gpt-4.1 / gpt-4o after 2027-01-14
    // nobody would use astra for translation, right? RIGHT?
    private static readonly string[] OpenAIModels =
    [
        "gpt-6.1-sol", "gpt-6.1-terra", "gpt-6-luna",
        "gpt-5.6-sol", "gpt-5.6-terra", "gpt-5.6-luna",
        "gpt-4.1", "gpt-4.1-mini", "gpt-4o", "gpt-4o-mini"
    ];

    public static void Draw(Configuration configuration)
    {
        ImGui.TextUnformatted(Resources.OpenAIAPIExplanation);
        ImGui.Spacing();

        // API Configuration
        ImGui.TextUnformatted(Resources.OpenAIAPIKey);
        ImGui.InputText("##APIKey", ref OpenAIApiKeyInput, 200);
        ImGui.SameLine();
        if (ImGui.Button(Resources.Apply + "###OpenAI_API_Key"))
        {
            configuration.OpenAI_API_Key = OpenAIApiKeyInput;
            configuration.Save();
            Plugin.OutputChatLine("OpenAI API Key saved successfully.");
        }

        ImGui.Spacing();

        // Model Selection
        ImGui.TextUnformatted("Model");
        // a model saved before the list changed stays selectable, so the combo shows what is really used
        int currentModelIndex = Array.IndexOf(OpenAIModels, configuration.OpenAI_Model);
        string[] models = currentModelIndex >= 0
            ? OpenAIModels
            : [configuration.OpenAI_Model, .. OpenAIModels];
        if (currentModelIndex < 0)
            currentModelIndex = 0;

        if (ImGui.Combo("##OpenAIModel", ref currentModelIndex, models, models.Length))
        {
            configuration.OpenAI_Model = models[currentModelIndex];
            TranslationHandler.ClearTranslationCache();
            configuration.Save();
        }

        if (OpenAITranslate.IsReasoningModel(configuration.OpenAI_Model))
        {
            ImGui.TextUnformatted("Reasoning effort");
            int effort = Array.IndexOf(OpenAITranslate.ReasoningEfforts, configuration.OpenAI_ReasoningEffort);
            if (effort < 0)
                effort = Array.IndexOf(OpenAITranslate.ReasoningEfforts, "low");

            if (ImGui.SliderInt("##OpenAIReasoningEffort", ref effort, 0, OpenAITranslate.ReasoningEfforts.Length - 1,
                    OpenAITranslate.ReasoningEfforts[effort]))
                configuration.OpenAI_ReasoningEffort = OpenAITranslate.ReasoningEfforts[effort];

            if (ImGui.IsItemDeactivatedAfterEdit())
            {
                TranslationHandler.ClearTranslationCache();
                configuration.Save();
            }
        }

        ImGui.Spacing();
        ImGui.TextColored(new Vector4(1, 0, 0, 1), Resources.APIKeyWarn);

        ImGui.Spacing();
        ImGui.Separator();

        // Advanced Settings
        CustomPromptEditor.DrawSettings(configuration);
    }
}
