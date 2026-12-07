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
        DrawApplyField("##APIEndpoint", ref LLMApiEndpointInput, "###LLM_API_Endpoint", value =>
        {
            configuration.LLM_API_endpoint = value;
            Plugin.OutputChatLine($"LLM API Endpoint {value} saved successfully.");
        }, configuration);

        ImGui.Spacing();

        // API Key
        ImGui.TextUnformatted(Resources.LLMAPIKey);
        DrawApplyField("##APIKey", ref LLMApiKeyInput, "###LLM_API_Key", value =>
        {
            configuration.LLM_API_Key = value;
            Plugin.OutputChatLine("LLM API Key saved successfully.");
        }, configuration);

        ImGui.Spacing();

        // Model
        ImGui.TextUnformatted(Resources.LLMModel);
        DrawApplyField("##Model", ref LLMModelInput, "###LLM_Model", value =>
        {
            configuration.LLM_Model = value;
            Plugin.OutputChatLine($"LLM Model {value} saved successfully.");
        }, configuration);

        ImGui.Spacing();
        ImGui.TextUnformatted(Resources.OpenAICompatibleInfo);

        ImGui.Spacing();
        ImGui.Separator();

        // Advanced Settings
        CustomPromptEditor.DrawSettings(configuration);
    }

    private static void DrawApplyField(
        string inputId, ref string input, string buttonId, System.Action<string> apply, Configuration configuration)
    {
        ImGui.InputText(inputId, ref input, 200);
        ImGui.SameLine();
        if (!ImGui.Button(Resources.Apply + buttonId)) return;
        apply(input);
        configuration.Save();
    }
}
