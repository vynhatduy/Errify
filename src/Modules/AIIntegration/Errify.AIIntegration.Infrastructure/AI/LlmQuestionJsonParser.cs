using System.Text.Json;
using System.Text.Json.Serialization;
using Errify.QuestionBank.Contracts;

namespace Errify.AIIntegration.Infrastructure.AI;

internal static class LlmQuestionJsonParser
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> ValidLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        "A1", "A2", "B1", "B2", "C1", "C2"
    };

    public static bool TryParse(
        string responseBody,
        AiQuestionGenerationContractRequest request,
        out IReadOnlyList<AiGeneratedQuestionContract> questions)
    {
        questions = [];
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return false;
        }

        string? assistantJson;
        try
        {
            using JsonDocument envelopeDoc = JsonDocument.Parse(responseBody);
            if (!TryExtractAssistantContent(envelopeDoc.RootElement, out assistantJson))
            {
                return false;
            }
        }
        catch (JsonException)
        {
            return false;
        }

        string normalizedJson = StripMarkdownFences(assistantJson!);
        if (string.IsNullOrWhiteSpace(normalizedJson))
        {
            return false;
        }

        List<RawLlmQuestion>? rawQuestions;
        try
        {
            using JsonDocument innerDoc = JsonDocument.Parse(normalizedJson);
            if (innerDoc.RootElement.ValueKind == JsonValueKind.Array)
            {
                rawQuestions = JsonSerializer.Deserialize<List<RawLlmQuestion>>(normalizedJson, JsonOptions);
            }
            else if (innerDoc.RootElement.ValueKind == JsonValueKind.Object)
            {
                RawLlmEnvelope? wrapper = JsonSerializer.Deserialize<RawLlmEnvelope>(normalizedJson, JsonOptions);
                rawQuestions = wrapper?.Questions;
            }
            else
            {
                return false;
            }
        }
        catch (JsonException)
        {
            return false;
        }

        if (rawQuestions is null || rawQuestions.Count == 0)
        {
            return false;
        }

        var validated = new List<AiGeneratedQuestionContract>(rawQuestions.Count);
        foreach (RawLlmQuestion item in rawQuestions)
        {
            if (TryMapValidQuestion(item, request, out AiGeneratedQuestionContract? mapped))
            {
                validated.Add(mapped!);
            }
        }

        if (validated.Count == 0)
        {
            return false;
        }

        questions = validated;
        return true;
    }

    public static IReadOnlyList<AiGeneratedQuestionContract> BuildFallbackDrafts(
        AiQuestionGenerationContractRequest request)
    {
        string level = NormalizeLevel(request.ContentLevel, "A2");
        string topic = string.IsNullOrWhiteSpace(request.Topic) ? "General" : request.Topic.Trim();
        var drafts = new List<AiGeneratedQuestionContract>(request.Count);

        for (int index = 0; index < request.Count; index++)
        {
            drafts.Add(new AiGeneratedQuestionContract(
                $"[{topic} #{index + 1}] Select the accurate expression for pattern {request.ErrorPatternCode}: ___",
                level,
                $"Câu dự phòng do hệ thống sinh tự động cho mã lỗi {request.ErrorPatternCode} khi phản hồi JSON từ LLM không hợp lệ.",
                [
                    new($"accurate-usage-{index + 1}", true),
                    new($"common-mistake-a-{index + 1}", false),
                    new($"common-mistake-b-{index + 1}", false)
                ],
                [request.ErrorPatternCode]));
        }

        return drafts;
    }

    private static bool TryExtractAssistantContent(JsonElement root, out string? content)
    {
        content = null;

        if (root.TryGetProperty("choices", out JsonElement choices) &&
            choices.ValueKind == JsonValueKind.Array &&
            choices.GetArrayLength() > 0)
        {
            JsonElement firstChoice = choices[0];
            if (firstChoice.TryGetProperty("message", out JsonElement message) &&
                message.TryGetProperty("content", out JsonElement contentEl) &&
                contentEl.ValueKind == JsonValueKind.String)
            {
                content = contentEl.GetString();
                return !string.IsNullOrWhiteSpace(content);
            }
        }

        if (root.TryGetProperty("questions", out _))
        {
            content = root.GetRawText();
            return true;
        }

        return false;
    }

    private static bool TryMapValidQuestion(
        RawLlmQuestion item,
        AiQuestionGenerationContractRequest request,
        out AiGeneratedQuestionContract? question)
    {
        question = null;

        if (string.IsNullOrWhiteSpace(item.Content) ||
            string.IsNullOrWhiteSpace(item.ExplanationVi) ||
            item.Options is null ||
            item.Options.Count < 2)
        {
            return false;
        }

        var seenTexts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var mappedOptions = new List<AiQuestionOptionContract>(item.Options.Count);
        int correctCount = 0;

        string content = item.Content.Trim();
        string explanationVi = item.ExplanationVi.Trim();

        foreach (RawLlmOption option in item.Options)
        {
            if (string.IsNullOrWhiteSpace(option.Text))
            {
                return false;
            }

            string rawText = option.Text.Trim();
            string normalizedText = OptionCasingNormalizer.NormalizeOptionText(content, rawText);
            if (!seenTexts.Add(normalizedText))
            {
                return false;
            }

            if (option.IsCorrect)
            {
                correctCount++;
                explanationVi = OptionCasingNormalizer.NormalizeExplanation(explanationVi, rawText, normalizedText);
            }

            mappedOptions.Add(new AiQuestionOptionContract(normalizedText, option.IsCorrect));
        }

        if (correctCount != 1)
        {
            return false;
        }

        string level = NormalizeLevel(item.Level, NormalizeLevel(request.ContentLevel, "A2"));
        question = new AiGeneratedQuestionContract(
            content,
            level,
            explanationVi,
            mappedOptions,
            [request.ErrorPatternCode]);

        return true;
    }

    private static string NormalizeLevel(string? candidate, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(candidate) && ValidLevels.Contains(candidate.Trim()))
        {
            return candidate.Trim().ToUpperInvariant();
        }

        return fallback;
    }

    private static string StripMarkdownFences(string raw)
    {
        string trimmed = raw.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        int firstNewline = trimmed.IndexOf('\n');
        if (firstNewline >= 0)
        {
            trimmed = trimmed[(firstNewline + 1)..];
        }

        int closingFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
        if (closingFence >= 0)
        {
            trimmed = trimmed[..closingFence];
        }

        return trimmed.Trim();
    }

    private sealed class RawLlmEnvelope
    {
        [JsonPropertyName("questions")]
        public List<RawLlmQuestion>? Questions { get; set; }
    }

    private sealed class RawLlmQuestion
    {
        [JsonPropertyName("content")]
        public string? Content { get; set; }

        [JsonPropertyName("level")]
        public string? Level { get; set; }

        [JsonPropertyName("explanationVi")]
        public string? ExplanationVi { get; set; }

        [JsonPropertyName("options")]
        public List<RawLlmOption>? Options { get; set; }
    }

    private sealed class RawLlmOption
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("isCorrect")]
        public bool IsCorrect { get; set; }
    }
}
