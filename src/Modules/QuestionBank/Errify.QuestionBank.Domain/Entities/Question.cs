using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.QuestionBank.Domain.Entities;

public sealed class Question : AggregateRoot
{
    private readonly List<AnswerOption> _answerOptions = [];
    private readonly List<ErrorPatternCode> _errorPatternCodes = [];

    private Question()
    {
    }

    private Question(
        Guid id,
        string content,
        ContentLevel contentLevel,
        string explanationVi,
        QuestionSource source,
        string? externalKey,
        QuestionApprovalStatus approvalStatus,
        Guid? contributedByUserId,
        string? contributedByName,
        DateTimeOffset now,
        string? signalTag = null)
        : base(id)
    {
        Content = content;
        ContentLevel = contentLevel;
        ExplanationVi = explanationVi;
        Source = source;
        ExternalKey = externalKey;
        ApprovalStatus = approvalStatus;
        ContributedByUserId = contributedByUserId;
        ContributedByName = contributedByName;
        SignalTag = NormalizeSignalTag(signalTag);
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public string Content { get; private set; } = string.Empty;

    public string? SignalTag { get; private set; }

    public ContentLevel ContentLevel { get; private set; }

    public string ExplanationVi { get; private set; } = string.Empty;

    public QuestionSource Source { get; private set; }

    public string? ExternalKey { get; private set; }

    public QuestionApprovalStatus ApprovalStatus { get; private set; } = QuestionApprovalStatus.Approved;

    public Guid? ContributedByUserId { get; private set; }

    public string? ContributedByName { get; private set; }

    public Guid? ReviewedByUserId { get; private set; }

    public DateTimeOffset? ReviewedAtUtc { get; private set; }

    public string? RejectionReason { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<AnswerOption> AnswerOptions => _answerOptions.AsReadOnly();

    public IReadOnlyCollection<ErrorPatternCode> ErrorPatternCodes => _errorPatternCodes.AsReadOnly();

    public static Question Create(
        Guid id,
        string content,
        ContentLevel contentLevel,
        string explanationVi,
        QuestionSource source,
        IEnumerable<AnswerOption> answerOptions,
        IEnumerable<ErrorPatternCode> errorPatternCodes,
        DateTimeOffset now,
        string? externalKey = null,
        string? signalTag = null)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("QuestionBank.InvalidQuestionId", "Question Id cannot be empty.");
        }

        if (!Enum.IsDefined(source))
        {
            throw new DomainException("QuestionBank.InvalidSource", "Question source is invalid.");
        }

        var question = new Question(
            id,
            string.Empty,
            contentLevel,
            string.Empty,
            source,
            NormalizeExternalKey(externalKey),
            QuestionApprovalStatus.Approved,
            contributedByUserId: null,
            contributedByName: null,
            now,
            signalTag);

        question.ApplyValidatedContent(content, contentLevel, explanationVi, answerOptions, errorPatternCodes, now);
        return question;
    }

