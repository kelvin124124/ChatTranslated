using ChatTranslated.Localization;
using ChatTranslated.Translate;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using System.Linq;

namespace ChatTranslated.Windows.ConfigTabs;

internal static class AssetsTab
{
    // Lines text up with the radio button labels.
    private static float Indent => ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X;

    internal static void Draw(Configuration configuration)
    {
        var standard = configuration.UseLocalAssets;
        if (DrawModes(ref standard, showStatus: standard)) SetMode(configuration, standard);
        if (!standard) return;

        ImGui.Spacing();
        using (ImRaii.PushIndent(Indent, scaled: false))
        using (ImRaii.Disabled(AssetManager.Busy))
            if (ImGui.Button(Resources.Assets_Redownload)) AssetManager.Redownload();
    }

    internal static bool DrawModes(ref bool standard, bool showStatus)
    {
        var clicked = false;
        if (ImGui.RadioButton(Resources.Assets_Light, !standard))
        {
            standard = false;
            clicked = true;
        }
        using (ImRaii.PushIndent(Indent, scaled: false))
            ImGui.TextWrapped(Resources.Assets_Light_Help);

        ImGuiHelpers.ScaledDummy(8);
        if (ImGui.RadioButton(Resources.Assets_Standard, standard))
        {
            standard = true;
            clicked = true;
        }
        using (ImRaii.PushIndent(Indent, scaled: false))
        {
            ImGui.TextWrapped(Resources.Assets_Standard_Help);
            using (ImRaii.PushColor(ImGuiCol.Text, ImGuiColors.DalamudRed))
                ImGui.TextWrapped(Resources.Assets_Standard_Download);
            DrawComponent(Resources.Assets_Model, showStatus, AssetManifest.MixLid);
            DrawComponent(Resources.Assets_Helper, showStatus, AssetManifest.DeepLx);
            ImGui.TextWrapped(Resources.Assets_Usage);
        }
        return clicked;
    }

    internal static void SetMode(Configuration configuration, bool standard)
    {
        configuration.UseLocalAssets = standard;
        configuration.Save();
        if (standard) AssetManager.Start();
        else AssetManager.Stop();
    }

    private static void DrawComponent(string description, bool showStatus, params Asset[] files)
    {
        ImGui.Bullet();
        ImGui.SameLine();
        ImGui.TextUnformatted(description);
        if (!showStatus) return;

        var (color, status) = files.All(file => file.Exists) ? (ImGuiColors.HealerGreen, Resources.Assets_Ready)
            : AssetManager.Busy ? (ImGuiColors.DalamudYellow, Resources.Assets_Downloading)
            : (ImGuiColors.DalamudRed, Resources.Assets_Missing);
        ImGui.SameLine();
        ImGui.TextColored(color, $"({status})");
    }
}
