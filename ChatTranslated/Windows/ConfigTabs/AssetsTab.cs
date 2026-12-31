using ChatTranslated.Localization;
using ChatTranslated.Translate;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace ChatTranslated.Windows.ConfigTabs;

internal static class AssetsTab
{
    internal static void Draw(Configuration configuration)
    {
        var standard = configuration.UseLocalAssets;

        ImGui.TextWrapped(Resources.Assets_Notice);
        ImGui.Spacing();
        if (ImGui.RadioButton(Resources.Assets_Light, !standard))
        {
            configuration.UseLocalAssets = false;
            configuration.Save();
            AssetManager.Stop();
        }
        ImGui.TextWrapped(Resources.Assets_Light_Help);
        ImGui.Spacing();
        if (ImGui.RadioButton(Resources.Assets_Standard, standard))
        {
            configuration.UseLocalAssets = true;
            configuration.Save();
            AssetManager.Start();
        }
        ImGui.TextWrapped(Resources.Assets_Standard_Help);
        if (!standard) return;

        ImGui.Separator();
        ImGui.TextWrapped(Resources.Assets_Model);
        foreach (var asset in AssetManifest.MixLid) DrawFile(asset);
        ImGui.Spacing();
        ImGui.TextWrapped(Resources.Assets_Helper);
        DrawFile(AssetManifest.DeepLx);
        ImGui.Spacing();
        using (ImRaii.Disabled(AssetManager.Busy))
            if (ImGui.Button(Resources.Assets_Redownload)) AssetManager.Redownload();
    }

    private static void DrawFile(Asset asset)
    {
        var status = asset.Exists ? Resources.Assets_Ready : AssetManager.Busy ? Resources.Assets_Downloading : Resources.Assets_Missing;
        ImGui.TextWrapped($"{asset.DisplayName} - {status}");
    }
}
