using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Errify.SharedKernel.Exceptions;

namespace Errify.ErrorAnalysis.Domain;

internal static partial class TaxonomyValidation
{
    public const string ForbiddenUnclassifiedCode = "UNCLASSIFIED";

    private static readonly Regex UpperSnakeCaseRegex = UpperSnakeCasePattern();

    public static string RequireValidCode(string code, string errorCodePrefix)
    {
        if (string.IsNullOrWhiteSpace(code) || !UpperSnakeCaseRegex.IsMatch(code))
        {
            throw new DomainException(
                $"{errorCodePrefix}.InvalidCode",
                $"Code '{code}' must follow UPPER_SNAKE_CASE.");
        }

        if (string.Equals(code, ForbiddenUnclassifiedCode, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException(
                "ErrorAnalysis.UnclassifiedPatternForbidden",
                "Code 'UNCLASSIFIED' is strictly forbidden (INV-18).");
        }

        return code;
    }

    public static string RequireNonEmptyText(string value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(
                "ErrorAnalysis.InvalidText",
                $"{fieldName} cannot be empty.");
        }

        return value.Trim();
    }

    public static Guid CreateDeterministicGuid(string key)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(key), hash);

        Span<byte> guidBytes = hash[..16];
        guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);

        return new Guid(guidBytes);
    }

    [GeneratedRegex("^[A-Z][A-Z0-9_]*$", RegexOptions.Compiled)]
    private static partial Regex UpperSnakeCasePattern();
}
