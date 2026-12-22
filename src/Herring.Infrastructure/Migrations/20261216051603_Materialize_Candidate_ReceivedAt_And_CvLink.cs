using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Herring.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Materialize_Candidate_ReceivedAt_And_CvLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "cv_link",
                table: "candidate",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "received_at",
                table: "candidate",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE candidate AS c
                SET received_at = COALESCE(
                    c.source_sent_at,
                    (
                        SELECT r.form_timestamp_parsed
                        FROM candidate_form_response AS r
                        WHERE r.candidate_id = c.id AND r.is_current
                        LIMIT 1
                    ));

                WITH cv_candidates AS (
                    SELECT
                        c.id AS candidate_id,
                        regexp_replace(
                            resp.cells ->> (
                                SELECT COALESCE(col ->> 'Ordinal', col ->> 'ordinal')::int
                                FROM form_layout AS fl,
                                     jsonb_array_elements(fl.columns) AS col
                                WHERE fl.vacancy_id = ir.vacancy_id
                                  AND COALESCE(col ->> 'Role', col ->> 'role') IN ('3', 'CvLink', 'cvlink')
                                LIMIT 1
                            ),
                            E'^[[:space:]\u00A0]+|[[:space:]\u00A0]+$',
                            '',
                            'g') AS raw_link
                    FROM candidate AS c
                    INNER JOIN intake_round AS ir ON ir.id = c.intake_round_id
                    INNER JOIN candidate_form_response AS resp
                        ON resp.candidate_id = c.id AND resp.is_current
                    WHERE c.intake_source = 'form'
                )
                UPDATE candidate AS c
                SET cv_link = cv.raw_link
                FROM cv_candidates AS cv
                WHERE c.id = cv.candidate_id
                  AND cv.raw_link IS NOT NULL
                  AND cv.raw_link ~* '^https?://[^[:space:][:cntrl:]]+$';

                WITH active_rules AS (
                    SELECT
                        srs.vacancy_id,
                        (rule_elem.rule_index - 1)::int AS rule_index,
                        COALESCE(rule_elem.rule ->> 'Ordinal', rule_elem.rule ->> 'ordinal')::int AS rule_ordinal,
                        CASE lower(COALESCE(rule_elem.rule ->> 'Operator', rule_elem.rule ->> 'operator'))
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
                        COALESCE(rule_elem.rule ->> 'Value', rule_elem.rule ->> 'value') AS rule_value,
                        fl.columns AS layout_columns,
                        fl.header_snapshot AS header_snapshot
                    FROM screening_rule_set AS srs
                    INNER JOIN form_layout AS fl ON fl.vacancy_id = srs.vacancy_id
                    CROSS JOIN LATERAL jsonb_array_elements(COALESCE(srs.rules, '[]'::jsonb))
                        WITH ORDINALITY AS rule_elem(rule, rule_index)
                ),
                formatted_rules AS (
                    SELECT
                        ar.vacancy_id,
                        ar.rule_index,
                        ar.rule_ordinal,
                        ar.rule_operator,
                        ar.rule_value,
                        CASE
                            WHEN ar.rule_operator IN ('equals', 'not-equals', 'contains')
                                THEN col_name || ' · ' || replace(ar.rule_operator, '-', ' ') || ' "' || COALESCE(ar.rule_value, '') || '"'
                            ELSE col_name || ' · ' || replace(ar.rule_operator, '-', ' ')
                        END AS rule_display
                    FROM active_rules AS ar
                    CROSS JOIN LATERAL (
                        SELECT COALESCE(
                            NULLIF(btrim((
                                SELECT COALESCE(col ->> 'Label', col ->> 'label')
                                FROM jsonb_array_elements(ar.layout_columns) AS col
                                WHERE COALESCE(col ->> 'Ordinal', col ->> 'ordinal')::int = ar.rule_ordinal
                                LIMIT 1
                            )), ''),
                            CASE
                                WHEN ar.rule_ordinal < jsonb_array_length(ar.header_snapshot) THEN
                                    CASE
                                        WHEN char_length(btrim(ar.header_snapshot ->> ar.rule_ordinal)) <= 24
                                            THEN btrim(ar.header_snapshot ->> ar.rule_ordinal)
                                        ELSE left(btrim(ar.header_snapshot ->> ar.rule_ordinal), 23) || '…'
                                    END
                                ELSE 'Column ' || (ar.rule_ordinal + 1)::text
                            END) AS col_name
                    ) AS resolved
                ),
                evaluated AS (
                    SELECT
                        c.id AS candidate_id,
                        COALESCE(
                            jsonb_agg(
                                jsonb_build_object('Index', fr.rule_index, 'Display', fr.rule_display)
                                ORDER BY fr.rule_index)
                            FILTER (WHERE
                                CASE fr.rule_operator
                                    WHEN 'equals' THEN
                                        NULLIF(cell_norm.val, '') IS NOT NULL
                                        AND lower(cell_norm.val) = lower(btrim(COALESCE(fr.rule_value, '')))
                                    WHEN 'not-equals' THEN
                                        NULLIF(cell_norm.val, '') IS NULL
                                        OR lower(cell_norm.val) <> lower(btrim(COALESCE(fr.rule_value, '')))
                                    WHEN 'is-empty' THEN
                                        NULLIF(cell_norm.val, '') IS NULL
                                    WHEN 'not-empty' THEN
                                        NULLIF(cell_norm.val, '') IS NOT NULL
                                    WHEN 'contains' THEN
                                        NULLIF(cell_norm.val, '') IS NOT NULL
                                        AND position(lower(btrim(COALESCE(fr.rule_value, ''))) in lower(cell_norm.val)) > 0
                                    ELSE FALSE
                                END),
                            '[]'::jsonb) AS verdict
                    FROM candidate AS c
                    INNER JOIN intake_round AS ir ON ir.id = c.intake_round_id AND ir.closed_at IS NULL
                    INNER JOIN candidate_form_response AS resp
                        ON resp.candidate_id = c.id AND resp.is_current
                    INNER JOIN formatted_rules AS fr ON fr.vacancy_id = ir.vacancy_id
                    CROSS JOIN LATERAL (
                        SELECT regexp_replace(
                            COALESCE(resp.cells ->> fr.rule_ordinal, ''),
                            E'^[[:space:]\u00A0]+|[[:space:]\u00A0]+$',
                            '',
                            'g') AS val
                    ) AS cell_norm
                    WHERE c.intake_source = 'form'
                    GROUP BY c.id
                )
                UPDATE candidate AS c
                SET screened_out = jsonb_array_length(e.verdict) > 0,
                    screening_verdict = CASE
                        WHEN jsonb_array_length(e.verdict) > 0 THEN e.verdict
                        ELSE NULL
                    END
                FROM evaluated AS e
                WHERE c.id = e.candidate_id;
                """);

            migrationBuilder.Sql(
                """
                CREATE INDEX candidate_round_screened_received_idx
                ON candidate (intake_round_id, screened_out, (received_at IS NULL), received_at DESC, id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS candidate_round_screened_received_idx;");

            migrationBuilder.DropColumn(
                name: "cv_link",
                table: "candidate");

            migrationBuilder.DropColumn(
                name: "received_at",
                table: "candidate");
        }
    }
}
