using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CsvHelper;
using CsvHelper.Configuration;
using Herring.Domain.Candidates.FormResponses;

namespace Herring.Application.Features.Candidates.ImportForm;

internal static partial class FormCsvParser
{
    private const DateTimeStyles UtcStyles =
        DateTimeStyles.AllowWhiteSpaces |
        DateTimeStyles.AssumeUniversal |
        DateTimeStyles.AdjustToUniversal;

    private static readonly string[] DayFirstFormats =
    [
        "d/M/yyyy H:mm:ss",
        "d/M/yyyy H:mm",
        "d/M/yyyy H:mm:ss.FFFFFFF",
        "d/M/yyyy H:mm:ssK",
        "d/M/yyyy H:mm:ss K",
        "d/M/yyyy H:mm:ss.FFFFFFFK",
        "d/M/yyyy H:mm:ss zzz",
        "d/M/yyyy H:mm:sszzz",
        "d/M/yyyy h:mm:ss tt",
        "d/M/yyyy h:mm tt",
        "d/M/yyyy"
    ];

    private static readonly string[] MonthFirstFormats =
    [
        "M/d/yyyy H:mm:ss",
        "M/d/yyyy H:mm",
        "M/d/yyyy H:mm:ss.FFFFFFF",
        "M/d/yyyy H:mm:ssK",
        "M/d/yyyy H:mm:ss K",
        "M/d/yyyy H:mm:ss.FFFFFFFK",
        "M/d/yyyy H:mm:ss zzz",
        "M/d/yyyy H:mm:sszzz",
        "M/d/yyyy h:mm:ss tt",
        "M/d/yyyy h:mm tt",
        "M/d/yyyy"
    ];

    public static async Task<ParsedFormCsv> ParseAsync(
        Stream content,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(
            content,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: true,
            bufferSize: 4096,
            leaveOpen: true);
        using var parser = new CsvParser(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = false,
            IgnoreBlankLines = true,
            TrimOptions = TrimOptions.None,
            BadDataFound = context => throw new FormCsvParseException(
                $"CSV row {context.Context?.Parser?.Row ?? 1} contains malformed data."),
            MissingFieldFound = null,
            HeaderValidated = null,
            DetectColumnCountChanges = false
        });

        string[]? header;
        try
        {
            header = await parser.ReadAsync()
                ? parser.Record ?? Array.Empty<string>()
                : null;
        }
        catch (FormCsvParseException)
        {
            throw;
        }
        catch (Exception exception) when (exception is CsvHelperException or DecoderFallbackException)
        {
            throw new FormCsvParseException("CSV row 1 contains malformed data.", exception);
        }

        if (header is null || header.Length == 0)
        {
            throw new FormCsvParseException("The CSV must contain a header row.");
        }

        EnsureNoNulCharacters(header, rowPosition: 1);
        if (header.Length < 2)
        {
            throw new FormCsvParseException(
                "The CSV must contain at least 2 comma-separated columns. If exported from Excel, save as a comma-separated Google Forms CSV.");
        }

        var rawRows = new List<(int RowPosition, string[] Cells)>();
        var rowPosition = 1;
        try
        {
            while (await parser.ReadAsync())
            {
                cancellationToken.ThrowIfCancellationRequested();
                rowPosition++;
                var cells = parser.Record ?? Array.Empty<string>();
                EnsureNoNulCharacters(cells, rowPosition);
                if (cells.Length != header.Length)
                {
                    throw new FormCsvParseException(
                        $"CSV row {rowPosition} has {cells.Length} cells; expected {header.Length}.");
                }

                rawRows.Add((rowPosition, cells));
            }
        }
        catch (FormCsvParseException)
        {
            throw;
        }
        catch (Exception exception) when (exception is CsvHelperException or DecoderFallbackException)
        {
            throw new FormCsvParseException(
                $"CSV row {rowPosition} contains malformed data.",
                exception);
        }

        if (rawRows.Count == 0)
        {
            throw new FormCsvParseException("The CSV must contain at least one data row.");
        }

        var dateOrder = DetectDateOrder(rawRows);
        var rows = rawRows
            .Select(row => new ParsedFormRow(
                row.RowPosition,
                row.Cells,
                row.Cells[0],
                ParseTimestamp(row.Cells[0], dateOrder),
                CandidateFormIdentity.Detect(row.Cells)))
            .ToList();

