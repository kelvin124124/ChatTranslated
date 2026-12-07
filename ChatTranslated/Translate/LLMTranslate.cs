using ChatTranslated.Chat;
using ChatTranslated.Utils;
using Dalamud.Utility;

using System;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static ChatTranslated.Configuration;

namespace ChatTranslated.Translate;

internal static partial class OpenAITranslate
{
    [GeneratedRegex(@"#### Translation\s*\n(.+)$", RegexOptions.Singleline)]
    private static partial Regex TranslationSectionRegex();

    private const string OpenAIUrl = "https://api.openai.com/v1/chat/completions";

    // Chat Completions reasoning_effort values. "low" is the default.
    internal static readonly string[] ReasoningEfforts = ["minimal", "low", "medium", "high"];

    // optional request fields are left out instead of sent as null
    private static readonly JsonSerializerOptions RequestJsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    // gpt-4* still accepts temperature. Later OpenAI chat models (gpt-5, gpt-6, ...) reject it.
    internal static bool IsReasoningModel(string? model) =>
        model?.StartsWith("gpt-4", StringComparison.Ordinal) != true;

    public static async Task<(string, TranslationMode?)> Translate(
        Message message, string targetLanguage, string model,
        string baseUrl = OpenAIUrl, string? apiKey = null)
    {
        apiKey ??= Service.configuration.OpenAI_API_Key;

        var prompt = BuildPrompt(targetLanguage, message.Context);

        // Official OpenAI rejects max_tokens. Reasoning models also reject any temperature but the
        // default, and they spend part of the token budget on hidden reasoning.
        var isOpenAI = baseUrl == OpenAIUrl;
        var isReasoningModel = isOpenAI && IsReasoningModel(model);
        var maxTokens = Math.Max(prompt.Length, 80) + (isReasoningModel ? 1024 : 0);
        var reasoningEffort = Service.configuration.OpenAI_ReasoningEffort;
        if (Array.IndexOf(ReasoningEfforts, reasoningEffort) < 0)
            reasoningEffort = "low";

        var userMsg = $"Translate to: {targetLanguage}\n#### Original Text\n{message.OriginalText}";
        var requestData = new
        {
            model,
            temperature = isReasoningModel ? (double?)null : 0.6,
            reasoning_effort = isReasoningModel ? reasoningEffort : null,
            max_tokens = isOpenAI ? (int?)null : maxTokens,
            max_completion_tokens = isOpenAI ? maxTokens : (int?)null,
            messages = new[]
            {
                new { role = "system", content = prompt },
                new { role = "user", content = userMsg }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, baseUrl)
        {
            Content = new StringContent(JsonSerializer.Serialize(requestData, RequestJsonOptions), Encoding.UTF8, "application/json"),
            Headers = { { "Authorization", $"Bearer {apiKey}" } }
        };

        try
        {
            using var doc = await TranslationHandler.SendJsonAsync(request).ConfigureAwait(false);
            var translated = RequireTranslatedText(
                doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content"));

            if (translated == message.OriginalText)
                return await TranslationHandler.FallbackToMachine(message.OriginalText, targetLanguage,
                    "Message was not translated. Falling back to machine translate.");

            var translationMatch = TranslationSectionRegex().Match(translated);
            translated = translationMatch.Success ? translationMatch.Groups[1].Value.Trim() : translated;

            // LLM likely generated slop
            if (translated.AsSpan().Count('\n') >= 3)
            {
                var trimmed = translated.Split("\n\n", 2)[0].Trim();
                if (!trimmed.IsNullOrWhitespace())
                    translated = trimmed;
            }

            return (translated, TranslationMode.OpenAI);
        }
        catch (Exception ex)
        {
            return await TranslationHandler.FallbackToMachine(message.OriginalText, targetLanguage,
                "OpenAI Translate failed to translate. Falling back to machine translation.", ex);
        }
    }

    // Target language is communicated via the user message ("Translate to: ..."), not the system prompt.
    public const string DefaultPrompt = """
        You are a precise translator for FFXIV game content.

        TRANSLATION RULES:
        1. Be mindful of FFXIV-specific terms, but translate all content appropriately
        2. Preserve all formatting and tone.

        OUTPUT RULES:
        1. First, in a "#### Reasoning" section, BRIEFLY identify FFXIV-specific terms and their meanings
        2. Your response must then include "#### Translation"
        3. Write only the translated text after this header
        4. If the original text is already in target language, return it WITHOUT modification. Do not expand abbreviations or slang. Ignore typos.

        Example response format:
        #### Reasoning
        [BRIEF analysis and translation process]

        #### Translation
        [Only the translated text goes here]
        """;

    private static string BuildPrompt(string targetLanguage, string? context)
    {
        var prompt = Service.configuration.UseCustomPrompt
            ? Service.configuration.LLM_CustomPrompt.Replace("{targetLanguage}", targetLanguage)
            : DefaultPrompt;

        if (!Service.configuration.UseContext || context == null) return prompt;
        return prompt + $"""

            CONTEXT (Use if relevant):
            "[CT]" lines are translations.
            <context>
            {context}
            </context>
            """;
    }

    internal static string RequireTranslatedText(JsonElement textElement)
    {
        var translated = textElement.GetString()?.Trim();
        if (translated.IsNullOrWhitespace())
            throw new Exception("Translation not found in the expected structure.");
        return translated;
    }
}

internal static class LLMProxyTranslate
{
    private static readonly string? Cfv5 = ReadSecret("ChatTranslated.Resources.cfv5.secret").Trim();

    private static string ReadSecret(string resourceName)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        if (stream == null) return "";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    // omit null; keep newest 1500 chars
    private const int MaxProxyContextChars = 1500;

    internal static string NormalizeProxyContext(string? context)
    {
        if (!Service.configuration.UseContext || string.IsNullOrWhiteSpace(context) || context == "null")
            return "null";

        if (context.Length <= MaxProxyContextChars)
            return context;

        var start = context.Length - MaxProxyContextChars;
        var newline = context.IndexOf('\n', Math.Max(0, start - 1));
        return newline >= 0 ? context[(newline + 1)..] : context[start..];
    }

    public static async Task<(string, TranslationMode?)> Translate(Message message, string targetLanguage)
    {
#if DEBUG
        var apiKey = Service.configuration.Proxy_API_Key;
#else
        var apiKey = Cfv5;
        if (string.IsNullOrEmpty(apiKey))
            return await TranslationHandler.FallbackToMachine(message.OriginalText, targetLanguage,
                "LLMProxy API key not found. Falling back to machine translate.");
#endif

        try
        {
            var context = NormalizeProxyContext(message.Context);
            var requestData = new { targetLanguage, message = message.OriginalText, context };
            using var request = new HttpRequestMessage(HttpMethod.Post, Service.configuration.Proxy_Url)
            {
                Content = new StringContent(JsonSerializer.Serialize(requestData), Encoding.UTF8, "application/json")
            };
            request.Headers.TryAddWithoutValidation("x-api-key", apiKey);

            using var jsonDoc = await TranslationHandler.SendJsonAsync(request).ConfigureAwait(false);

            var translated = OpenAITranslate.RequireTranslatedText(jsonDoc.RootElement.GetProperty("translated"));
            if (translated == message.OriginalText)
                return await TranslationHandler.FallbackToMachine(message.OriginalText, targetLanguage,
                    "Message was not translated. Falling back to machine translate.");

            if (jsonDoc.RootElement.TryGetProperty("responseTime", out var responseTime))
                Service.pluginLog.Info($"Request processed in: {responseTime}");

            return (translated.Replace("\n", string.Empty), TranslationMode.LLMProxy);
        }
        catch (Exception ex)
        {
            return await TranslationHandler.FallbackToMachine(message.OriginalText, targetLanguage,
                "LLMProxy Translate failed to translate. Falling back to machine translate.", ex);
        }
    }
}

internal static class OpenAICompatible
{
    public static Task<(string, TranslationMode?)> Translate(Message message, string targetLanguage) =>
        OpenAITranslate.Translate(
            message, targetLanguage, Service.configuration.LLM_Model,
            Service.configuration.LLM_API_endpoint, Service.configuration.LLM_API_Key);
}
