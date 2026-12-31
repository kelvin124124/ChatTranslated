using ChatTranslated.Localization;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace ChatTranslated.Windows.ConfigTabs.TranslationEngineTabs;

public static class LLMSettings
{
    private static readonly (string Label, short Value)[] Providers =
    [
        ("Gemini proxy", 0),
        ("OpenAI", 1),
        ("OpenAI-compatible API", 2),
    ];

    public static void DrawContextSettings(Configuration configuration)
    {
        if (ImGui.Checkbox(Resources.UseContext, ref configuration.UseContext))
            configuration.Save();

        if (configuration.UseContext)
        {
            using (ImRaii.PushIndent(20f, scaled: false))
                ImGui.TextUnformatted(Resources.ChatContextExplanation);
        }
    }

    public static void DrawProviderSelection(Configuration configuration)
    {
        ImGui.TextUnformatted(Resources.LLMProvider + ":");
        ImGui.SameLine();
        var selectedProvider = configuration.LLM_Provider;
        var posX = ImGui.GetCursorPosX() + 20;

        foreach (var (label, value) in Providers)
        {
            ImGui.SetCursorPosX(posX);
            if (!ImGui.RadioButton(label, ref selectedProvider, value)) continue;
            configuration.LLM_Provider = value;
            configuration.Save();
        }
    }
}