        return new ParsedFormCsv(header, rows);
    }

    private static void EnsureNoNulCharacters(string[] cells, int rowPosition)
    {
        foreach (var cell in cells)
        {
            if (cell.Contains('\0'))
            {
                throw new FormCsvParseException(
                    $"CSV row {rowPosition} contains an unsupported NUL character.");
            }
        }
    }

    private static NumericDateOrder DetectDateOrder(
        IReadOnlyList<(int RowPosition, string[] Cells)> rawRows)
    {
        var dayFirstEvidence = 0;
        var monthFirstEvidence = 0;

        foreach (var (_, cells) in rawRows)
        {
            var match = NumericDateTimestampPattern().Match(cells[0].Trim());
            if (!match.Success)
            {
                continue;
            }

            var first = int.Parse(match.Groups["first"].Value, CultureInfo.InvariantCulture);
            var second = int.Parse(match.Groups["second"].Value, CultureInfo.InvariantCulture);
            if (first > 12 && second <= 12)
            {
                dayFirstEvidence++;
            }
            else if (second > 12 && first <= 12)
            {
                monthFirstEvidence++;
            }
        }

        // Default to dd/MM/yyyy when every row has both tokens <= 12 (Indonesian factory locale).
        return monthFirstEvidence > dayFirstEvidence
            ? NumericDateOrder.MonthFirst
            : NumericDateOrder.DayFirst;
    }

    private static DateTimeOffset? ParseTimestamp(string value, NumericDateOrder dateOrder)
    {
        var trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        var yearFirstMatch = YearFirstTimestampPattern().Match(trimmed);
        if (yearFirstMatch.Success)
        {
            var candidate = yearFirstMatch.Groups["time"].Success
                ? $"{yearFirstMatch.Groups["date"].Value} {NormalizeTime(yearFirstMatch.Groups["time"].Value)}"
                : yearFirstMatch.Groups["date"].Value;
            return DateTimeOffset.TryParse(
                candidate,
                CultureInfo.InvariantCulture,
                UtcStyles,
                out var yearFirstParsed)
                ? yearFirstParsed
                : null;
        }

        var numericMatch = NumericDateTimestampPattern().Match(trimmed);
        if (numericMatch.Success)
        {
            var normalizedDate =
                $"{numericMatch.Groups["first"].Value}/{numericMatch.Groups["second"].Value}/{numericMatch.Groups["year"].Value}";
            var normalized = numericMatch.Groups["time"].Success
                ? $"{normalizedDate} {NormalizeTime(numericMatch.Groups["time"].Value)}"
                : normalizedDate;

            var primaryFormats = dateOrder == NumericDateOrder.MonthFirst
                ? MonthFirstFormats
                : DayFirstFormats;
            if (DateTimeOffset.TryParseExact(
                    normalized,
                    primaryFormats,
                    CultureInfo.InvariantCulture,
                    UtcStyles,
                    out var exactParsed))
            {
                return exactParsed;
            }

            var secondaryFormats = dateOrder == NumericDateOrder.MonthFirst
                ? DayFirstFormats
                : MonthFirstFormats;
            return DateTimeOffset.TryParseExact(
                normalized,
                secondaryFormats,
                CultureInfo.InvariantCulture,
                UtcStyles,
                out var fallbackExactParsed)
                ? fallbackExactParsed
                : null;
        }

        return DateTimeOffset.TryParse(
            trimmed,
            CultureInfo.InvariantCulture,
            UtcStyles,
            out var parsed)
            ? parsed
            : null;
    }

    private static string NormalizeTime(string time)
    {
        var trimmed = time.Trim();
        var dotMatch = DotSeparatedTimePattern().Match(trimmed);
        if (!dotMatch.Success)
        {
            return trimmed;
        }

        var secondPart = dotMatch.Groups["second"].Success
            ? $":{dotMatch.Groups["second"].Value}"
            : string.Empty;
        var suffix = dotMatch.Groups["suffix"].Success
            ? dotMatch.Groups["suffix"].Value
            : string.Empty;
        return $"{dotMatch.Groups["hour"].Value}:{dotMatch.Groups["minute"].Value}{secondPart}{suffix}";
    }

    private enum NumericDateOrder
    {
        DayFirst,
        MonthFirst
    }

    [GeneratedRegex(
        @"^(?<date>[0-9]{4}[/-][0-9]{1,2}[/-][0-9]{1,2})(?:[Tt\s]+(?<time>.+))?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex YearFirstTimestampPattern();

    [GeneratedRegex(
        @"^(?<first>[0-9]{1,2})(?<sep>[/-])(?<second>[0-9]{1,2})\k<sep>(?<year>[0-9]{4})(?:\s+(?<time>.+))?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex NumericDateTimestampPattern();

    [GeneratedRegex(
        @"^(?<hour>[0-9]{1,2})\.(?<minute>[0-9]{2})(?:\.(?<second>[0-9]{2}))?(?<suffix>(?:\s*(?:AM|PM|am|pm))|(?:\s*(?:Z|z|[+-][0-9]{2}:?[0-9]{2})))?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex DotSeparatedTimePattern();
}

internal sealed record ParsedFormCsv(
    IReadOnlyList<string> Headers,
    IReadOnlyList<ParsedFormRow> Rows);

internal sealed record ParsedFormRow(
    int RowPosition,
    IReadOnlyList<string> Cells,
    string FormTimestampRaw,
    DateTimeOffset? FormTimestampParsed,
    string? IdentityKey);

internal sealed class FormCsvParseException : Exception
{
    public FormCsvParseException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}