using ChatTranslated.Utils;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using System;
using System.Collections.Concurrent;
using System.Text;

namespace ChatTranslated.Chat;

// Shows translations on the original chat line. Only the drawn text changes, the game's stored chat does not.
internal static class InlineTranslation
{
    private static readonly ConcurrentDictionary<string, byte[]> Lines = [];
    private static Hook<RaptureLogModule.Delegates.FormatLogMessage>? hook;

    internal static unsafe void Enable()
    {
        try
        {
            hook ??= Service.interop.HookFromAddress<RaptureLogModule.Delegates.FormatLogMessage>(
                RaptureLogModule.Addresses.FormatLogMessage.Value, FormatLogMessage);
            hook.Enable();
            Redraw();
        }
        catch (Exception ex)
        {
            // A game patch can move the function. Translations are then printed as usual.
            Service.pluginLog.Error(ex, "Translations cannot be shown on the original message.");
        }
    }

    internal static void Disable()
    {
        hook?.Disable();
        Redraw();
    }

    internal static void Dispose()
    {
        hook?.Dispose();
        Redraw();
    }

    // Returns false if the translation has to be printed instead.
    internal static bool TryShow(Message message)
    {
        if (message.Source != MessageSource.Chat || hook is not { IsEnabled: true } || ChatTwoDetector.IsLoaded)
            return false;

        var original = message.OriginalContent.Encode();
        var translation = Encoding.UTF8.GetBytes(Plugin.ForChatLog(message.TranslatedContent!));
        // The game reads up to the zero byte.
        Lines[Key(original)] = Service.configuration.ChatIntegration_HideOriginal
            ? [.. translation, 0]
            : [.. original, .. " || "u8, .. translation, 0];
        Redraw();
        return true;
    }

    private static string Key(ReadOnlySpan<byte> message) => Encoding.UTF8.GetString(message);

    // The game formats every line of a tab again when it is marked for reload.
    private static unsafe void Redraw()
    {
        var log = RaptureLogModule.Instance();
        if (log != null) log->ChatTabIsPendingReload.Fill(true);
    }

    private static unsafe uint FormatLogMessage(RaptureLogModule* module, uint logKind, Utf8String* sender, Utf8String* message,
        int* timestamp, void* a6, Utf8String* a7, int tab)
    {
        if (!Lines.TryGetValue(Key(message->AsSpan()), out var line))
            return hook!.OriginalDisposeSafe(module, logKind, sender, message, timestamp, a6, a7, tab);

        using var translated = new Utf8String();
        translated.SetString(line);
        return hook!.OriginalDisposeSafe(module, logKind, sender, &translated, timestamp, a6, a7, tab);
    }
}
