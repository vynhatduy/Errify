using Errify.QuestionBank.Contracts;

namespace Errify.AIIntegration.Infrastructure.AI;

internal static class QuestionGenerationPromptBuilder
{
    public static string BuildSystemPrompt()
    {
        return """
               You are an expert bilingual English-Vietnamese ESL grammar & error-analysis question author for Errify.
               Generate multiple-choice diagnostic questions targeting a specific English error pattern for Vietnamese learners.

               STRICT OUTPUT RULES (TUÂN THỦ TUYỆT ĐỐI):
               1. Return ONLY valid raw JSON matching this exact schema (no markdown fences, no commentary):
                  {
                    "questions": [
                      {
                        "content": "Sentence with ___ blank for the learner to fill in.",
                        "level": "A1",
                        "explanationVi": "Giải thích ngắn gọn, dễ hiểu bằng tiếng Việt vì sao đáp án đúng phù hợp ngữ pháp.",
                        "options": [
                          { "text": "correct option", "isCorrect": true },
                          { "text": "distractor 1", "isCorrect": false },
                          { "text": "distractor 2", "isCorrect": false }
                        ]
                      }
                    ]
                  }
               2. Every question MUST contain at least 3 distinct options and EXACTLY ONE option with "isCorrect": true.
               3. "level" MUST be one of: A1, A2, B1, B2, C1, C2.
               4. "explanationVi" MUST be clear, natural Vietnamese explaining the specific grammar rule and common Vietnamese learner pitfall.
               5. When the blank "___" appears in the middle of a sentence (not at the start), all answer options (except proper nouns or pronoun "I") and their quoted forms in "explanationVi" MUST start with a lowercase letter (e.g. "is", NOT "Is").
               """;
    }

    public static string BuildUserPrompt(AiQuestionGenerationContractRequest request)
    {
        string topic = string.IsNullOrWhiteSpace(request.Topic)
            ? "Everyday communication"
            : request.Topic.Trim();

        return $"""
                Generate {request.Count} diagnostic English multiple-choice question(s):
                - ErrorPatternCode: {request.ErrorPatternCode}
                - CEFR Level: {request.ContentLevel}
                - Topic: {topic}
                Return strictly JSON with the "questions" array of length {request.Count}.
                """;
    }
}
