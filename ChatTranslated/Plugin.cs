using ChatTranslated.Chat;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using ChatTranslated.Windows;
using ChatTranslated.Windows.ConfigTabs;
using Dalamud.Game.Command;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.UI;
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

        var directory = pluginInterface.ConfigDirectory.FullName;
        Service.assets = new AssetManager(directory, TranslationHandler.HttpClient, NotifyDownload);
        Service.deepLx = new DeepLxClient(Service.assets.Helper);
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
        Service.contextMenu.OnMenuOpened += OnContextMenuOpened;

        Service.commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Chat Translated main window."
        });

        GeneralTab.SetLanguageCulture(configuration.SelectedPluginLanguage);
        configuration.SelectedChatTypes ??= [.. ChatChannelsTab.genericChatTypes];

        if (configuration.Version < 9 || configuration.Proxy_Url != ProxyUrl)
        {
            if (configuration.Version < 6)
                configuration.SelectedChatTypes.Add(XivChatType.CustomEmote);
            configuration.MigrateSourceLanguages();
            configuration.Version = Math.Max(configuration.Version, 9);
            configuration.Proxy_Url = ProxyUrl;
            configuration.Save();
        }

        Service.assets.Check();
        TranslationHandler.LoadCache();

        if (!configuration.ShowedWizard || !configuration.AcceptedAssetNotice)
            setupWizard.IsOpen = true;
    }

    private static void NotifyDownload(string title, string text)
    {
        _ = Service.framework.RunOnFrameworkThread(() => Service.notificationManager.AddNotification(new Notification
        {
            Title = title,
            Content = text,
            Type = NotificationType.Info
        }));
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
        ChatTwoDetector.HasGlyphCoverage ? message : GlyphFolder.Fold(message);

    public static void OutputChatLine(XivChatType type, string sender, string message)
    {
        var sb = new SeStringBuilder();
        if (!Service.configuration.ChatIntegration_ShowColoredText)
            sb.AddUiForegroundOff();
        sb.Append(ForChatLog(message));

        Service.chatGui.Print(new XivChatEntry
        {
            Type = type,
            Name = new SeString(new PlayerPayload("[CT] " + sender, 0)),
            Message = sb.Build()
        });
    }

    public static void OutputChatLine(string message)
    {
        var sb = new SeStringBuilder()
            .AddUiForeground("[CT] ", 58)
            .Append(ForChatLog(message));

        Service.chatGui.Print(new XivChatEntry { Message = sb.Build() });
    }

    public void Dispose()
    {
        ChatTwoDetector.Unregister();
        chatHandler.Dispose();
        Service.assets.Dispose();
        Service.deepLx.Dispose();
        LanguageDetector.Dispose();
        TranslationHandler.SaveCache();
        MachineTranslate.Dispose();
        TranslationHandler.HttpClient.Dispose();

        WindowSystem.RemoveAllWindows();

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
