using System.Text.RegularExpressions;
using Errify.SharedKernel.Exceptions;

namespace Errify.QuestionBank.Domain.ValueObjects;

public sealed partial record ErrorPatternCode
{
    public const string ForbiddenUnclassifiedCode = "UNCLASSIFIED";

    private static readonly Regex UpperSnakeCaseRegex = UpperSnakeCasePattern();

    private ErrorPatternCode()
    {
        Value = string.Empty;
    }

    private ErrorPatternCode(string value)
    {
        Value = value;
    }

    public string Value { get; private set; }

    public static ErrorPatternCode Create(string code)
    {
        string normalized = (code ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalized) || !UpperSnakeCaseRegex.IsMatch(normalized))
        {
            throw new DomainException(
                "QuestionBank.InvalidErrorPatternCode",
                $"ErrorPatternCode '{code}' must follow UPPER_SNAKE_CASE.");
        }

        if (string.Equals(normalized, ForbiddenUnclassifiedCode, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException(
                "QuestionBank.UnclassifiedPatternForbidden",
                "ErrorPatternCode 'UNCLASSIFIED' is strictly forbidden.");
        }

        return new ErrorPatternCode(normalized);
    }

    [GeneratedRegex("^[A-Z][A-Z0-9_]*$", RegexOptions.Compiled)]
    private static partial Regex UpperSnakeCasePattern();
}
