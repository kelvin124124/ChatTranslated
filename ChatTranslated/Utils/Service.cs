using ChatTranslated.Translate;
using ChatTranslated.Windows;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace ChatTranslated.Utils;

internal class Service
{
    internal static Configuration configuration { get; set; } = null!;
    internal static MainWindow mainWindow { get; set; } = null!;
    internal static AssetManager assets { get; set; } = null!;
    internal static DeepLxClient deepLx { get; set; } = null!;

    [PluginService] public static IDalamudPluginInterface pluginInterface { get; set; } = null!;
    [PluginService] public static INotificationManager notificationManager { get; private set; } = null!;
    [PluginService] public static IChatGui chatGui { get; private set; } = null!;
    [PluginService] public static IDataManager dataManager { get; private set; } = null!;
    [PluginService] public static IGameGui gameGui { get; private set; } = null!;
    [PluginService] public static IContextMenu contextMenu { get; private set; } = null!;
    [PluginService] public static ICondition condition { get; private set; } = null!;
    [PluginService] public static IPlayerState playerState { get; private set; } = null!;
    [PluginService] public static IPluginLog pluginLog { get; private set; } = null!;
    [PluginService] public static ICommandManager commandManager { get; set; } = null!;
    [PluginService] public static IFramework framework { get; private set; } = null!;
}
