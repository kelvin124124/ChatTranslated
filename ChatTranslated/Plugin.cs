using ChatTranslated.Chat;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using ChatTranslated.Windows;
using ChatTranslated.Windows.ConfigTabs;
using Dalamud.Game.Chat;
using Dalamud.Game.Command;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.UI;
using Lumina.Text.ReadOnly;
using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ChatTranslated;

public sealed partial class Plugin : IDalamudPlugin
{
    private const string CommandName = "/pchat";
    private const string ProxyUrl = "https://cfv5.kelpcc.com";

    private readonly MenuItem contextMenuItem;
    private readonly ConfigWindow configWindow;
    private readonly SetupWizard setupWizard;
    private readonly ChatHandler chatHandler;

    public WindowSystem WindowSystem { get; } = new("ChatTranslated");

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Service>();

        var configuration = Service.configuration =
            pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        IpcManager.Register(pluginInterface);
        ChatTwoDetector.Register();

        configWindow = new ConfigWindow();
        Service.mainWindow = new MainWindow();
        setupWizard = new SetupWizard();
        chatHandler = new ChatHandler();

        WindowSystem.AddWindow(configWindow);
        WindowSystem.AddWindow(Service.mainWindow);
        WindowSystem.AddWindow(setupWizard);

        pluginInterface.UiBuilder.Draw += WindowSystem.Draw;
        pluginInterface.UiBuilder.OpenConfigUi += () => configWindow.IsOpen = true;
        pluginInterface.UiBuilder.OpenMainUi += () => Service.mainWindow.IsOpen = true;

        contextMenuItem = new MenuItem
        {
            UseDefaultPrefix = true,
            Name = "Translate",
            OnClicked = TranslatePF
        };
        Service.contextMenu.MenuOpened += OnContextMenuOpened;

        Service.commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Chat Translated main window."
        });

        GeneralTab.SetLanguageCulture(configuration.SelectedPluginLanguage);
        configuration.SelectedChatTypes ??= [.. ChatChannelsTab.genericChatTypes];

        if (configuration.Version < 8 || configuration.Proxy_Url != ProxyUrl)
        {
            if (configuration.Version < 6)
                configuration.SelectedChatTypes.Add(XivChatType.CustomEmote);
            if (configuration.Version < 7)
                configuration.KnownLanguages = [configuration.SelectedTargetLanguage];
            configuration.Version = Math.Max(configuration.Version, 8);
            configuration.Proxy_Url = ProxyUrl;
            configuration.Save();
        }

        _ = LanguageDetector.RebuildDetectorAsync();
        TranslationHandler.LoadCache();

        if (!configuration.ShowedWizard)
            setupWizard.IsOpen = true;
    }

    private void OnContextMenuOpened(IMenuOpenedArgs args)
    {
        if (args.AddonName == "LookingForGroupDetail")
            args.AddMenuItem(contextMenuItem);
    }

    private unsafe void TranslatePF(IMenuItemClickedArgs args)
    {
        var addon = (AddonLookingForGroupDetail*)args.AddonPtr;

        var description = addon->DescriptionString.ToString()
            .Replace("\u0002\u0012\u0002\u0037\u0003", " \uE040 ")
            .Replace("\u0002\u0012\u0002\u0038\u0003", " \uE041 ");

        var recruiterName = addon->PartyLeaderTextNode->GetText().ExtractText();
        var category = string.Join(" ", CategoryTagRegex().Matches(addon->CategoriesString.ToString()).Select(m => m.Value));
        var duty = addon->DutyNameTextNode->GetText().ExtractText();

        var message = new Message(
            string.IsNullOrWhiteSpace(recruiterName) ? "PF" : recruiterName,
            MessageSource.PartyFinder,
            description)
        {
            Context = $"Tags: {(string.IsNullOrWhiteSpace(category) ? "null" : category)}, Duty: {(string.IsNullOrWhiteSpace(duty) ? "null" : duty)}"
        };

        _ = Task.Run(() => TranslatePFAsync(message));
    }

    private static async Task TranslatePFAsync(Message message)
    {
        await TranslationHandler.TranslateMessage(message);
        ChatHandler.OutputMessage(message);
    }

    private static string ForChatLog(string message) =>
        Message.ForSeString(ChatTwoDetector.HasGlyphCoverage ? message : GlyphFolder.Fold(message));

    public static void OutputChatLine(XivChatType type, string sender, string message)
    {
        using var builder = new RentedSeStringBuilder();
        var name = "[CT] " + Message.ForSeString(sender);
        var linkedSender = builder.PushLinkCharacter(name).Append(name).PopLink().ToReadOnlySeString();
        builder.Clear();
        if (!Service.configuration.ChatIntegration_ShowColoredText)
            builder.PopColorType();

        Service.chatGui.Print(new PrintableChatMessage
        {
            LogKind = type,
            Sender = linkedSender,
            Message = builder.Append(ForChatLog(message)).ToReadOnlySeString()
        });
    }

    public static void OutputChatLine(string message) =>
        Service.chatGui.Print((ReadOnlySeString)ForChatLog(message), "CT", 58);

    public void Dispose()
    {
        Service.contextMenu.MenuOpened -= OnContextMenuOpened;
        IpcManager.Unregister();
        ChatTwoDetector.Unregister();
        LanguageDetector.Dispose();
        TranslationHandler.SaveCache();
        TranslationHandler.HttpClient.Dispose();

        WindowSystem.RemoveAllWindows();

        chatHandler.Dispose();
        Service.commandManager.RemoveHandler(CommandName);
    }

    [GeneratedRegex(@"\[[^\]]+\]")]
    private static partial Regex CategoryTagRegex();

    private void OnCommand(string command, string args)
    {
        switch (args)
        {
            case "config":
                configWindow.IsOpen = true;
                return;
            case "on" or "off":
                Service.configuration.Enabled = args == "on";
                Service.configuration.Save();
                OutputChatLine(Service.configuration.Enabled ? "Plugin enabled." : "Plugin disabled.");
                return;
            case "integration":
                Service.configuration.ChatIntegration = !Service.configuration.ChatIntegration;
                Service.configuration.Save();
                OutputChatLine($"Chat integration {(Service.configuration.ChatIntegration ? "enabled" : "disabled")}.");
                return;
            case "wizard":
                setupWizard.IsOpen = true;
                return;
            default:
                Service.mainWindow.IsOpen = true;
                return;
        }
    }
}
