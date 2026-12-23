using ChatTranslated.Localization;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Chat;
using Dalamud.Interface.Utility.Raii;
using System.Collections.Generic;

namespace ChatTranslated.Windows.ConfigTabs;

public class ChatChannelsTab
{
    public static readonly List<XivChatType> genericChatTypes =
    [
        XivChatType.Say,
        XivChatType.Shout,
        XivChatType.TellIncoming,
        XivChatType.Party,
        XivChatType.Alliance,
        XivChatType.FreeCompany,
        XivChatType.NoviceNetwork,
        XivChatType.Yell,
        XivChatType.CrossParty,
        XivChatType.PvPTeam,
        XivChatType.CustomEmote
    ];

    public static readonly List<XivChatType> lsChatTypes =
    [
        XivChatType.Ls1, XivChatType.Ls2, XivChatType.Ls3, XivChatType.Ls4,
        XivChatType.Ls5, XivChatType.Ls6, XivChatType.Ls7, XivChatType.Ls8
    ];

    public static readonly List<XivChatType> cwlsChatTypes =
    [
        XivChatType.CrossLinkShell1, XivChatType.CrossLinkShell2, XivChatType.CrossLinkShell3, XivChatType.CrossLinkShell4,
        XivChatType.CrossLinkShell5, XivChatType.CrossLinkShell6, XivChatType.CrossLinkShell7, XivChatType.CrossLinkShell8
    ];

    public void Draw(Configuration configuration)
    {
        using var tabBar = ImRaii.TabBar("ChatChannelTabs");
        if (!tabBar) return;

        DrawTab(Resources.GenericChannels, genericChatTypes, configuration);
        DrawTab("LS", lsChatTypes, configuration);
        DrawTab("CWLS", cwlsChatTypes, configuration);
    }

    private static void DrawTab(string label, List<XivChatType> chatTypes, Configuration configuration)
    {
        using var tab = ImRaii.TabItem(label);
        if (!tab) return;

        var rows = (chatTypes.Count + 1) / 2;
        using var columns = ImRaii.Columns(2, "ChatTypeColumns", false);
        for (var i = 0; i < chatTypes.Count; i++)
        {
            if (i == rows) columns.Next();
            var type = chatTypes[i];
            if (ConfigWindow.DrawListCheckbox(Loc.T(type.ToString()), configuration.SelectedChatTypes, type))
                configuration.Save();
        }
    }
}
