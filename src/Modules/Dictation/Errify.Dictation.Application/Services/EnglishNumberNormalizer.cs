using System.Globalization;
using System.Text.RegularExpressions;

namespace Errify.Dictation.Application.Services;

/// <summary>
/// Normalizes spoken English numbers and numeric digits into canonical tokens so that
/// equivalent answers such as "204" and "two hundred four" match fairly during dictation scoring.
/// </summary>
public static partial class EnglishNumberNormalizer
{
    private static readonly Dictionary<string, long> Units = new(StringComparer.Ordinal)
    {
        ["zero"] = 0,
        ["one"] = 1,
        ["two"] = 2,
        ["three"] = 3,
        ["four"] = 4,
        ["five"] = 5,
        ["six"] = 6,
        ["seven"] = 7,
        ["eight"] = 8,
        ["nine"] = 9,
        ["ten"] = 10,
        ["eleven"] = 11,
        ["twelve"] = 12,
        ["thirteen"] = 13,
        ["fourteen"] = 14,
        ["fifteen"] = 15,
        ["sixteen"] = 16,
        ["seventeen"] = 17,
        ["eighteen"] = 18,
        ["nineteen"] = 19
    };

    private static readonly Dictionary<string, long> Tens = new(StringComparer.Ordinal)
    {
        ["twenty"] = 20,
        ["thirty"] = 30,
        ["forty"] = 40,
        ["fifty"] = 50,
        ["sixty"] = 60,
        ["seventy"] = 70,
        ["eighty"] = 80,
        ["ninety"] = 90
    };

    private static readonly Dictionary<string, long> OrdinalUnits = new(StringComparer.Ordinal)
    {
        ["zeroth"] = 0,
        ["first"] = 1,
        ["second"] = 2,
        ["third"] = 3,
        ["fourth"] = 4,
        ["fifth"] = 5,
        ["sixth"] = 6,
        ["seventh"] = 7,
        ["eighth"] = 8,
        ["ninth"] = 9,
        ["tenth"] = 10,
        ["eleventh"] = 11,
        ["twelfth"] = 12,
        ["thirteenth"] = 13,
        ["fourteenth"] = 14,
        ["fifteenth"] = 15,
        ["sixteenth"] = 16,
        ["seventeenth"] = 17,
        ["eighteenth"] = 18,
        ["nineteenth"] = 19
    };

    private static readonly Dictionary<string, long> OrdinalTens = new(StringComparer.Ordinal)
    {
        ["twentieth"] = 20,
        ["thirtieth"] = 30,
        ["fortieth"] = 40,
        ["fiftieth"] = 50,
        ["sixtieth"] = 60,
        ["seventieth"] = 70,
        ["eightieth"] = 80,
        ["ninetieth"] = 90
    };

    private static readonly Dictionary<string, long> Scales = new(StringComparer.Ordinal)
    {
        ["hundred"] = 100,
        ["thousand"] = 1_000,
        ["million"] = 1_000_000
    };

    private static readonly Dictionary<string, long> OrdinalScales = new(StringComparer.Ordinal)
    {
        ["hundredth"] = 100,
        ["thousandth"] = 1_000,
        ["millionth"] = 1_000_000
    };

    public readonly record struct NormalizedToken(string Display, string Normalized);

    public static List<NormalizedToken> NormalizeTokens(IReadOnlyList<NormalizedToken> rawTokens)
    {
        if (rawTokens.Count == 0)
        {
            return [];
        }

        List<NormalizedToken> result = new(rawTokens.Count);
        int i = 0;

        while (i < rawTokens.Count)
        {
            // 1. Numeric token with optional thousands separators, decimals, or ordinal suffix.
            if (TryNormalizeNumericLiteral(rawTokens[i].Normalized, out string canonicalNumeric))
            {
                result.Add(new NormalizedToken(rawTokens[i].Display, canonicalNumeric));
                i++;
                continue;
            }

            // 2. Spoken room/year/code number patterns such as "two oh four" -> "204", "nineteen ninety-eight" -> "1998".
            if (TryConsumePairedNumber(rawTokens, i, out string pairedCanonical, out int pairedCount))
            {
                string display = JoinDisplays(rawTokens, i, pairedCount);
                result.Add(new NormalizedToken(display, pairedCanonical));
                i += pairedCount;
                continue;
            }

            // 3. General English cardinal/ordinal/decimal phrase ("two hundred four", "twenty-first", "three point five").
            if (TryConsumeSpokenNumber(rawTokens, i, out string spokenCanonical, out int consumedCount))
            {
                string display = JoinDisplays(rawTokens, i, consumedCount);
                result.Add(new NormalizedToken(display, spokenCanonical));
                i += consumedCount;
                continue;
            }

            result.Add(rawTokens[i]);
            i++;
        }

        return result;
    }

