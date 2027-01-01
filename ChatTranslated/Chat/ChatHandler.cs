using ChatTranslated.Translate;
using ChatTranslated.Utils;
using Dalamud.Game.Chat;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using FFXIVClientStructs.FFXIV.Client.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ChatTranslated.Chat;

internal partial class ChatHandler
{
    private volatile bool disposed;
    private readonly Dictionary<(XivChatType, string), Queue<string>> recentLines = [];

    public ChatHandler() => Service.chatGui.ChatMessage += OnChatMessage;

    public void Dispose()
    {
        disposed = true;
        Service.chatGui.ChatMessage -= OnChatMessage;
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
                || sender.TextValue.Contains("[CT]")
                || !Service.configuration.SelectedChatTypes.Contains(type))
                return;

            var localPlayerName = Service.playerState.CharacterName.ToString();
            var playerName = type == XivChatType.TellOutgoing
                ? localPlayerName
                : sender.Payloads.OfType<PlayerPayload>().FirstOrDefault()?.PlayerName ?? sender.ToString();
            var isOwnMessage = !string.IsNullOrEmpty(localPlayerName) && playerName.EndsWith(localPlayerName);

            var chatMessage = new Message(playerName, MessageSource.Chat, content, type);

            if (isOwnMessage || IsFilteredMessage(playerName, chatMessage.CleanedContent))
            {
                Service.mainWindow.PrintToOutput($"{playerName}: {content.TextValue}");
                return;
            }

            if (PhraseFilter.TryFilter(chatMessage, out var detectedIso))
                return;

            string[] candidates = detectedIso switch
            {
                not null => [detectedIso],
                _ when Service.configuration.SelectedSourceLanguages.Count == 0 => [],
                _ => await LanguageDetector.DetectAsync(chatMessage.CleanedContent)
            };

            if (disposed || !Service.configuration.Enabled) return;
            if (!candidates.Any(iso => LanguageDetector.ShouldTranslate(Service.configuration, iso)))
            {
                Service.mainWindow.PrintToOutput($"{chatMessage.Sender}: {chatMessage.CleanedContent}");
                return;
            }

            var earlierLines = RememberLine(chatMessage, candidates[0]);
            if (chatMessage.TranslatedContent == null)
            {
                // The LLM reads the chat panel, which needs the framework thread. DeepL gets the channel's earlier lines.
                if (Service.configuration.UseContext && !Service.configuration.UseCustomLanguage)
                    chatMessage.Context = Service.configuration.SelectedTranslationEngine == Configuration.TranslationEngine.LLM
                        ? await Service.framework.RunOnFrameworkThread(GetChatMessageContext)
                        : earlierLines;
                if (disposed) return;
                await TranslationHandler.TranslateMessage(chatMessage);
            }

            if (!disposed) OutputMessage(chatMessage);
        }
        catch (Exception ex)
        {
            Service.pluginLog.Error(ex, "Error processing chat message.");
        }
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

        if (Service.configuration.ChatIntegration && !InlineTranslation.TryShow(chatMessage))
        {
            var outputType = Service.configuration.ChatIntegration_UseEchoChannel ? XivChatType.Echo : chatMessage.Type;
            Plugin.OutputChatLine(outputType, chatMessage.Sender, outputStr);
        }
    }

    private const int MaxContextLines = 10;

    // Returns the channel's earlier lines in the same language, then adds this one.
    // DeepL leaves the message untranslated if the other lines are in its target language.
    private string RememberLine(Message message, string iso)
    {
        // Japanese without kana is often detected as Chinese, so both share their lines.
        var key = (message.Type, iso == "zh" ? "ja" : iso);
        lock (recentLines)
        {
            if (!recentLines.TryGetValue(key, out var lines))
                recentLines[key] = lines = [];
            var earlier = string.Join('\n', lines);

            lines.Enqueue(message.CleanedContent.Replace("\uFFFD", "").Trim());
            if (lines.Count > MaxContextLines) lines.Dequeue();
            return earlier;
        }
    }

    public unsafe string GetChatMessageContext()
    {
        try
        {
            var chatLog = Service.gameGui.GetAddonByName<AddonChatLog>("ChatLog");
            var panel = chatLog == null
                ? null
                : Service.gameGui.GetAddonByName<AddonChatLogPanel>($"ChatLogPanel_{chatLog->TabIndex}");
            if (panel == null) return string.Empty;

            var payloads = SeString.Parse((byte*)panel->ChatText->GetText()).Payloads;

            var sb = new StringBuilder();
            var afterWrap = false;
            foreach (var payload in payloads)
            {
                switch (payload)
                {
                    case NewLinePayload:
                        afterWrap = true;
                        break;
                    case ItemPayload:
                        sb.Append("[Item] ");
                        break;
                    case MapLinkPayload:
                        sb.Append("[Map] ");
                        break;
                    case QuestPayload:
                        sb.Append("[Quest] ");
                        break;
                    case StatusPayload:
                        sb.Append("[Status] ");
                        break;
                    case TextPayload { Text: { } text }:
                        sb.Append(afterWrap ? text.TrimStart() : text);
                        afterWrap = false;
                        break;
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
