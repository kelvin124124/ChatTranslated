using ChatTranslated.Chat;
using ChatTranslated.Localization;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using ChatTranslated.Windows.ConfigTabs;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using System;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ChatTranslated.Windows;

public partial class MainWindow : Window
{
    private static readonly StringBuilder sb = new();
    private static readonly Lock sbLock = new();
    private static readonly string[] languages = LanguagesTab.SupportedLanguages;

    internal string outputText = "";
    internal string inputText = "";
    private string translatedText = "";
    private string reverseTranslatedText = "";
    private float lastOutputFieldWidth;
    private int lastContentLength = -1;

    [GeneratedRegex(@"[^\x00-\x7F]|\w+|\s+|.")]
    private static partial Regex WordRegex();

    public MainWindow() : base("ChatTranslated", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        Size = new Vector2(360, 220);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        float scale = ImGuiHelpers.GlobalScale;
        DrawOutputField(scale);
        DrawInputField(scale);
    }

    private void DrawOutputField(float scale)
    {
        using (ImRaii.Child("outputField", new Vector2(-1, -68 * scale)))
        {
            float outputFieldWidth = ImGui.GetContentRegionAvail().X;

            string? contentToWrap = null;
            lock (sbLock)
            {
                // The history only grows, so its length identifies the last rendered snapshot.
                if (sb.Length != lastContentLength || Math.Abs(outputFieldWidth - lastOutputFieldWidth) > 0.1f)
                {
                    contentToWrap = sb.ToString();
                    lastContentLength = sb.Length;
                    lastOutputFieldWidth = outputFieldWidth;
                }
            }

            if (contentToWrap != null)
                outputText = AddSoftReturnsToText(contentToWrap, outputFieldWidth);

            int bufferSize = Math.Max(outputText.Length + 4096, 8192);
            ImGui.InputTextMultiline("##ChatTranslated_MainWindow_output", ref outputText, bufferSize, new Vector2(-1, -1), ImGuiInputTextFlags.ReadOnly);
            bool outputFocused = ImGui.IsItemActive() || ImGui.IsItemFocused();

            // soft-return cleanup for copies from this output field
            if (outputFocused && ImGui.IsKeyPressed(ImGuiKey.C) && (ImGui.GetIO().KeyCtrl || ImGui.GetIO().KeySuper))
            {
                string clipboardText = ImGui.GetClipboardText();
                string cleanedText = RemoveSoftReturns(clipboardText);
                if (clipboardText != cleanedText)
                    ImGui.SetClipboardText(cleanedText);
            }
        }
        ImGui.Separator();
    }

    private void DrawInputField(float scale)
    {
        int langIndex = Array.IndexOf(languages, Service.configuration.SelectedMainWindowTargetLanguage);
        if (langIndex < 0)
        {
            langIndex = 0;
            Service.configuration.SelectedMainWindowTargetLanguage = languages[0];
            Service.configuration.Save();
        }
        string[] localizedLangs = [.. languages.Select(l => Loc.T(l))];
        ImGui.SetNextItemWidth(140 * scale);
        if (ImGui.Combo("##LanguageCombo", ref langIndex, localizedLangs, 7))
        {
            Service.configuration.SelectedMainWindowTargetLanguage = languages[langIndex];
            Service.configuration.Save();
        }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - (120 * scale));
        ImGui.InputText("##input", ref inputText, 500);
        ImGui.SameLine();
        if (ImGui.Button(Resources.Translate, new Vector2(60 * scale, 0)))
        {
            if (!string.IsNullOrWhiteSpace(inputText))
            {
                var message = new Message("", MessageSource.MainWindow, inputText) { Context = "null" };
                _ = ProcessInputAsync(message);
                inputText = "";
            }
        }
        ImGui.SameLine();
        if (ImGui.Button(Resources.Copy, new Vector2(45 * scale, 0)))
        {
            if (!string.IsNullOrEmpty(translatedText))
                ImGui.SetClipboardText(translatedText);
        }

        ImGui.TextDisabled("TL:");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(Resources.Main_Window_Translated_text);
        ImGui.SameLine();
        ImGui.TextUnformatted(translatedText);

        ImGui.TextDisabled("RT:");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(Resources.Main_Window_Reverse_translation);
        ImGui.SameLine();
        ImGui.TextUnformatted(reverseTranslatedText);
    }

    private async Task ProcessInputAsync(Message message)
    {
        try
        {
            await TranslationHandler.TranslateMessage(message, Service.configuration.SelectedMainWindowTargetLanguage);
            translatedText = message.TranslatedContent!;

            reverseTranslatedText = "";
            var reverseTarget = await DetectInputLanguageAsync(message.OriginalText);
            var (reverseText, _) = await MachineTranslate.Translate(message.TranslatedContent!, reverseTarget);
            if (translatedText != message.TranslatedContent) return;
            reverseTranslatedText = reverseText;
        }
        catch (Exception ex)
        {
            Service.pluginLog.Warning($"[MainWindow] Translation failed: {ex.Message}");
            translatedText = Resources.Main_Window_Translation_Failed;
            reverseTranslatedText = "";
        }
    }

    private static async Task<string> DetectInputLanguageAsync(string input)
    {
        if (Service.configuration.SelectedDetectionSource == Configuration.DetectionSource.Online)
        {
            var iso = await OnlineLanguageDetector.DetectIsoAsync(input);
            if (iso != null) return iso;
        }

        var (score, localIso) = await Task.Run(() => LanguageDetector.GetLinguaResult(input));
        return score >= 0.40 && localIso != null ? localIso : Service.configuration.EffectiveTargetLanguage;
    }

    public void PrintToOutput(string message)
    {
        lock (sbLock)
        {
            sb.Append($"[{DateTime.Now:HH:mm}] {message}\n");
        }
    }

    private static string AddSoftReturnsToText(string str, float multilineWidth) =>
        string.Join(Environment.NewLine, str.Split('\n').Select(line => WrapLine(line, multilineWidth)));

    private static string WrapLine(string line, float multilineWidth)
    {
        var wrappedLine = new StringBuilder();
        foreach (var word in WordRegex().Matches(line).Select(m => m.Value))
        {
            if (ImGui.CalcTextSize(wrappedLine + word).X + 20f > multilineWidth)
                wrappedLine.AppendLine();
            wrappedLine.Append(word);
        }
        return wrappedLine.ToString().TrimEnd();
    }

    private static string RemoveSoftReturns(string str) => str.Replace("\r\n", string.Empty);
}
