using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using System.Text;

namespace ChatTranslated.Chat;

public class Message(string sender, MessageSource source, SeString originalContent, XivChatType type = XivChatType.Say)
{
    public string Sender { get; } = sender;
    public MessageSource Source { get; } = source;
    public SeString OriginalContent { get; } = originalContent;
    public XivChatType Type { get; } = type;

    // text accessors
    public string OriginalText => field ??= OriginalContent.TextValue;

    public string CleanedContent => field ??= PrivateUse.ToReplacementChar(ExtractText(OriginalContent));

    // translation state
    public string? TranslatedContent { get; set; }
    public string? Context { get; set; }

    private static string ExtractText(SeString seString)
    {
        var sb = new StringBuilder();
        var inLink = false;
        foreach (var payload in seString.Payloads)
        {
            switch (payload)
            {
                case TextPayload textPayload when !inLink:
                    sb.Append(textPayload.Text);
                    break;
                case PlayerPayload or ItemPayload or QuestPayload or MapLinkPayload or StatusPayload or PartyFinderPayload:
                    inLink = true;
                    break;
                case RawPayload: // link terminator (0x27 0x03)
                    inLink = false;
                    break;
            }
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
