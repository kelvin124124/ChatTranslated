using ChatTranslated.Translate;
using ChatTranslated.Utils;
using Dalamud.Game.Chat;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.UI;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ChatTranslated.Chat;

internal partial class ChatHandler
{
    public ChatHandler() => Service.chatGui.ChatMessage += OnChatMessage;

    public void Dispose() => Service.chatGui.ChatMessage -= OnChatMessage;

    private static string GetPlayerName(ReadOnlySeStringSpan sender)
    {
        foreach (var payload in sender)
            if (payload.IsMacro(MacroCode.Link)
                && payload.TryReadLink(out var kind, out _, out _, out _, out var name)
                && kind == LinkMacroPayloadType.Character
                && name.TryGetString(out var player))
                return player.ExtractText();
        return sender.ExtractText();
    }

    private async void OnChatMessage(IHandleableChatMessage message)
    {
        if (message.IsHandled) return;

        var type = message.LogKind;
        var sender = message.Sender;
        var content = message.Message;

        try
        {
            if (!Service.configuration.Enabled
                || sender.ContainsText("[CT]")
                || !Service.configuration.SelectedChatTypes.Contains(type))
                return;

            if (!Service.configuration.EnabledInDuty && Service.condition[ConditionFlag.BoundByDuty])
                return;

            var localPlayerName = Service.playerState.CharacterName.ToString();
            var playerName = type == XivChatType.TellOutgoing
                ? localPlayerName
                : GetPlayerName(sender.AsSpan());
            var isOwnMessage = !string.IsNullOrEmpty(localPlayerName) && playerName.EndsWith(localPlayerName);

            var chatMessage = new Message(playerName, MessageSource.Chat, content, type);

            if (isOwnMessage || IsFilteredMessage(playerName, chatMessage.CleanedContent))
            {
                Service.mainWindow.PrintToOutput($"{playerName}: {chatMessage.OriginalText}");
                return;
            }

            if (PhraseFilter.TryFilter(chatMessage, out var detectedIso))
                return;

            var iso = detectedIso ?? await DetectLanguageAsync(chatMessage);

            var shouldTranslate = iso != null
                && LanguageDetector.IsoToNames.Contains(iso)
                && !LanguageDetector.IsTargetIsoCode(iso)
                && (Service.configuration.SelectedLanguageSelectionMode == Configuration.LanguageSelectionMode.Inclusive
                    ? LanguageDetector.IsSourceLanguageIsoCode(iso)
                    : !LanguageDetector.IsKnownIsoCode(iso));

            if (!shouldTranslate)
            {
                Service.mainWindow.PrintToOutput($"{chatMessage.Sender}: {chatMessage.CleanedContent}");
                return;
            }

            if (chatMessage.TranslatedContent == null)
            {
                // LLM context only; chat panel must be read on the framework thread.
                if (Service.configuration.UseContext
                    && !Service.configuration.UseCustomLanguage
                    && Service.configuration.SelectedTranslationEngine == Configuration.TranslationEngine.LLM)
                    chatMessage.Context = await Service.framework.RunOnFrameworkThread(GetChatMessageContext);
                await TranslationHandler.TranslateMessage(chatMessage);
            }

            OutputMessage(chatMessage);
        }
        catch (Exception ex)
        {
            Service.pluginLog.Error(ex, "Error processing chat message.");
        }
    }

    private static async Task<string?> DetectLanguageAsync(Message message)
    {
        if (Service.configuration.SelectedDetectionSource == Configuration.DetectionSource.Online)
        {
            var iso = await OnlineLanguageDetector.DetectIsoAsync(message.CleanedContent)
                   ?? (await Task.Run(() => LanguageDetector.GetLinguaResult(message.CleanedContent))).Iso;
            LanguageDetector.UpdateChannelCache(message.Type, iso);
            return iso;
        }

        var (reliability, linguaIso) = await LanguageDetector.ComputeReliabilityAsync(
            message.CleanedContent, message.Type, PhraseFilter.HasEnToken(message.CleanedContent));
        return reliability >= 0.40 ? linguaIso : await LanguageDetector.DetectIsoAsync(message) ?? linguaIso;
    }

    [GeneratedRegex(@"^<se\.\d+>$")]
    private static partial Regex SoundMacroRegex();

    [GeneratedRegex(@"^\s*https?://\S+(\s+https?://\S+)*\s*$")]
    private static partial Regex PureLinkRegex();

