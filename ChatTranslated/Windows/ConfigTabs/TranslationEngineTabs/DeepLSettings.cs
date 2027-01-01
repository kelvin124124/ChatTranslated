using ChatTranslated.Localization;
using ChatTranslated.Utils;
using Dalamud.Bindings.ImGui;

namespace ChatTranslated.Windows.ConfigTabs.TranslationEngineTabs;

public static class DeepLSettings
{
    private static string DeepLApiKeyInput = Service.configuration.DeepL_API_Key;

    public static void Draw(Configuration configuration)
    {
        LLMSettings.DrawContextSettings(configuration, Resources.DeepLContextExplanation);

        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextUnformatted(Resources.DeepLAPIKey);
        if (TranslationModeTab.DrawApplyField("##APIKey", ref DeepLApiKeyInput, "###DeepL_API_Key", 100))
        {
            configuration.DeepL_API_Key = DeepLApiKeyInput;
            configuration.Save();

            Plugin.OutputChatLine("DeepL API Key saved successfully.");
        }
    }
}