    public static Question CreateContribution(
        Guid id,
        string content,
        ContentLevel contentLevel,
        string explanationVi,
        IEnumerable<AnswerOption> answerOptions,
        IEnumerable<ErrorPatternCode> errorPatternCodes,
        Guid contributedByUserId,
        string contributedByName,
        DateTimeOffset now,
        string? externalKey = null,
        string? signalTag = null)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("QuestionBank.InvalidQuestionId", "Question Id cannot be empty.");
        }

        if (contributedByUserId == Guid.Empty)
        {
            throw new DomainException("QuestionBank.InvalidContributor", "Contributor user Id cannot be empty.");
        }

        string normalizedContributorName = string.IsNullOrWhiteSpace(contributedByName)
            ? "Thành viên Errify"
            : contributedByName.Trim();

        if (normalizedContributorName.Length > 150)
        {
            normalizedContributorName = normalizedContributorName[..150];
        }

        var question = new Question(
            id,
            string.Empty,
            contentLevel,
            string.Empty,
            QuestionSource.UserContributed,
            NormalizeExternalKey(externalKey),
            QuestionApprovalStatus.PendingApproval,
            contributedByUserId,
            normalizedContributorName,
            now,
            signalTag);

        question.ApplyValidatedContent(content, contentLevel, explanationVi, answerOptions, errorPatternCodes, now);
        return question;
    }

    public void Approve(Guid reviewerUserId, DateTimeOffset now)
    {
        if (reviewerUserId == Guid.Empty)
        {
            throw new DomainException("QuestionBank.InvalidReviewer", "Reviewer user Id cannot be empty.");
        }

        ApprovalStatus = QuestionApprovalStatus.Approved;
        ReviewedByUserId = reviewerUserId;
        ReviewedAtUtc = now;
        RejectionReason = null;
        UpdatedAtUtc = now;
    }

    public void Reject(Guid reviewerUserId, string? reason, DateTimeOffset now)
    {
        if (reviewerUserId == Guid.Empty)
        {
            throw new DomainException("QuestionBank.InvalidReviewer", "Reviewer user Id cannot be empty.");
        }

        string normalizedReason = string.IsNullOrWhiteSpace(reason)
            ? "Chưa đạt tiêu chuẩn nội dung câu hỏi."
            : reason.Trim();

        if (normalizedReason.Length > 500)
        {
            normalizedReason = normalizedReason[..500];
        }

        ApprovalStatus = QuestionApprovalStatus.Rejected;
        ReviewedByUserId = reviewerUserId;
        ReviewedAtUtc = now;
        RejectionReason = normalizedReason;
        UpdatedAtUtc = now;
    }

    public void SetSignalTag(string? signalTag)
    {
        SignalTag = NormalizeSignalTag(signalTag);
    }

    public void UpdateContent(
        string content,
        ContentLevel contentLevel,
        string explanationVi,
        IEnumerable<AnswerOption> answerOptions,
        IEnumerable<ErrorPatternCode> errorPatternCodes,
        DateTimeOffset now,
        string? signalTag = null)
    {
        ApplyValidatedContent(content, contentLevel, explanationVi, answerOptions, errorPatternCodes, now);
        if (signalTag is not null)
        {
            SignalTag = NormalizeSignalTag(signalTag);
        }
    }

    private static string? NormalizeSignalTag(string? signalTag)
    {
        if (string.IsNullOrWhiteSpace(signalTag))
        {
            return null;
        }

        string trimmed = signalTag.Trim();
        if (trimmed.Length > 100)
        {
            throw new DomainException("QuestionBank.InvalidSignalTag", "SignalTag cannot exceed 100 characters.");
        }

        return trimmed;
    }

    private void ApplyValidatedContent(
        string content,
        ContentLevel contentLevel,
        string explanationVi,
        IEnumerable<AnswerOption> answerOptions,
        IEnumerable<ErrorPatternCode> errorPatternCodes,
        DateTimeOffset now)
    {
        if (!Enum.IsDefined(contentLevel))
        {
            throw new DomainException(
                "QuestionBank.InvalidContentLevel",
                $"ContentLevel '{contentLevel}' is not a valid CEFR level (A1-C2).");
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new DomainException("QuestionBank.EmptyContent", "Question content cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(explanationVi))
        {
            throw new DomainException("QuestionBank.EmptyExplanation", "Vietnamese explanation cannot be empty.");
        }

        List<AnswerOption> validatedOptions = ValidateOptions(answerOptions);
        List<ErrorPatternCode> validatedPatterns = ValidatePatterns(errorPatternCodes);

        Content = content.Trim();
        ContentLevel = contentLevel;
        ExplanationVi = explanationVi.Trim();
        UpdatedAtUtc = now;

        _answerOptions.Clear();
        _answerOptions.AddRange(validatedOptions);

        _errorPatternCodes.RemoveAll(existing => !validatedPatterns.Contains(existing));
        foreach (ErrorPatternCode pattern in validatedPatterns)
        {
            if (!_errorPatternCodes.Contains(pattern))
            {
                _errorPatternCodes.Add(pattern);
            }
        }
    }

    private static List<AnswerOption> ValidateOptions(IEnumerable<AnswerOption> answerOptions)
    {
        ArgumentNullException.ThrowIfNull(answerOptions);

        List<AnswerOption> optionList = answerOptions
            .OrderBy(static o => o.DisplayOrder)
            .ToList();

        if (optionList.Count < 2)
        {
            throw new DomainException(
                "QuestionBank.InsufficientOptions",
                "A question must have at least 2 answer options.");
        }

        if (optionList.Count(static o => o.IsCorrect) != 1)
        {
            throw new DomainException(
                "QuestionBank.InvalidCorrectOptionCount",
                "A question must have exactly 1 correct answer option.");
        }

        var seenTexts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AnswerOption option in optionList)
        {
            if (!seenTexts.Add(option.Text))
            {
                throw new DomainException(
                    "QuestionBank.DuplicateAnswerOption",
                    $"Duplicate answer option '{option.Text}' is not allowed.");
            }
        }

        return optionList;
    }

    private static List<ErrorPatternCode> ValidatePatterns(IEnumerable<ErrorPatternCode> errorPatternCodes)
    {
        ArgumentNullException.ThrowIfNull(errorPatternCodes);

        List<ErrorPatternCode> distinctPatterns = errorPatternCodes
            .Distinct()
            .ToList();

        if (distinctPatterns.Count == 0)
        {
            throw new DomainException(
                "QuestionBank.MissingErrorPattern",
                "A question must be mapped to at least 1 ErrorPatternCode.");
        }

        return distinctPatterns;
    }

    private static string? NormalizeExternalKey(string? externalKey)
    {
        if (string.IsNullOrWhiteSpace(externalKey))
        {
            return null;
        }

        return externalKey.Trim();
    }

    public bool NormalizeOptionTexts(
        Func<string, string, string> normalizeOption,
        Func<string, string, string, string> normalizeExplanation,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(normalizeOption);
        ArgumentNullException.ThrowIfNull(normalizeExplanation);

        bool changed = false;
        foreach (AnswerOption option in _answerOptions)
        {
            string original = option.Text;
            string normalized = normalizeOption(Content, original);
            if (!string.Equals(original, normalized, StringComparison.Ordinal))
            {
                option.UpdateText(normalized);
                if (option.IsCorrect)
                {
                    ExplanationVi = normalizeExplanation(ExplanationVi, original, normalized);
                }

                changed = true;
            }
        }

        if (changed)
        {
            UpdatedAtUtc = now;
        }

        return changed;
    }

    public bool UpdateExplanationVi(string newExplanationVi, DateTimeOffset now)
    {
        string trimmed = (newExplanationVi ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed) ||
            string.Equals(ExplanationVi, trimmed, StringComparison.Ordinal))
        {
            return false;
        }

        ExplanationVi = trimmed;
        UpdatedAtUtc = now;
        return true;
    }

    public bool ReplaceYetDistractorInConcessiveClause(DateTimeOffset now)
    {
        bool hasConcessiveLead =
            Content.Contains("although", StringComparison.OrdinalIgnoreCase) ||
            Content.Contains("even though", StringComparison.OrdinalIgnoreCase) ||
            Content.Contains("though", StringComparison.OrdinalIgnoreCase) ||
            Content.Contains("whereas", StringComparison.OrdinalIgnoreCase);

        if (!hasConcessiveLead)
        {
            return false;
        }

        bool changed = false;
        foreach (AnswerOption option in _answerOptions.Where(static o => !o.IsCorrect))
        {
            string trimmed = option.Text.Trim();
            string? prefixRest = null;
            if (trimmed.Equals("yet", StringComparison.OrdinalIgnoreCase))
            {
                prefixRest = string.Empty;
            }
            else if (trimmed.StartsWith("yet ", StringComparison.OrdinalIgnoreCase))
            {
                prefixRest = trimmed[4..];
            }

            if (prefixRest is null)
            {
                continue;
            }

            string replacement = string.IsNullOrEmpty(prefixRest) ? "so" : $"so {prefixRest}";
            if (_answerOptions.Any(o => o.Id != option.Id && o.Text.Equals(replacement, StringComparison.OrdinalIgnoreCase)))
            {
                replacement = string.IsNullOrEmpty(prefixRest) ? "therefore" : $"therefore {prefixRest}";
            }

            if (_answerOptions.Any(o => o.Id != option.Id && o.Text.Equals(replacement, StringComparison.OrdinalIgnoreCase)))
            {
                replacement = string.IsNullOrEmpty(prefixRest) ? "and but" : $"and but {prefixRest}";
            }

            option.UpdateText(replacement);
            changed = true;
        }

        if (changed)
        {
            const string yetNote = "Lưu ý: 'yet' đôi khi vẫn được dùng trong văn phong trang trọng để nhấn mạnh nên không nên coi là lỗi tuyệt đối.";
            if (!ExplanationVi.Contains("'yet'", StringComparison.OrdinalIgnoreCase))
            {
                ExplanationVi = $"{ExplanationVi.Trim()} {yetNote}";
            }

            UpdatedAtUtc = now;
        }

        return changed;
    }
}
