using Errify.QuestionBank.Contracts;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.QuestionBank.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Errify.QuestionBank.Infrastructure.Seed;

public sealed class ReflexSignalSeeder
{
    private readonly QuestionBankDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public ReflexSignalSeeder(QuestionBankDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        bool changed = false;

        bool anyReflexQuestionExists = await _dbContext.ReflexQuestions
            .AsNoTracking()
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!anyReflexQuestionExists)
        {
            IReadOnlyList<ReflexQuestion> defaultReflex = BuildDefaultReflexQuestions(now);
            _dbContext.ReflexQuestions.AddRange(defaultReflex);
            changed = true;
        }
        else
        {
            changed |= await NormalizeLegacyReflexQuestionsAsync(now, cancellationToken).ConfigureAwait(false);
        }

        bool anySignalExists = await _dbContext.Questions
            .AsNoTracking()
            .AnyAsync(static q => q.SignalTag != null && q.SignalTag != string.Empty, cancellationToken)
            .ConfigureAwait(false);

        if (!anySignalExists)
        {
            IReadOnlyList<Question> seedQuestions = BuildDefaultClusters(now);
            _dbContext.Questions.AddRange(seedQuestions);
            changed = true;
        }

        changed |= await NormalizeLegacyMidSentenceOptionsAsync(now, cancellationToken).ConfigureAwait(false);
        changed |= await NormalizeMisleadingPresentSimpleExplanationsAsync(now, cancellationToken).ConfigureAwait(false);
        changed |= await NormalizeDoubleConjunctionYetDistractorsAsync(now, cancellationToken).ConfigureAwait(false);

        if (changed)
        {
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    internal async Task<bool> NormalizeMisleadingPresentSimpleExplanationsAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        List<Question> candidates = await _dbContext.Questions
            .Where(q =>
                q.ExplanationVi.Contains("within twenty-four hours") ||
                q.ExplanationVi.Contains("within 24 hours"))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        bool anyUpdated = false;
        const string clarification = " Lưu ý: thời hạn xử lý ('within 24 hours' / 'within twenty-four hours') không phải dấu hiệu thời gian của hiện tại đơn như always/every day/usually.";

        foreach (Question question in candidates)
        {
            if (question.ExplanationVi.Contains("không phải dấu hiệu thời gian của hiện tại đơn", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            bool isMisleading =
                question.Content.Contains("complaint", StringComparison.OrdinalIgnoreCase) ||
                question.ExplanationVi.Contains("dấu hiệu", StringComparison.OrdinalIgnoreCase) ||
                question.ExplanationVi.Contains("('within", StringComparison.OrdinalIgnoreCase);

            if (!isMisleading)
            {
                continue;
            }

            string updated = question.ExplanationVi
                .Replace("('within twenty-four hours')", "(chính sách/quy trình thường lệ)", StringComparison.OrdinalIgnoreCase)
                .Replace("('within 24 hours')", "(chính sách/quy trình thường lệ)", StringComparison.OrdinalIgnoreCase)
                .Replace("Dấu hiệu nhận biết: \"within 24 hours\" và ", "Thì hiện tại đơn dùng cho ", StringComparison.OrdinalIgnoreCase)
                .Replace("Dấu hiệu nhận biết: 'within 24 hours' và ", "Thì hiện tại đơn dùng cho ", StringComparison.OrdinalIgnoreCase);

            updated = $"{updated.Trim()}{clarification}";
            if (question.UpdateExplanationVi(updated, now))
            {
                anyUpdated = true;
            }
        }

        return anyUpdated;
    }

    internal async Task<bool> NormalizeDoubleConjunctionYetDistractorsAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        List<Question> candidates = await _dbContext.Questions
            .Where(q => q.ErrorPatternCodes.Any(p => p.Value == "ALTHOUGH_BUT_DOUBLE_CONJUNCTION"))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        bool anyUpdated = false;
        foreach (Question question in candidates)
        {
            if (question.ReplaceYetDistractorInConcessiveClause(now))
            {
                anyUpdated = true;
            }
        }

        return anyUpdated;
    }

    private async Task<bool> NormalizeLegacyReflexQuestionsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<ReflexQuestion> candidates = await _dbContext.ReflexQuestions
            .Where(r =>
                (r.TenseGroup == ReflexTenseGroup.PresentSimple &&
                 (r.SentenceTemplate.EndsWith("always.") || r.SentenceTemplate.EndsWith("always") ||
                  r.SentenceTemplate.EndsWith("usually.") || r.SentenceTemplate.EndsWith("usually") ||
                  r.SentenceTemplate.EndsWith("often.") || r.SentenceTemplate.EndsWith("often"))) ||
                (r.TenseGroup == ReflexTenseGroup.PastPerfect &&
                 (r.SentenceTemplate.Contains("before the deadline yesterday") ||
                  r.SentenceTemplate.Contains("before dinner yesterday"))) ||
                r.SentenceTemplate.EndsWith(".."))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        bool anyUpdated = false;
        foreach (ReflexQuestion item in candidates)
        {
            if (item.NormalizeLegacyTemplate(now))
            {
                anyUpdated = true;
            }
        }

        return anyUpdated;
    }