    [GeneratedRegex(@"[\u3400-\u4DBF\u4E00-\u9FFF]|\p{L}{2,}")]
    private static partial Regex HasTranslatableContentRegex();

    private readonly Dictionary<string, int> lastMessageTime = [];

    private bool IsFilteredMessage(string sender, string message)
    {
        var trimmed = message.Trim();
        return trimmed.Length < 2
            || !HasTranslatableContentRegex().IsMatch(trimmed)
            || PureLinkRegex().IsMatch(trimmed)
            || SoundMacroRegex().IsMatch(trimmed)
            || IsMacroMessage(sender);
    }

    private bool IsMacroMessage(string playerName)
    {
        var now = Environment.TickCount;

        if (lastMessageTime.Count > 20)
        {
            foreach (var (sender, tick) in lastMessageTime)
            {
                if (now - tick > 3000)
                    lastMessageTime.Remove(sender);
            }
        }

        var isMacro = lastMessageTime.TryGetValue(playerName, out var lastMsgTime) && now - lastMsgTime < 650;
        lastMessageTime[playerName] = now;
        return isMacro;
    }

    internal static void OutputMessage(Message chatMessage)
    {
        if (PhraseFilter.Normalize(chatMessage.OriginalText) == PhraseFilter.Normalize(chatMessage.TranslatedContent!))
        {
            Service.pluginLog.Info("Translation is the same as original. Skipping output.");
            return;
        }

        var outputStr = Service.configuration.ChatIntegration_HideOriginal
            ? chatMessage.TranslatedContent!
            : $"{chatMessage.OriginalText} || {chatMessage.TranslatedContent}";

        Service.mainWindow.PrintToOutput($"{chatMessage.Sender}: {outputStr}");

        if (Service.configuration.ChatIntegration)
        {
            var outputType = Service.configuration.ChatIntegration_UseEchoChannel ? XivChatType.Echo : chatMessage.Type;
            Plugin.OutputChatLine(outputType, chatMessage.Sender, outputStr);
        }
    }

    private const int MaxContextLines = 10;

    public unsafe string GetChatMessageContext()
    {
        try
        {
            var chatLog = Service.gameGui.GetAddonByName<AddonChatLog>("ChatLog");
            var panel = chatLog == null
                ? null
                : Service.gameGui.GetAddonByName<AddonChatLogPanel>($"ChatLogPanel_{chatLog->TabIndex}");
            if (panel == null || panel->ChatText == null) return string.Empty;

            var payloads = panel->ChatText->GetText().AsReadOnlySeStringSpan();

            var sb = new StringBuilder();
            var afterWrap = false;
            foreach (var payload in payloads)
            {
                if (payload.IsMacro(MacroCode.NewLine))
                    afterWrap = true;
                else if (Message.LinkKind(payload) is { } type)
                    sb.Append(type switch
                    {
                        LinkMacroPayloadType.Item => "[Item] ",
                        LinkMacroPayloadType.MapPosition => "[Map] ",
                        LinkMacroPayloadType.Quest => "[Quest] ",
                        LinkMacroPayloadType.Status => "[Status] ",
                        _ => string.Empty
                    });
                else if (payload.Type == ReadOnlySePayloadType.Text)
                {
                    var text = Encoding.UTF8.GetString(payload.Body);
                    sb.Append(afterWrap ? text.TrimStart() : text);
                    afterWrap = false;
                }
            }

            var lines = PrivateUse.Strip(sb.ToString())
                .Split('\r', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var context = string.Join('\n', lines.TakeLast(MaxContextLines).Select(CollapseOwnEcho));

            if (Service.condition[ConditionFlag.BoundByDuty]) context += "\nIn instanced area: true";
            if (Service.condition[ConditionFlag.InCombat]) context += "\nIn combat: true";

            return context;
        }
        catch (Exception ex)
        {
            Service.pluginLog.Error(ex, "Failed to read chat panel.");
            return string.Empty;
        }
    }

    private static string CollapseOwnEcho(string line)
    {
        if (!line.StartsWith("[CT] ", StringComparison.Ordinal)) return line;
        var colon = line.IndexOf(':');
        var sep = line.IndexOf(" || ", StringComparison.Ordinal);
        return colon >= 0 && sep > colon ? $"{line[..colon]}: {line[(sep + 4)..]}" : line;
    }

}
