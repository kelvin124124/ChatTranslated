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

    public string CleanedContent => field ??= PrivateUse.ToReplacementChar(TextWithoutLinks(OriginalContent.AsSpan()));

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
        if (content.IsTextOnly()) return content.ExtractText();

        var text = new StringBuilder();
        foreach (var part in content.GetOffsetEnumerator())
        {
            var payload = part.Payload;
            ReadOnlySeStringSpan segment = content.Data.Slice(part.Offset, payload.EnvelopeByteLength);
            if (!payload.IsMacro(MacroCode.Fixed))
            {
                text.Append(segment.ExtractText());
                continue;
            }

            var value = Service.seStringEvaluator.Evaluate(segment).ExtractText();
            text.Append(FirstInt(payload) is 100 or 200
                ? value
                : $"{(char)SeIconChar.AutoTranslateOpen} {value} {(char)SeIconChar.AutoTranslateClose}");
        }
        return text.ToString();
    }

    private static int? FirstInt(ReadOnlySePayloadSpan payload) =>
        payload.TryGetExpression(out var expression) && expression.TryGetInt(out var value) ? value : null;

    internal static LinkMacroPayloadType? LinkKind(ReadOnlySePayloadSpan payload) =>
        payload.IsMacro(MacroCode.Link) ? (LinkMacroPayloadType?)FirstInt(payload) : null;

    private static string TextWithoutLinks(ReadOnlySeStringSpan content)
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
    MainWindow
}
