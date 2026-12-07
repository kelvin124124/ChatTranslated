using ChatTranslated.Chat;
using ChatTranslated.Localization;
using ChatTranslated.Translate;
using ChatTranslated.Utils;
using ChatTranslated.Windows.ConfigTabs;
using Dalamud.Bindings.ImGui;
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
    private float lastOutputFieldWidth = 0;
    private int lastContentLength = -1;

    [GeneratedRegex(@"(\p{IsCJKUnifiedIdeographs}|[^\x00-\x7F]|\w+|\s+|[^\w\s])")]
    private static partial Regex WordRegex();

    public MainWindow(Plugin plugin) : base("ChatTranslated", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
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
        ImGui.BeginChild("outputField", new Vector2(-1, -68 * scale), false);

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
        {
            outputText = contentToWrap;
            AddSoftReturnsToText(ref outputText, outputFieldWidth);
        }

        int bufferSize = Math.Max(outputText.Length + 4096, 8192);
        ImGui.InputTextMultiline("##ChatTranslated_MainWindow_output", ref outputText, bufferSize, new Vector2(-1, -1), ImGuiInputTextFlags.ReadOnly);
        ImGui.EndChild();
        ImGui.Separator();

        if (ImGui.IsKeyPressed(ImGuiKey.C) && (ImGui.GetIO().KeyCtrl || ImGui.GetIO().KeySuper))
        {
            Task.Run(() =>
            {
                string clipboardText = ImGui.GetClipboardText();
                string cleanedText = RemoveSoftReturns(clipboardText);
                if (clipboardText != cleanedText)
                    ImGui.SetClipboardText(cleanedText);
            });
        }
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
        string[] localizedLangs = [.. languages.Select(l => Resources.ResourceManager.GetString(l, Resources.Culture) ?? l)];
        ImGui.SetNextItemWidth(140 * scale);
        if (ImGui.Combo("##LanguageCombo", ref langIndex, localizedLangs, 7))
        {
            Service.configuration.SelectedMainWindowTargetLanguage = languages[langIndex];
            TranslationHandler.ClearTranslationCache();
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
                var message = new Message(null!, MessageSource.MainWindow, inputText) { Context = "null" };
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
            var translatedMessage = await TranslationHandler.TranslateMessage(message, Service.configuration.SelectedMainWindowTargetLanguage);

            if (translatedMessage.TranslatedContent == null)
            {
                translatedText = Resources.Main_Window_Translation_Failed;
                reverseTranslatedText = "";
                return;
            }

            translatedText = translatedMessage.TranslatedContent;

            var (reverseText, _) = await MachineTranslate.Translate(translatedMessage.TranslatedContent, Service.configuration.SelectedPluginLanguage);
            reverseTranslatedText = reverseText;
        }
        catch (Exception ex)
        {
            Service.pluginLog.Warning($"[MainWindow] Translation failed: {ex.Message}");
            translatedText = Resources.Main_Window_Translation_Failed;
            reverseTranslatedText = "";
        }
    }

    public void PrintToOutput(string message)
    {
        lock (sbLock)
        {
            sb.Append($"[{DateTime.Now:HH:mm}] {message}\n");
        }
    }

    private static void AddSoftReturnsToText(ref string str, float multilineWidth)
    {
        var sb = new StringBuilder();
        foreach (var line in str.Split('\n'))
        {
            if (sb.Length > 0) sb.AppendLine();
            sb.Append(WrapLine(line, multilineWidth));
        }
        str = sb.ToString();
    }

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
