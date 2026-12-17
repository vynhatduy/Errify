using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.QuestionBank.Domain.Entities;

public sealed class AnswerOption : Entity
{
    private AnswerOption()
    {
    }

    private AnswerOption(Guid id, string text, bool isCorrect, int displayOrder)
        : base(id)
    {
        Text = text;
        IsCorrect = isCorrect;
        DisplayOrder = displayOrder;
    }

    public string Text { get; private set; } = string.Empty;

    public bool IsCorrect { get; private set; }

    public int DisplayOrder { get; private set; }

    public static AnswerOption Create(Guid id, string text, bool isCorrect, int displayOrder)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("QuestionBank.InvalidOptionId", "AnswerOption Id cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new DomainException("QuestionBank.EmptyOptionText", "AnswerOption text cannot be empty.");
        }

        if (displayOrder < 0)
        {
            throw new DomainException("QuestionBank.InvalidOptionOrder", "AnswerOption displayOrder cannot be negative.");
        }

        return new AnswerOption(id, text.Trim(), isCorrect, displayOrder);
    }

    internal void UpdateText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new DomainException("QuestionBank.EmptyOptionText", "AnswerOption text cannot be empty.");
        }

        Text = text.Trim();
    }
}
