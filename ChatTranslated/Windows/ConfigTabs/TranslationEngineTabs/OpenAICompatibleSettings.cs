using ChatTranslated.Localization;
using ChatTranslated.Utils;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Components;

namespace ChatTranslated.Windows.ConfigTabs.TranslationEngineTabs;

public static class OpenAICompatibleSettings
{
    private static string LLMApiEndpointInput = Service.configuration.LLM_API_endpoint;
    private static string LLMApiKeyInput = Service.configuration.LLM_API_Key;
    private static string LLMModelInput = Service.configuration.LLM_Model;

    public static void Draw(Configuration configuration)
    {
        ImGui.TextUnformatted(Resources.OpenAICompatibleExplanation);
        ImGui.Spacing();

        // API Endpoint
        ImGui.TextUnformatted(Resources.LLMApiEndpoint);
        ImGui.SameLine();
        ImGuiComponents.HelpMarker(Resources.LLMApiEndpointExample);
        if (TranslationModeTab.DrawApplyField("##APIEndpoint", ref LLMApiEndpointInput, "###LLM_API_Endpoint"))
        {
            configuration.LLM_API_endpoint = LLMApiEndpointInput;
            configuration.Save();
            Plugin.OutputChatLine($"LLM API Endpoint {LLMApiEndpointInput} saved successfully.");
        }

        ImGui.Spacing();

        // API Key
        ImGui.TextUnformatted(Resources.LLMAPIKey);
        if (TranslationModeTab.DrawApplyField("##APIKey", ref LLMApiKeyInput, "###LLM_API_Key"))
        {
            configuration.LLM_API_Key = LLMApiKeyInput;
            configuration.Save();
            Plugin.OutputChatLine("LLM API Key saved successfully.");
        }

        ImGui.Spacing();

        // Model
        ImGui.TextUnformatted(Resources.LLMModel);
        if (TranslationModeTab.DrawApplyField("##Model", ref LLMModelInput, "###LLM_Model"))
        {
            configuration.LLM_Model = LLMModelInput;
            configuration.Save();
            Plugin.OutputChatLine($"LLM Model {LLMModelInput} saved successfully.");
        }

        ImGui.Spacing();
        ImGui.TextUnformatted(Resources.OpenAICompatibleInfo);

        ImGui.Spacing();
        ImGui.Separator();

        // Advanced Settings
        CustomPromptEditor.DrawSettings(configuration);
    }
}
