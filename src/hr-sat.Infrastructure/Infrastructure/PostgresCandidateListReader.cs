using System.Data;
using System.Data.Common;
using System.Text.Json;
using hr_sat.Application.Abstractions.Data;
using hr_sat.Domain.Candidates;
using hr_sat.Domain.Vacancies;
using hr_sat.Domain.Vacancies.FormLayouts;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace hr_sat.Infrastructure;

public sealed class PostgresCandidateListReader(AppDbContext dbContext)
    : ICandidateListReader
{
    public async Task<CandidateListReadResult> ReadAsync(
        CandidateListReadRequest request,
        CancellationToken cancellationToken)
    {
        var connection = dbContext.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            var pageResult = await ReadPageAsync(connection, request, cancellationToken);
            var screeningContext = !request.RoundClosed &&
                pageResult.RawRows.Any(row => row.FiredRuleIndexes.Length > 0)
                ? await ReadScreeningContextAsync(request.RoundId, cancellationToken)
                : null;
            var rows = pageResult.RawRows
                .Select(row => ToReadRow(row, request.RoundClosed, screeningContext))
                .ToArray();

            return new CandidateListReadResult(
                rows,
                pageResult.Total,
                pageResult.FilteredTotal,
                pageResult.Counts);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private async Task<ScreeningContext> ReadScreeningContextAsync(
        long roundId,
        CancellationToken cancellationToken)
    {
        var context = await (
            from round in dbContext.IntakeRounds.AsNoTracking()
            where round.Id == roundId
            join layout in dbContext.FormLayouts.AsNoTracking()
                on round.VacancyId equals layout.VacancyId into layouts
            from layout in layouts.DefaultIfEmpty()
            join ruleSet in dbContext.ScreeningRuleSets.AsNoTracking()
                on round.VacancyId equals ruleSet.VacancyId into ruleSets
            from ruleSet in ruleSets.DefaultIfEmpty()
            select new ScreeningContext(ruleSet, layout))
            .SingleOrDefaultAsync(cancellationToken);

        return context ?? new ScreeningContext(null, null);
    }

    private static async Task<RawPageResult> ReadPageAsync(
        DbConnection connection,
        CandidateListReadRequest request,
        CancellationToken cancellationToken)
    {
        var filters = BuildFilters(request);
        var scope = request.IncludeScreenedOut ? "TRUE" : "NOT screened_out";
        var direction = string.Equals(
            request.Sort,
            "oldest",
            StringComparison.OrdinalIgnoreCase)
            ? "ASC"
            : "DESC";
        var offset = (long)(Math.Max(1, request.Page) - 1) * request.PageSize;
        var sql = BuildQuery(request.RoundClosed, scope, filters, direction);

        await using var command = CreateCommand(connection, sql, request);
        AddFilterParameters(command, request);
        AddParameter(command, "page_size", NpgsqlDbType.Integer, request.PageSize);
        AddParameter(command, "page_offset", NpgsqlDbType.Bigint, offset);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var counts = new CandidateListReadCounts(0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        var total = 0;
        var filteredTotal = 0;
        var summaryRead = false;
        var rawRows = new List<RawCandidateRow>();

        while (await reader.ReadAsync(cancellationToken))
        {
            if (!summaryRead)
            {
                counts = new CandidateListReadCounts(
                    ReadCount(reader, 0),
                    ReadCount(reader, 1),
                    ReadCount(reader, 2),
                    ReadCount(reader, 3),
                    ReadCount(reader, 4),
                    ReadCount(reader, 5),
                    ReadCount(reader, 6),
                    ReadCount(reader, 7),
                    ReadCount(reader, 8),
                    ReadCount(reader, 9));
                total = ReadCount(reader, 10);
                filteredTotal = ReadCount(reader, 11);
                summaryRead = true;
            }

            if (reader.IsDBNull(12))
            {
                continue;
            }

            var firedRuleIndexes = request.RoundClosed
                ? []
                : reader.GetFieldValue<int[]>(28);
            if (firedRuleIndexes.Length > 1)
            {
                Array.Sort(firedRuleIndexes);
            }

            rawRows.Add(new RawCandidateRow(
                reader.GetInt64(12),
                ReadNullableString(reader, 13),
                ReadNullableString(reader, 14),
                ReadNullableString(reader, 15),
                ReadNullableString(reader, 16),
                reader.GetString(17),
                reader.GetString(18),
                ReadNullableString(reader, 19),
                ReadNullableString(reader, 20),
                ReadNullableString(reader, 21),
                ReadNullableDateTimeOffset(reader, 22),
                reader.GetInt32(23),
                reader.GetString(24),
                reader.GetBoolean(25),
                Candidate.NormalizeCvLink(ReadNullableString(reader, 26)),
                reader.GetBoolean(27),
                firedRuleIndexes,
                request.RoundClosed ? reader.GetString(28) : null));
        }

        return new RawPageResult(rawRows, total, filteredTotal, counts);
    }

    private static CandidateListReadRow ToReadRow(
        RawCandidateRow row,
        bool roundClosed,
        ScreeningContext? screeningContext)
    {
        IReadOnlyList<ScreeningRuleMatch> firedRules = roundClosed
            ? JsonSerializer.Deserialize<ScreeningRuleMatch[]>(row.FrozenVerdictJson ?? "[]") ?? []
            : row.FiredRuleIndexes.Length == 0 ||
              screeningContext?.RuleSet is null ||
              screeningContext.Layout is null
                ? []
                : screeningContext.RuleSet.FormatDisplay(row.FiredRuleIndexes, screeningContext.Layout);

        return new CandidateListReadRow(
            row.Id,
            row.FullName,
            row.ContactEmail,
            row.ContactPhone,
            row.Notes,
            row.ReviewStatus,
            row.HireOutcome,
            row.SourceSenderName,
            row.SourceSenderEmail,
            row.SourceSubject,
            row.ReceivedAt,
            row.CvDocumentCount,
            row.IntakeSource,
            row.IsResubmitted,
            row.CvLink,
            row.ScreenedOut,
            firedRules);
    }

    private static DbCommand CreateCommand(
        DbConnection connection,
        string sql,
        CandidateListReadRequest request)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "round_id", NpgsqlDbType.Bigint, request.RoundId);
        return command;
    }

    private static void AddFilterParameters(
        DbCommand command,
        CandidateListReadRequest request)
    {
        var status = Normalize(request.Status);
        if (status is not null && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
        {
            AddParameter(command, "status", NpgsqlDbType.Text, status);
        }

        var outcome = Normalize(request.Outcome);
        if (outcome is not null && !string.Equals(outcome, "any", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(outcome, "undecided", StringComparison.OrdinalIgnoreCase))
        {
            AddParameter(command, "outcome", NpgsqlDbType.Text, outcome);
        }

        var query = Normalize(request.Query);
        if (query is not null)
        {
            AddParameter(command, "query", NpgsqlDbType.Text, query);
        }
    }

    private static string BuildFilters(CandidateListReadRequest request)
    {
        var status = Normalize(request.Status);
        var statusFilter = status is null ||
            string.Equals(status, "all", StringComparison.OrdinalIgnoreCase)
            ? "TRUE"
            : "lower(review_status) = lower(@status)";

        var outcome = Normalize(request.Outcome);
        var outcomeFilter = outcome is null ||
            string.Equals(outcome, "any", StringComparison.OrdinalIgnoreCase)
            ? "TRUE"
            : string.Equals(outcome, "undecided", StringComparison.OrdinalIgnoreCase)
                ? "review_status = 'shortlisted' AND hire_outcome = 'none'"
                : "review_status = 'shortlisted' AND lower(hire_outcome) = lower(@outcome)";

        var query = Normalize(request.Query);
        var queryFilter = query is null
            ? "TRUE"
            : "position(lower(@query) in lower(coalesce(full_name, ''))) > 0 OR " +
              "position(lower(@query) in lower(coalesce(contact_email, ''))) > 0 OR " +
              "position(lower(@query) in lower(coalesce(contact_phone, ''))) > 0 OR " +
              "position(lower(@query) in lower(coalesce(source_sender_name, ''))) > 0 OR " +
              "position(lower(@query) in lower(coalesce(source_sender_email, ''))) > 0 OR " +
              "position(lower(@query) in lower(coalesce(source_subject, ''))) > 0";

        return $"({statusFilter}) AND ({outcomeFilter}) AND ({queryFilter})";
    }

    private static string? ReadNullableString(DbDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static DateTimeOffset? ReadNullableDateTimeOffset(
        DbDataReader reader,
        int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        return reader.GetValue(ordinal) switch
        {
            DateTimeOffset value => value,
            DateTime value => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)),
            _ => throw new InvalidOperationException("The candidate source date has an invalid database type.")
        };
    }

    private static string BuildQuery(
        bool roundClosed,
        string scope,
        string filters,
        string direction)
    {
        var cell = "current_response.cells ->> rr.rule_ordinal";
        var trimmedCell = $"btrim({cell})";
        var nonEmptyCell = $"NULLIF({trimmedCell}, '')";
        var normalizedCell = $"lower({trimmedCell})";
        var matchesRule = $"""
            CASE rr.rule_operator
                WHEN 'equals' THEN
                    {nonEmptyCell} IS NOT NULL AND {normalizedCell} = rr.rule_value
                WHEN 'not-equals' THEN
                    {nonEmptyCell} IS NULL OR {normalizedCell} <> rr.rule_value
                WHEN 'is-empty' THEN
                    {nonEmptyCell} IS NULL
                WHEN 'not-empty' THEN
                    {nonEmptyCell} IS NOT NULL
                WHEN 'contains' THEN
                    {nonEmptyCell} IS NOT NULL AND position(rr.rule_value in {normalizedCell}) > 0
                ELSE FALSE
            END
            """;

        var roundRulesCte = roundClosed
            ? string.Empty
            : """
                round_rules AS MATERIALIZED (
                    SELECT
                        (screening_rule.rule_index - 1)::int AS rule_index,
                        (COALESCE(
                            screening_rule.rule ->> 'Ordinal',
                            screening_rule.rule ->> 'ordinal'))::int AS rule_ordinal,
                        CASE lower(COALESCE(
                            screening_rule.rule ->> 'Operator',
                            screening_rule.rule ->> 'operator'))
                            WHEN '0' THEN 'equals'
                            WHEN 'equals' THEN 'equals'
                            WHEN '1' THEN 'not-equals'
                            WHEN 'notequals' THEN 'not-equals'
                            WHEN 'not-equals' THEN 'not-equals'
                            WHEN '2' THEN 'is-empty'
                            WHEN 'isempty' THEN 'is-empty'
                            WHEN 'is-empty' THEN 'is-empty'
                            WHEN '3' THEN 'not-empty'
                            WHEN 'notempty' THEN 'not-empty'
                            WHEN 'not-empty' THEN 'not-empty'
                            WHEN '4' THEN 'contains'
                            WHEN 'contains' THEN 'contains'
                            ELSE ''
                        END AS rule_operator,
                        lower(btrim(COALESCE(
                            screening_rule.rule ->> 'Value',
                            screening_rule.rule ->> 'value'))) AS rule_value
                    FROM round_context AS rc,
                         jsonb_array_elements(COALESCE(rc.rules, '[]'::jsonb))
                             WITH ORDINALITY AS screening_rule(rule, rule_index)
                ),
                """;
        var activeScreeningJoin = roundClosed
            ? string.Empty
            : $"""
                LEFT JOIN LATERAL (
                    SELECT COALESCE(
                        array_agg(rr.rule_index) FILTER (WHERE {matchesRule}),
                        ARRAY[]::int[]) AS fired_rule_indexes
                    FROM round_rules AS rr
                ) AS screening
                    ON c.intake_source = 'form'
                    AND current_response.id IS NOT NULL
                """;
        var candidateScreeningProjection = roundClosed
            ? "c.screened_out"
            : """
                COALESCE(cardinality(screening.fired_rule_indexes), 0) > 0 AS screened_out,
                COALESCE(screening.fired_rule_indexes, ARRAY[]::int[]) AS fired_rules
                """;
        var pagedScreeningProjection = roundClosed
            ? "cr.screened_out"
            : """
                cr.screened_out,
                cr.fired_rules
                """;
        var outerFiredRulesProjection = roundClosed
            ? """
                CASE
                    WHEN p.id IS NULL THEN NULL
                    WHEN p.screened_out
                        THEN COALESCE(c_detail.screening_verdict, '[]'::jsonb)::text
                    ELSE '[]'
                END AS fired_rules
                """
            : "p.fired_rules";

        return $"""
            WITH round_context AS MATERIALIZED (
                SELECT
                    r.vacancy_id,
                    (
                        SELECT (COALESCE(
                            layout_column.column_value ->> 'Ordinal',
                            layout_column.column_value ->> 'ordinal'))::int
                        FROM form_layout AS layout,
                             jsonb_array_elements(layout.columns)
                                 AS layout_column(column_value)
                        WHERE layout.vacancy_id = r.vacancy_id
                          AND COALESCE(
                              layout_column.column_value ->> 'Role',
                              layout_column.column_value ->> 'role') IN ('3', 'CvLink', 'cvlink')
                        LIMIT 1
                    ) AS cv_link_ordinal,
                    (
                        SELECT rule_set.rules
                        FROM screening_rule_set AS rule_set
                        WHERE rule_set.vacancy_id = r.vacancy_id
                        LIMIT 1
                    ) AS rules
                FROM intake_round AS r
                WHERE r.id = @round_id
            ),
            {roundRulesCte}
            candidate_rows AS MATERIALIZED (
                SELECT
                    c.id,
                    c.full_name,
                    c.contact_email,
                    c.contact_phone,
                    c.review_status,
                    c.hire_outcome,
                    c.source_sender_name,
                    c.source_sender_email,
                    c.source_subject,
                    COALESCE(c.source_sent_at, current_response.form_timestamp_parsed)
                        AS received_at,
                    c.intake_source,
                    c.is_resubmitted,
                    current_response.id AS current_response_id,
                    {candidateScreeningProjection}
                FROM candidate AS c
                LEFT JOIN candidate_form_response AS current_response
                    ON current_response.candidate_id = c.id
                    AND current_response.is_current
                {activeScreeningJoin}
                WHERE c.intake_round_id = @round_id
            ),
            summary AS (
                SELECT
                    COUNT(*) FILTER (WHERE NOT screened_out AND review_status = 'new') AS count_new,
                    COUNT(*) FILTER (WHERE NOT screened_out AND review_status = 'flagged') AS count_flagged,
                    COUNT(*) FILTER (WHERE NOT screened_out AND review_status = 'shortlisted') AS count_shortlisted,
                    COUNT(*) FILTER (WHERE NOT screened_out AND review_status = 'rejected') AS count_rejected,
                    COUNT(*) FILTER (WHERE NOT screened_out) AS count_all,
                    COUNT(*) FILTER (WHERE NOT screened_out AND review_status = 'shortlisted' AND hire_outcome = 'none') AS count_undecided,
                    COUNT(*) FILTER (WHERE NOT screened_out AND review_status = 'shortlisted' AND hire_outcome = 'hired') AS count_hired,
                    COUNT(*) FILTER (WHERE NOT screened_out AND review_status = 'shortlisted' AND hire_outcome = 'runaway') AS count_runaway,
                    COUNT(*) FILTER (WHERE NOT screened_out AND review_status = 'shortlisted' AND hire_outcome = 'declined') AS count_declined,
                    COUNT(*) FILTER (WHERE screened_out) AS count_screened_out,
                    COUNT(*) FILTER (WHERE {scope}) AS total_in_scope,
                    COUNT(*) FILTER (WHERE {scope} AND {filters}) AS filtered_total
                FROM candidate_rows
            ),
            paged AS (
                SELECT
                    cr.id,
                    cr.full_name,
                    cr.contact_email,
                    cr.contact_phone,
                    cr.review_status,
                    cr.hire_outcome,
                    cr.source_sender_name,
                    cr.source_sender_email,
                    cr.source_subject,
                    cr.received_at,
                    cr.intake_source,
                    cr.is_resubmitted,
                    cr.current_response_id,
                    {pagedScreeningProjection}
                FROM candidate_rows AS cr
                WHERE {scope} AND {filters}
                ORDER BY
                    CASE WHEN cr.received_at IS NULL THEN 1 ELSE 0 END,
                    cr.received_at {direction},
                    cr.id
                LIMIT @page_size OFFSET @page_offset
            )
            SELECT
                s.count_new,
                s.count_flagged,
                s.count_shortlisted,
                s.count_rejected,
                s.count_all,
                s.count_undecided,
                s.count_hired,
                s.count_runaway,
                s.count_declined,
                s.count_screened_out,
                s.total_in_scope,
                s.filtered_total,
                p.id,
                p.full_name,
                p.contact_email,
                p.contact_phone,
                c_detail.notes,
                p.review_status,
                p.hire_outcome,
                p.source_sender_name,
                p.source_sender_email,
                p.source_subject,
                p.received_at,
                CASE
                    WHEN p.id IS NULL THEN NULL
                    ELSE (
                        SELECT COUNT(*)::int
                        FROM cv_document AS cv_document
                        WHERE cv_document.candidate_id = p.id
                    )
                END AS cv_document_count,
                p.intake_source,
                p.is_resubmitted,
                CASE
                    WHEN p.id IS NOT NULL
                        AND p.intake_source = 'form'
                        AND p.current_response_id IS NOT NULL
                        AND rc.cv_link_ordinal IS NOT NULL
                        THEN NULLIF(btrim(resp.cells ->> rc.cv_link_ordinal), '')
                    ELSE NULL
                END AS cv_link,
                p.screened_out,
                {outerFiredRulesProjection}
            FROM summary AS s
            LEFT JOIN round_context AS rc ON TRUE
            LEFT JOIN paged AS p ON TRUE
            LEFT JOIN candidate AS c_detail ON c_detail.id = p.id
            LEFT JOIN candidate_form_response AS resp ON resp.id = p.current_response_id
            ORDER BY
                CASE WHEN p.received_at IS NULL THEN 1 ELSE 0 END,
                p.received_at {direction},
                p.id;
            """;
    }

    private sealed record ScreeningContext(
        ScreeningRuleSet? RuleSet,
        FormLayout? Layout);

    private sealed record RawPageResult(
        IReadOnlyList<RawCandidateRow> RawRows,
        int Total,
        int FilteredTotal,
        CandidateListReadCounts Counts);

    private sealed record RawCandidateRow(
        long Id,
        string? FullName,
        string? ContactEmail,
        string? ContactPhone,
        string? Notes,
        string ReviewStatus,
        string HireOutcome,
        string? SourceSenderName,
        string? SourceSenderEmail,
        string? SourceSubject,
        DateTimeOffset? ReceivedAt,
        int CvDocumentCount,
        string IntakeSource,
        bool IsResubmitted,
        string? CvLink,
        bool ScreenedOut,
        int[] FiredRuleIndexes,
        string? FrozenVerdictJson);

    private static int ReadCount(DbDataReader reader, int ordinal) =>
        checked((int)reader.GetInt64(ordinal));

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void AddParameter(
        DbCommand command,
        string name,
        NpgsqlDbType type,
        object value)
    {
        command.Parameters.Add(new NpgsqlParameter(name, type)
        {
            Value = value
        });
    }
}