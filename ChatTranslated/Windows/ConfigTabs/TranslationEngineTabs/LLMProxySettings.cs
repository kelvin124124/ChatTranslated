using ChatTranslated.Localization;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using Dalamud.Bindings.ImGui;

namespace ChatTranslated.Windows.ConfigTabs.TranslationEngineTabs;

public static class LLMProxySettings
{
#if DEBUG
    private static string ProxyApiKeyInput = Service.configuration.Proxy_API_Key;
#endif

    public static void Draw(Configuration configuration)
    {
        ImGui.TextWrapped(Resources.LLM_Proxy_Explanation);

#if DEBUG
        ImGui.Spacing();
        if (ImGui.CollapsingHeader("Debug Settings"))
        {
            DrawDebugSettings(configuration);
        }
#endif
    }

#if DEBUG
    private static void DrawDebugSettings(Configuration configuration)
    {
        ImGui.TextUnformatted("Proxy Url");
        ImGui.InputText("##APIBaseUrl", ref LLMProxyTranslate.Url, 100);

        ImGui.TextUnformatted("Proxy API Key");
        if (TranslationModeTab.DrawApplyField("##APIKey", ref ProxyApiKeyInput, "###Proxy_API_Key", 100))
        {
            configuration.Proxy_API_Key = ProxyApiKeyInput;
            configuration.Save();
            Plugin.OutputChatLine("Proxy API Key saved successfully.");
        }
    }
#endif
}
