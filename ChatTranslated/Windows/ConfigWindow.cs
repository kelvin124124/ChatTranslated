using ChatTranslated.Localization;
using ChatTranslated.Utils;
using ChatTranslated.Windows.ConfigTabs;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using System.Collections.Generic;
using System.Numerics;

namespace ChatTranslated.Windows;

public class ConfigWindow : Window
{
    private static short CurrentTab;

    private readonly GeneralTab generalTab = new();
    private readonly LanguagesTab languagesTab = new();
    private readonly ChatChannelsTab chatChannelsTab = new();
    private readonly TranslationModeTab translationModeTab = new();

    public ConfigWindow() : base("ChatTranslated config window", ImGuiWindowFlags.AlwaysAutoResize) =>
        Size = new Vector2(700, 340);

    internal static bool DrawListCheckbox<T>(string label, List<T> selection, T value) where T : notnull
    {
        var selected = selection.Contains(value);
        if (!ImGui.Checkbox(label, ref selected)) return false;
        if (selected) selection.Add(value);
        else selection.RemoveAll(item => value.Equals(item));
        return true;
    }

    public override void Draw()
    {
        var configuration = Service.configuration;
        string[] tabs = [Resources.General, Resources.Languages, Resources.ChatChannels, Resources.Translation_Mode];

        using var columns = ImRaii.Columns(2, "ConfigColumns", false);
        columns.SetWidth(0, 200);

        using (ImRaii.Child("TabsBox", new Vector2(190, 300), true))
        {
            for (short i = 0; i < tabs.Length; i++)
            {
                if (ImGui.Selectable(tabs[i], CurrentTab == i))
                    CurrentTab = i;
            }
        }

        columns.Next();

        using (ImRaii.Child("ConfigBox", new Vector2(0, 300), true))
        {
            switch (CurrentTab)
            {
                case 0: generalTab.Draw(configuration); break;
                case 1: languagesTab.Draw(configuration); break;
                case 2: chatChannelsTab.Draw(configuration); break;
                case 3: translationModeTab.Draw(configuration); break;
            }
        }
    }
}