    private async Task<bool> NormalizeLegacyMidSentenceOptionsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<Question> candidates = await _dbContext.Questions
            .Where(q => q.Content.Contains("___") && q.AnswerOptions.Any(o =>
                o.Text == "Is" || o.Text == "Are" || o.Text == "Was" || o.Text == "Were" || o.Text == "Am" ||
                o.Text == "Do" || o.Text == "Does" || o.Text == "Did" || o.Text == "Have" || o.Text == "Has" || o.Text == "Had" ||
                o.Text == "Will" || o.Text == "Would" || o.Text == "Can" || o.Text == "Could" || o.Text == "Should"))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        bool anyUpdated = false;
        foreach (Question question in candidates)
        {
            if (question.NormalizeOptionTexts(
                    OptionCasingNormalizer.NormalizeOptionText,
                    OptionCasingNormalizer.NormalizeExplanation,
                    now))
            {
                anyUpdated = true;
            }
        }

        return anyUpdated;
    }

    public static IReadOnlyList<ReflexQuestion> BuildDefaultReflexQuestions(DateTimeOffset now)
    {
        return
        [
            // PastSimple - yesterday cluster (regular + contrast pair She cooked yesterday.)
            ReflexQuestion.Create(Guid.NewGuid(), "I {0} yesterday.", "walk", "walked", "yesterday", ReflexTenseGroup.PastSimple, "yesterday → V-ed", false, now, "REFLEX-Q-PAST-01"),
            ReflexQuestion.Create(Guid.NewGuid(), "She {0} yesterday.", "cook", "cooked", "yesterday", ReflexTenseGroup.PastSimple, "yesterday → V-ed", false, now, "REFLEX-Q-PAST-02"),
            ReflexQuestion.Create(Guid.NewGuid(), "We {0} yesterday.", "play", "played", "yesterday", ReflexTenseGroup.PastSimple, "yesterday → V-ed", false, now, "REFLEX-Q-PAST-03"),
            ReflexQuestion.Create(Guid.NewGuid(), "They {0} a movie yesterday.", "watch", "watched", "yesterday", ReflexTenseGroup.PastSimple, "yesterday → V-ed", false, now, "REFLEX-Q-PAST-04"),

            // PastSimple - irregular & other past signals (last night, two days ago)
            ReflexQuestion.Create(Guid.NewGuid(), "He {0} to school yesterday.", "go", "went", "yesterday", ReflexTenseGroup.PastSimple, "yesterday → quá khứ bất quy tắc (go → went)", true, now, "REFLEX-Q-PAST-05"),
            ReflexQuestion.Create(Guid.NewGuid(), "I {0} pho last night.", "eat", "ate", "last night", ReflexTenseGroup.PastSimple, "last night → quá khứ bất quy tắc (eat → ate)", true, now, "REFLEX-Q-PAST-06"),
            ReflexQuestion.Create(Guid.NewGuid(), "We {0} a rainbow last night.", "see", "saw", "last night", ReflexTenseGroup.PastSimple, "last night → quá khứ bất quy tắc (see → saw)", true, now, "REFLEX-Q-PAST-07"),
            ReflexQuestion.Create(Guid.NewGuid(), "She {0} the bus two days ago.", "take", "took", "two days ago", ReflexTenseGroup.PastSimple, "ago → quá khứ bất quy tắc (take → took)", true, now, "REFLEX-Q-PAST-08"),

            // PresentSimple - every day cluster (including contrast pair She cooks every day.)
            ReflexQuestion.Create(Guid.NewGuid(), "She {0} every day.", "cook", "cooks", "every day", ReflexTenseGroup.PresentSimple, "every day + She → V-s", false, now, "REFLEX-Q-PRES-01"),
            ReflexQuestion.Create(Guid.NewGuid(), "I {0} every day.", "walk", "walk", "every day", ReflexTenseGroup.PresentSimple, "every day + I → V nguyên mẫu", false, now, "REFLEX-Q-PRES-02"),
            ReflexQuestion.Create(Guid.NewGuid(), "We {0} every day.", "play", "play", "every day", ReflexTenseGroup.PresentSimple, "every day + We → V nguyên mẫu", false, now, "REFLEX-Q-PRES-03"),
            ReflexQuestion.Create(Guid.NewGuid(), "He {0} every day.", "work", "works", "every day", ReflexTenseGroup.PresentSimple, "every day + He → V-s", false, now, "REFLEX-Q-PRES-04"),

            // PresentSimple - usually / always (natural pre-verb placement)
            ReflexQuestion.Create(Guid.NewGuid(), "They usually {0} English.", "study", "study", "usually", ReflexTenseGroup.PresentSimple, "usually + They → V nguyên mẫu", false, now, "REFLEX-Q-PRES-05"),
            ReflexQuestion.Create(Guid.NewGuid(), "She usually {0} coffee.", "drink", "drinks", "usually", ReflexTenseGroup.PresentSimple, "usually + She → V-s", false, now, "REFLEX-Q-PRES-06"),
            ReflexQuestion.Create(Guid.NewGuid(), "He always {0} up early.", "wake", "wakes", "always", ReflexTenseGroup.PresentSimple, "always + He → V-s", false, now, "REFLEX-Q-PRES-07"),
            ReflexQuestion.Create(Guid.NewGuid(), "I always {0} books.", "read", "read", "always", ReflexTenseGroup.PresentSimple, "always + I → V nguyên mẫu", false, now, "REFLEX-Q-PRES-08")
        ];
    }

    public static IReadOnlyList<Question> BuildDefaultClusters(DateTimeOffset now)
    {
        return
        [
            // Cluster 1: yesterday (Past Simple)
            CreateReflex("REFLEX-V1-YESTERDAY-01", "I ___ (walk) yesterday.", "yesterday", "walked", ["walk", "walks", "walking"], "PAST_TENSE_MISSING_ED", "Dấu hiệu 'yesterday' chỉ thời gian trong quá khứ -> dùng động từ quá khứ đơn 'walked'.", now),
            CreateReflex("REFLEX-V1-YESTERDAY-02", "She ___ (cook) yesterday.", "yesterday", "cooked", ["cook", "cooks", "cooking"], "PAST_TENSE_MISSING_ED", "Dấu hiệu 'yesterday' chỉ thời gian trong quá khứ -> dùng động từ quá khứ đơn 'cooked'.", now),
            CreateReflex("REFLEX-V1-YESTERDAY-03", "We ___ (play) yesterday.", "yesterday", "played", ["play", "plays", "playing"], "PAST_TENSE_MISSING_ED", "Dấu hiệu 'yesterday' chỉ thời gian trong quá khứ -> dùng động từ quá khứ đơn 'played'.", now),
            CreateReflex("REFLEX-V1-YESTERDAY-04", "They ___ (go) yesterday.", "yesterday", "went", ["go", "goes", "going"], "IRREGULAR_PAST_FORM_ERROR", "Dấu hiệu 'yesterday' dùng thì quá khứ đơn; dạng bất quy tắc của 'go' là 'went'.", now),

            // Cluster 2: every day (Present Simple)
            CreateReflex("REFLEX-V1-EVERYDAY-01", "I ___ (walk) every day.", "every day", "walk", ["walked", "walking", "walks"], "THIRD_PERSON_S_MISSING", "Dấu hiệu 'every day' diễn tả thói quen ở hiện tại đơn; chủ ngữ 'I' dùng động từ nguyên mẫu 'walk'.", now),
            CreateReflex("REFLEX-V1-EVERYDAY-02", "We ___ (play) every day.", "every day", "play", ["played", "playing", "plays"], "SUBJECT_VERB_PLURAL_MISMATCH", "Dấu hiệu 'every day' dùng hiện tại đơn; chủ ngữ số nhiều 'We' đi với động từ nguyên mẫu 'play'.", now),
            CreateReflex("REFLEX-V1-EVERYDAY-03", "They ___ (cook) every day.", "every day", "cook", ["cooked", "cooking", "cooks"], "SUBJECT_VERB_PLURAL_MISMATCH", "Dấu hiệu 'every day' dùng hiện tại đơn; chủ ngữ số nhiều 'They' đi với động từ nguyên mẫu 'cook'.", now),
            CreateReflex("REFLEX-V1-EVERYDAY-04", "She ___ (walk) every day.", "every day", "walks", ["walk", "walked", "walking"], "THIRD_PERSON_S_MISSING", "Dấu hiệu 'every day' dùng hiện tại đơn; chủ ngữ ngôi 3 số ít 'She' phải thêm '-s': 'walks'.", now),

            // Cluster 3: at the moment (Present Continuous)
            CreateReflex("REFLEX-V1-MOMENT-01", "She ___ (read) at the moment.", "at the moment", "is reading", ["reads", "read", "was reading"], "COPULA_BE_MISSING", "Dấu hiệu 'at the moment' diễn tả hành động đang diễn ra -> dùng hiện tại tiếp diễn 'is reading'.", now),
            CreateReflex("REFLEX-V1-MOMENT-02", "They ___ (study) at the moment.", "at the moment", "are studying", ["study", "studied", "is studying"], "SUBJECT_VERB_PLURAL_MISMATCH", "Dấu hiệu 'at the moment' với chủ ngữ 'They' -> dùng hiện tại tiếp diễn 'are studying'.", now),
            CreateReflex("REFLEX-V1-MOMENT-03", "I ___ (write) at the moment.", "at the moment", "am writing", ["write", "wrote", "is writing"], "COPULA_BE_MISSING", "Dấu hiệu 'at the moment' với chủ ngữ 'I' -> dùng hiện tại tiếp diễn 'am writing'.", now),
            CreateReflex("REFLEX-V1-MOMENT-04", "He ___ (run) at the moment.", "at the moment", "is running", ["runs", "ran", "are running"], "COPULA_BE_MISSING", "Dấu hiệu 'at the moment' với chủ ngữ 'He' -> dùng hiện tại tiếp diễn 'is running'.", now),

            // Cluster 4: since 2020 (Present Perfect)
            CreateReflex("REFLEX-V1-SINCE-01", "I ___ (live) here since 2020.", "since 2020", "have lived", ["lived", "live", "am living"], "PERFECT_VS_PAST_SIMPLE", "Dấu hiệu 'since 2020' nối quá khứ tới hiện tại -> dùng hiện tại hoàn thành 'have lived'.", now),
            CreateReflex("REFLEX-V1-SINCE-02", "She ___ (work) here since 2020.", "since 2020", "has worked", ["worked", "works", "is working"], "PERFECT_VS_PAST_SIMPLE", "Dấu hiệu 'since 2020' với chủ ngữ 'She' -> dùng hiện tại hoàn thành 'has worked'.", now),
            CreateReflex("REFLEX-V1-SINCE-03", "We ___ (know) him since 2020.", "since 2020", "have known", ["knew", "know", "are knowing"], "PERFECT_VS_PAST_SIMPLE", "Dấu hiệu 'since 2020' với 'know' -> dùng hiện tại hoàn thành 'have known'.", now),
            CreateReflex("REFLEX-V1-SINCE-04", "They ___ (be) friends since 2020.", "since 2020", "have been", ["were", "are", "was"], "PERFECT_VS_PAST_SIMPLE", "Dấu hiệu 'since 2020' với 'They' -> dùng hiện tại hoàn thành 'have been'.", now)
        ];
    }

    private static Question CreateReflex(
        string externalKey,
        string content,
        string signalTag,
        string correct,
        string[] distractors,
        string patternCode,
        string explanationVi,
        DateTimeOffset now)
    {
        var options = new List<AnswerOption>
        {
            AnswerOption.Create(Guid.NewGuid(), correct, isCorrect: true, displayOrder: 0)
        };

        for (int i = 0; i < distractors.Length; i++)
        {
            options.Add(AnswerOption.Create(Guid.NewGuid(), distractors[i], isCorrect: false, displayOrder: i + 1));
        }

        return Question.Create(
            Guid.NewGuid(),
            content,
            ContentLevel.A1,
            explanationVi,
            QuestionSource.Manual,
            options,
            [ErrorPatternCode.Create(patternCode)],
            now,
            externalKey,
            signalTag);
    }
}
