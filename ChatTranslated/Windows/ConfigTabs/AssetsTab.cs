using ChatTranslated.Localization;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using Dalamud.Bindings.ImGui;
using System.Linq;

namespace ChatTranslated.Windows.ConfigTabs;

internal static class AssetsTab
{
    internal static void Draw(bool wizard = false)
    {
        var assets = Service.assets;
        if (wizard) ImGui.TextWrapped(Resources.Assets_Notice);
        ImGui.Spacing();
        ImGui.TextWrapped(Resources.Assets_Model);
        foreach (var asset in assets.Model) DrawFile(asset);
        ImGui.Spacing();
        ImGui.TextWrapped(string.Format(Resources.Assets_Helper, AssetManifest.DeepLxVersion));
        DrawFile(assets.Helper);

        if (wizard || assets.Busy) return;
        ImGui.Spacing();
        if (ImGui.Button(Resources.Assets_Check)) assets.Check();
        if (assets.Helper.NeedsRepair || assets.Model.Any(a => a.NeedsRepair))
        {
            ImGui.SameLine();
            if (ImGui.Button(Resources.Assets_Repair)) assets.Check(repair: true);
        }
        else if (LanguageDetector.Unavailable)
        {
            ImGui.TextWrapped(Resources.MixLid_Unavailable);
        }
    }

    private static void DrawFile(Asset asset)
    {
        var status = Loc.T("Assets_" + asset.Status);
        ImGui.TextWrapped($"{asset.DisplayName} - {status}");
    }
}
