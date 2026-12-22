using System.Text.RegularExpressions;

namespace Herring.Domain.Candidates.FormResponses;

public static partial class CandidateFormIdentity
{
    public static string? Detect(IReadOnlyList<string> cells)
    {
        foreach (var cell in cells.Skip(1))
        {
            var normalizedEmail = NormalizeEmail(cell);
            if (normalizedEmail is not null)
            {
                return normalizedEmail;
            }
        }

        foreach (var cell in cells.Skip(1))
        {
            var normalizedPhone = NormalizePhone(cell);
            if (normalizedPhone is not null)
            {
                return normalizedPhone;
            }
        }

        return null;
    }

    public static string? NormalizePhone(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || !PhoneShapePattern().IsMatch(trimmed))
        {
            return null;
        }

        if (!HasValidParentheses(trimmed))
        {
            return null;
        }

        if (YearSpanPattern().IsMatch(trimmed) ||
            DateShapePattern().IsMatch(trimmed) ||
            DotGroupedNumberPattern().IsMatch(trimmed) ||
            NumericRangePattern().IsMatch(trimmed))
        {
            return null;
        }

        var digits = new string(trimmed.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is < 8 or > 15)
        {
            return null;
        }

        if (digits.Length > 13 && !trimmed.StartsWith('+') && !trimmed.StartsWith('0'))
        {
            return null;
        }

        return digits;
    }

    public static string? NormalizeEmail(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        return normalized is not null && EmailPattern().IsMatch(normalized)
            ? normalized
            : null;
    }

    public static bool IsEmailKey(string? value) => NormalizeEmail(value) is not null;

    private static bool HasValidParentheses(string value)
    {
        var openCount = 0;
        var openIndex = -1;
        for (var index = 0; index < value.Length; index++)
        {
            var ch = value[index];
            if (ch == '(')
            {
                if (openCount > 0)
                {
                    return false;
                }

                openCount++;
                openIndex = index;
            }
            else if (ch == ')')
            {
                if (openIndex < 0)
                {
                    return false;
                }

                var hasDigit = false;
                for (var inner = openIndex + 1; inner < index; inner++)
                {
                    if (char.IsAsciiDigit(value[inner]))
                    {
                        hasDigit = true;
                        break;
                    }
                }

                if (!hasDigit)
                {
                    return false;
                }

                openIndex = -1;
            }
        }

        return openIndex < 0;
    }

    [GeneratedRegex(
        @"^[A-Za-z0-9.!$'*+/^_`{|}~-]+@[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)+$",
        RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^\+?[0-9(][0-9\s\-().]*[0-9]$", RegexOptions.CultureInvariant)]
    private static partial Regex PhoneShapePattern();

    [GeneratedRegex(@"^(?:19|20)[0-9]{2}\s*-\s*(?:19|20)[0-9]{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex YearSpanPattern();

    [GeneratedRegex(
        @"^(?:[0-9]{1,2}[-.][0-9]{1,2}[-.][0-9]{4}|[0-9]{4}[-.][0-9]{1,2}[-.][0-9]{1,2})$",
        RegexOptions.CultureInvariant)]
    private static partial Regex DateShapePattern();

    [GeneratedRegex(
        @"^[1-9][0-9]{0,2}(?:\.[0-9]{3})+(?:\s*-\s*[1-9][0-9]{0,2}(?:\.[0-9]{3})+)?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex DotGroupedNumberPattern();

    [GeneratedRegex(@"^[1-9][0-9]{5,}\s*-\s*[1-9][0-9]{5,}$", RegexOptions.CultureInvariant)]
    private static partial Regex NumericRangePattern();
}