using ChatTranslated.Utils;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Utility;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;
using System.Text;

namespace ChatTranslated.Chat;

public class Message(string sender, MessageSource source, ReadOnlySeString originalContent, XivChatType type)
{
    public string Sender { get; } = sender;
    public MessageSource Source { get; } = source;
    public ReadOnlySeString OriginalContent { get; } = originalContent;
    public XivChatType Type { get; } = type;

    // text accessors
    public string OriginalText { get; } = GetOriginalText(originalContent.AsSpan());

    public string CleanedContent => field ??= PrivateUse.ToReplacementChar(ExtractText(OriginalContent.AsSpan()));

    // translation state
    public string? TranslatedContent { get; set; }
    public Configuration.TranslationMode? TranslationMode { get; set; }
    public string? Context { get; set; }

    public Message(string sender, MessageSource source, string input)
        : this(sender, source, ForSeString(input), XivChatType.Say) => OriginalText = input;

    // Lumina reserves NUL, STX and ETX for SeString framing.
    internal static string ForSeString(string text) =>
        text.Replace('\0', '\uFFFD').Replace('\u0002', '\uFFFD').Replace('\u0003', '\uFFFD');

    private static string GetOriginalText(ReadOnlySeStringSpan content)
    {
        StringBuilder? text = null;
        var start = 0;
        foreach (var part in content.GetOffsetEnumerator())
        {
            var payload = part.Payload;
            if (!payload.IsMacro(MacroCode.Fixed)) continue;

            // Resolve only the fixed macro, leaving surrounding chat text and links untouched.
            text ??= new StringBuilder();
            text.Append(new ReadOnlySeStringSpan(content.Data[start..part.Offset]).ExtractText());
            start = part.Offset + payload.EnvelopeByteLength;
            var macro = new ReadOnlySeStringSpan(content.Data[part.Offset..start]);
            var value = Service.seStringEvaluator.Evaluate(macro).ExtractText();
            if (payload.TryGetExpression(out var group) && group.TryGetInt(out var id) && id is 100 or 200)
                text.Append(value);
            else
                text.Append($"{(char)SeIconChar.AutoTranslateOpen} {value} {(char)SeIconChar.AutoTranslateClose}");
        }

        if (text == null) return content.ExtractText();
        return text.Append(new ReadOnlySeStringSpan(content.Data[start..]).ExtractText()).ToString();
    }

    internal static LinkMacroPayloadType? LinkKind(ReadOnlySePayloadSpan payload) =>
        payload.IsMacro(MacroCode.Link) && payload.TryGetExpression(out var kind) && kind.TryGetInt(out var id)
            ? (LinkMacroPayloadType)id : null;

    private static string ExtractText(ReadOnlySeStringSpan content)
    {
        var sb = new StringBuilder();
        var inLink = false;
        foreach (var payload in content)
        {
            if (LinkKind(payload) is { } type)
                inLink = type is LinkMacroPayloadType.Character or LinkMacroPayloadType.Item
                    or LinkMacroPayloadType.Quest or LinkMacroPayloadType.MapPosition
                    or LinkMacroPayloadType.Status or LinkMacroPayloadType.PartyFinder;
            else if (!inLink && payload.Type == ReadOnlySePayloadType.Text)
                sb.Append(Encoding.UTF8.GetString(payload.Body));
        }
        return sb.ToString();
    }
}

public enum MessageSource
{
    Chat,
    PartyFinder,
    MainWindow,
    Ipc
}