    private static bool TryNormalizeNumericLiteral(string normalized, out string canonical)
    {
        canonical = string.Empty;

        // Ordinal digits like "1st", "2nd", "3rd", "21st"
        Match ordMatch = NumericOrdinalRegex().Match(normalized);
        if (ordMatch.Success && long.TryParse(ordMatch.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out long ordVal))
        {
            canonical = FormatOrdinal(ordVal);
            return true;
        }

        // Cardinal / decimal digits like "204", "1,200", "3.50"
        if (NumericLiteralRegex().IsMatch(normalized))
        {
            string stripped = normalized.Replace(",", string.Empty, StringComparison.Ordinal);
            if (stripped.Contains('.', StringComparison.Ordinal))
            {
                if (decimal.TryParse(stripped, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal decVal))
                {
                    canonical = decVal.ToString("0.############################", CultureInfo.InvariantCulture);
                    return true;
                }
            }
            else if (long.TryParse(stripped, NumberStyles.None, CultureInfo.InvariantCulture, out long intVal))
            {
                canonical = intVal.ToString(CultureInfo.InvariantCulture);
                return true;
            }
        }

        return false;
    }

    private static bool TryConsumePairedNumber(
        IReadOnlyList<NormalizedToken> tokens,
        int startIndex,
        out string canonical,
        out int consumedCount)
    {
        canonical = string.Empty;
        consumedCount = 0;

        // Pattern A: "<1..9> oh <1..9>" e.g. "two oh four" -> "204"
        if (startIndex + 2 < tokens.Count
            && string.Equals(tokens[startIndex + 1].Normalized, "oh", StringComparison.Ordinal)
            && Units.TryGetValue(tokens[startIndex].Normalized, out long firstDigit) && firstDigit is >= 1 and <= 9
            && Units.TryGetValue(tokens[startIndex + 2].Normalized, out long lastDigit) && lastDigit is >= 0 and <= 9)
        {
            canonical = ((firstDigit * 100) + lastDigit).ToString(CultureInfo.InvariantCulture);
            consumedCount = 3;
            return true;
        }

        // Pattern B: Year/room pair like "nineteen ninety-eight" / "twenty twenty four" -> "1998" / "2024"
        if (TryParseSmallTwoDigit(tokens, startIndex, out long highPair, out int highLen)
            && highPair is >= 11 and <= 29
            && startIndex + highLen < tokens.Count
            && !IsScaleWord(tokens[startIndex + highLen].Normalized))
        {
            int nextIdx = startIndex + highLen;

            // "twenty oh four" -> "2004"
            if (nextIdx + 1 < tokens.Count
                && string.Equals(tokens[nextIdx].Normalized, "oh", StringComparison.Ordinal)
                && Units.TryGetValue(tokens[nextIdx + 1].Normalized, out long singleDigit) && singleDigit is >= 1 and <= 9)
            {
                canonical = ((highPair * 100) + singleDigit).ToString(CultureInfo.InvariantCulture);
                consumedCount = highLen + 2;
                return true;
            }

            if (TryParseSmallTwoDigit(tokens, nextIdx, out long lowPair, out int lowLen) && lowPair is >= 10 and <= 99)
            {
                int afterLow = nextIdx + lowLen;
                if (afterLow >= tokens.Count || !IsScaleWord(tokens[afterLow].Normalized))
                {
                    canonical = ((highPair * 100) + lowPair).ToString(CultureInfo.InvariantCulture);
                    consumedCount = highLen + lowLen;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryParseSmallTwoDigit(
        IReadOnlyList<NormalizedToken> tokens,
        int index,
        out long value,
        out int consumed)
    {
        value = 0;
        consumed = 0;
        if (index >= tokens.Count)
        {
            return false;
        }

        string tok = tokens[index].Normalized;
        if (TryParseHyphenatedNumber(tok, out long hyphenVal, out bool isOrdinal) && !isOrdinal && hyphenVal is >= 21 and <= 99)
        {
            value = hyphenVal;
            consumed = 1;
            return true;
        }

        if (Units.TryGetValue(tok, out long unitVal) && unitVal is >= 10 and <= 19)
        {
            value = unitVal;
            consumed = 1;
            return true;
        }

        if (Tens.TryGetValue(tok, out long tensVal))
        {
            if (index + 1 < tokens.Count && Units.TryGetValue(tokens[index + 1].Normalized, out long onesVal) && onesVal is >= 1 and <= 9)
            {
                value = tensVal + onesVal;
                consumed = 2;
                return true;
            }

            value = tensVal;
            consumed = 1;
            return true;
        }

        return false;
    }

    private static bool TryConsumeSpokenNumber(
        IReadOnlyList<NormalizedToken> tokens,
        int startIndex,
        out string canonical,
        out int consumedCount)
    {
        canonical = string.Empty;
        consumedCount = 0;

        int i = startIndex;

        // "a hundred" / "a thousand" / "a million" only when "a" is immediately followed by a scale word.
        if (string.Equals(tokens[i].Normalized, "a", StringComparison.Ordinal))
        {
            if (i + 1 >= tokens.Count || !IsScaleWord(tokens[i + 1].Normalized))
            {
                return false;
            }
        }
        else if (!CanStartNumber(tokens[i].Normalized))
        {
            return false;
        }

        long total = 0;
        long current = 0;
        bool hasAnyValue = false;
        bool isOrdinal = false;
        int lastValidEnd = startIndex;

        while (i < tokens.Count)
        {
            string word = tokens[i].Normalized;

            if (string.Equals(word, "and", StringComparison.Ordinal))
            {
                // Allow "and" only inside a number phrase (e.g. "two hundred and four") when followed by a number word.
                if (hasAnyValue && i + 1 < tokens.Count && CanContinueNumber(tokens[i + 1].Normalized))
                {
                    i++;
                    continue;
                }

                break;
            }

            if (string.Equals(word, "a", StringComparison.Ordinal))
            {
                if (i == startIndex && i + 1 < tokens.Count && IsScaleWord(tokens[i + 1].Normalized))
                {
                    current = 1;
                    hasAnyValue = true;
                    i++;
                    continue;
                }

                break;
            }

            if (TryParseHyphenatedNumber(word, out long hyphenVal, out bool hyphenOrdinal))
            {
                current += hyphenVal;
                hasAnyValue = true;
                i++;
                lastValidEnd = i;
                if (hyphenOrdinal)
                {
                    isOrdinal = true;
                    break;
                }

                continue;
            }

            if (Units.TryGetValue(word, out long unitVal))
            {
                current += unitVal;
                hasAnyValue = true;
                i++;
                lastValidEnd = i;
                continue;
            }

            if (Tens.TryGetValue(word, out long tensVal))
            {
                current += tensVal;
                hasAnyValue = true;
                i++;
                lastValidEnd = i;
                continue;
            }

            if (OrdinalUnits.TryGetValue(word, out long ordUnit))
            {
                current += ordUnit;
                hasAnyValue = true;
                isOrdinal = true;
                i++;
                lastValidEnd = i;
                break;
            }

            if (OrdinalTens.TryGetValue(word, out long ordTens))
            {
                current += ordTens;
                hasAnyValue = true;
                isOrdinal = true;
                i++;
                lastValidEnd = i;
                break;
            }

            if (Scales.TryGetValue(word, out long scaleVal))
            {
                if (current == 0)
                {
                    current = 1;
                }

                if (scaleVal == 100)
                {
                    current *= 100;
                }
                else
                {
                    total += current * scaleVal;
                    current = 0;
                }

                hasAnyValue = true;
                i++;
                lastValidEnd = i;
                continue;
            }

            if (OrdinalScales.TryGetValue(word, out long ordScale))
            {
                if (current == 0)
                {
                    current = 1;
                }

                if (ordScale == 100)
                {
                    current *= 100;
                }
                else
                {
                    total += current * ordScale;
                    current = 0;
                }

                hasAnyValue = true;
                isOrdinal = true;
                i++;
                lastValidEnd = i;
                break;
            }

            break;
        }

        if (!hasAnyValue || lastValidEnd == startIndex)
        {
            return false;
        }

        long integerValue = total + current;
        consumedCount = lastValidEnd - startIndex;

        // Check decimal tail: "point five", "point two five"
        if (!isOrdinal
            && lastValidEnd + 1 < tokens.Count
            && string.Equals(tokens[lastValidEnd].Normalized, "point", StringComparison.Ordinal))
        {
            int decIdx = lastValidEnd + 1;
            List<char> fracDigits = [];
            while (decIdx < tokens.Count)
            {
                string dWord = tokens[decIdx].Normalized;
                if (Units.TryGetValue(dWord, out long dVal) && dVal is >= 0 and <= 9)
                {
                    fracDigits.Add((char)('0' + dVal));
                    decIdx++;
                }
                else if (string.Equals(dWord, "oh", StringComparison.Ordinal))
                {
                    fracDigits.Add('0');
                    decIdx++;
                }
                else
                {
                    break;
                }
            }

            if (fracDigits.Count > 0)
            {
                string decimalStr = $"{integerValue.ToString(CultureInfo.InvariantCulture)}.{new string(fracDigits.ToArray())}";
                if (decimal.TryParse(decimalStr, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal decVal))
                {
                    canonical = decVal.ToString("0.############################", CultureInfo.InvariantCulture);
                    consumedCount = decIdx - startIndex;
                    return true;
                }
            }
        }

        canonical = isOrdinal
            ? FormatOrdinal(integerValue)
            : integerValue.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    private static bool TryParseHyphenatedNumber(string word, out long value, out bool isOrdinal)
    {
        value = 0;
        isOrdinal = false;

        int dashIdx = word.IndexOf('-', StringComparison.Ordinal);
        if (dashIdx <= 0 || dashIdx >= word.Length - 1)
        {
            return false;
        }

        string left = word[..dashIdx];
        string right = word[(dashIdx + 1)..];
        if (!Tens.TryGetValue(left, out long tensVal))
        {
            return false;
        }

        if (Units.TryGetValue(right, out long unitVal) && unitVal is >= 1 and <= 9)
        {
            value = tensVal + unitVal;
            return true;
        }

        if (OrdinalUnits.TryGetValue(right, out long ordVal) && ordVal is >= 1 and <= 9)
        {
            value = tensVal + ordVal;
            isOrdinal = true;
            return true;
        }

        return false;
    }

    private static bool CanStartNumber(string word) =>
        Units.ContainsKey(word)
        || Tens.ContainsKey(word)
        || OrdinalUnits.ContainsKey(word)
        || OrdinalTens.ContainsKey(word)
        || Scales.ContainsKey(word)
        || OrdinalScales.ContainsKey(word)
        || TryParseHyphenatedNumber(word, out _, out _);

    private static bool CanContinueNumber(string word) => CanStartNumber(word);

    private static bool IsScaleWord(string word) =>
        Scales.ContainsKey(word) || OrdinalScales.ContainsKey(word);

    private static string FormatOrdinal(long value)
    {
        long mod100 = Math.Abs(value) % 100;
        string suffix = mod100 is 11 or 12 or 13
            ? "th"
            : (Math.Abs(value) % 10) switch
            {
                1 => "st",
                2 => "nd",
                3 => "rd",
                _ => "th"
            };

        return $"{value.ToString(CultureInfo.InvariantCulture)}{suffix}";
    }

    private static string JoinDisplays(IReadOnlyList<NormalizedToken> tokens, int start, int count)
    {
        if (count == 1)
        {
            return tokens[start].Display;
        }

        return string.Join(' ', tokens.Skip(start).Take(count).Select(t => t.Display));
    }

    [GeneratedRegex(@"^\d{1,3}(?:,\d{3})*(?:\.\d+)?$|^\d+(?:\.\d+)?$", RegexOptions.Compiled)]
    private static partial Regex NumericLiteralRegex();

    [GeneratedRegex(@"^(\d+)(?:st|nd|rd|th)$", RegexOptions.Compiled)]
    private static partial Regex NumericOrdinalRegex();
}
