using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.Candidates.FormResponses;
using Herring.Domain.Vacancies.FormLayouts;
using Shouldly;
using Xunit;

namespace Herring.Tests.Candidates;

public sealed class CandidateDomainTests
{
    [Fact]
    public void Domain_email_only_candidate_is_valid()
    {
        var result = Candidate.Import(new CandidateImportData(
            1,
            "Candidate Applicant",
            "candidate@example.com",
            "Candidate application",
            "Please find my CV attached.",
            new DateTimeOffset(2026, 8, 20, 10, 0, 0, TimeSpan.Zero),
            "candidate.eml",
            "source-emails/candidate.eml",
            100,
            new byte[32],
            new DateTimeOffset(2026, 8, 20, 11, 0, 0, TimeSpan.Zero),
            []));

        result.IsSuccess.ShouldBeTrue();
        result.Value.CvDocuments.ShouldBeEmpty();
    }

    [Fact]
    public void Domain_candidate_details_are_trimmed_when_valid()
    {
        var candidate = CandidateTestData.CreateCandidate(1);

        var result = candidate.UpdateDetails(
            "  Candidate Applicant  ",
            "  candidate@example.com  ");

        result.IsSuccess.ShouldBeTrue();
        candidate.FullName.ShouldBe("Candidate Applicant");
        candidate.ContactEmail.ShouldBe("candidate@example.com");
    }

    [Fact]
    public void Domain_candidate_details_require_trimmed_values_within_length_limits()
    {
        var candidate = CandidateTestData.CreateCandidate(1);

        var result = candidate.UpdateDetails(
            new string('n', 301),
            new string('e', 321));

        var error = result.Error.ShouldBeOfType<ValidationError>();
        error.Errors["fullName"]
            .ShouldContain("Name must contain between 1 and 300 characters after trimming.");
        error.Errors["contactEmail"]
            .ShouldContain("Email must contain between 1 and 320 characters after trimming.");
        candidate.FullName.ShouldBeNull();
        candidate.ContactEmail.ShouldBeNull();
    }

    [Theory]
    [InlineData("applicant@example.com?bcc=evil@attacker.com&subject=Override")]
    [InlineData("applicant@example.com,evil@attacker.com")]
    [InlineData("applicant@example.com#fragment")]
    [InlineData("applicant@example.com\r\nBcc:evil@attacker.com")]
    public void Domain_email_validation_rejects_uri_and_header_injection_characters(string craftedEmail)
    {
        CandidateFormIdentity.NormalizeEmail(craftedEmail).ShouldBeNull();

        var candidate = CandidateTestData.CreateCandidate(1);
        var result = candidate.UpdateDetails("Candidate Applicant", craftedEmail);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["contactEmail"]
            .ShouldContain("Email must be a valid email address.");
        candidate.ContactEmail.ShouldBeNull();
    }

    [Fact]
    public void Domain_notes_replace_and_trim_values_and_turn_whitespace_into_null()
    {
        var candidate = CandidateTestData.CreateCandidate(1);

        candidate.UpdateNotes("  Existing note  ").IsSuccess.ShouldBeTrue();
        candidate.Notes.ShouldBe("Existing note");

        candidate.UpdateNotes(" \t ").IsSuccess.ShouldBeTrue();
        candidate.Notes.ShouldBeNull();
    }

    [Fact]
    public void Domain_notes_reject_raw_overflow_without_changing_existing_notes()
    {
        var candidate = CandidateTestData.CreateCandidate(1);
        candidate.UpdateNotes("Keep this note.").IsSuccess.ShouldBeTrue();

        var result = candidate.UpdateNotes(new string('x', 4001));

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["notes"]
            .ShouldContain("Notes must be 4000 characters or fewer.");
        candidate.Notes.ShouldBe("Keep this note.");
    }

    [Fact]
    public void Domain_review_decisions_replace_notes_and_reject_new_as_a_decision()
    {
        var candidate = CandidateTestData.CreateCandidate(1);

        candidate.ApplyReview(CandidateReviewStatus.Flagged, "  Review note  ")
            .IsSuccess.ShouldBeTrue();
        candidate.ReviewStatus.ShouldBe(CandidateReviewStatus.Flagged);
        candidate.Notes.ShouldBe("Review note");

        candidate.ApplyReview(CandidateReviewStatus.Rejected, " \t ")
            .IsSuccess.ShouldBeTrue();
        candidate.ReviewStatus.ShouldBe(CandidateReviewStatus.Rejected);
        candidate.Notes.ShouldBeNull();

        var result = candidate.ApplyReview(CandidateReviewStatus.New, null);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["reviewStatus"]
            .ShouldContain("A review decision must be shortlisted, flagged, or rejected.");
        candidate.ReviewStatus.ShouldBe(CandidateReviewStatus.Rejected);
    }

    [Fact]
    public void Domain_outcome_notes_append_trimmed_values_and_ignore_blank_notes()
    {
        var candidate = CandidateTestData.CreateCandidate(1);
        candidate.ApplyReview(CandidateReviewStatus.Shortlisted, "Existing review context.")
            .IsSuccess.ShouldBeTrue();

        candidate.SetHireOutcome(CandidateHireOutcome.Hired, "  Started on Monday.  ")
            .IsSuccess.ShouldBeTrue();
        candidate.HireOutcome.ShouldBe(CandidateHireOutcome.Hired);
        candidate.Notes.ShouldBe("Existing review context.\nStarted on Monday.");

        candidate.SetHireOutcome(CandidateHireOutcome.None, " \t ")
            .IsSuccess.ShouldBeTrue();
        candidate.HireOutcome.ShouldBe(CandidateHireOutcome.None);
        candidate.Notes.ShouldBe("Existing review context.\nStarted on Monday.");
    }

    [Fact]
    public void Domain_outcome_note_overflow_preserves_outcome_and_notes_atomically()
    {
        var candidate = CandidateTestData.CreateCandidate(1);
        var existingNotes = new string('x', 3999);
        candidate.ApplyReview(CandidateReviewStatus.Shortlisted, existingNotes)
            .IsSuccess.ShouldBeTrue();

        var result = candidate.SetHireOutcome(CandidateHireOutcome.Declined, " new note ");

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["notes"]
            .ShouldContain("Notes must be 4000 characters or fewer.");
        candidate.HireOutcome.ShouldBe(CandidateHireOutcome.None);
        candidate.Notes.ShouldBe(existingNotes);
    }

    [Fact]
    public void Domain_promotion_requires_an_eligible_candidate_and_valid_details()
    {
        var newCandidate = CandidateTestData.CreateCandidate(1);
        newCandidate.CanBePromoted.ShouldBeTrue();

        var flaggedCandidate = CandidateTestData.CreateCandidate(1);
        flaggedCandidate.ApplyReview(CandidateReviewStatus.Flagged, null)
            .IsSuccess.ShouldBeTrue();
        flaggedCandidate.CanBePromoted.ShouldBeTrue();

        var shortlistedCandidate = CandidateTestData.CreateCandidate(1);
        shortlistedCandidate.ApplyReview(CandidateReviewStatus.Shortlisted, null)
            .IsSuccess.ShouldBeTrue();
        shortlistedCandidate.CanBePromoted.ShouldBeTrue();

        var rejectedCandidate = CandidateTestData.CreateCandidate(1);
        rejectedCandidate.ApplyReview(CandidateReviewStatus.Rejected, null)
            .IsSuccess.ShouldBeTrue();
        rejectedCandidate.CanBePromoted.ShouldBeFalse();

        var hiredCandidate = CandidateTestData.CreateCandidate(1);
        hiredCandidate.ApplyReview(CandidateReviewStatus.Shortlisted, null)
            .IsSuccess.ShouldBeTrue();
        hiredCandidate.SetHireOutcome(CandidateHireOutcome.Hired)
            .IsSuccess.ShouldBeTrue();
        hiredCandidate.CanBePromoted.ShouldBeFalse();

        var invalidDetails = new[]
        {
            (TargetRoundId: 0L, SourceRoundNumber: 1, PromotedAt: new DateTimeOffset(2026, 8, 21, 0, 0, 0, TimeSpan.Zero)),
            (TargetRoundId: 2L, SourceRoundNumber: 0, PromotedAt: new DateTimeOffset(2026, 8, 21, 0, 0, 0, TimeSpan.Zero)),
            (TargetRoundId: 2L, SourceRoundNumber: 1, PromotedAt: default(DateTimeOffset))
        };

        foreach (var details in invalidDetails)
        {
            var candidate = CandidateTestData.CreateCandidate(1);
            var result = candidate.PromoteTo(
                details.TargetRoundId,
                details.SourceRoundNumber,
                details.PromotedAt);

            result.IsFailure.ShouldBeTrue();
            result.Error.ShouldBeOfType<ValidationError>()
                .Errors["promotion"]
                .ShouldContain("Promotion details are invalid.");
            candidate.IntakeRoundId.ShouldBe(1);
            candidate.PromotedFromRoundNumber.ShouldBeNull();
            candidate.PromotedAt.ShouldBeNull();
        }
    }

    [Fact]
    public void Domain_requirement_reviews_validate_ids_and_upsert_existing_reviews()
    {
        var candidate = CandidateTestData.CreateCandidate(1);

        var invalidResult = candidate.SetRequirementReview(0, true);

        invalidResult.IsFailure.ShouldBeTrue();
        invalidResult.Error.ShouldBeOfType<ValidationError>()
            .Errors["requirementId"]
            .ShouldContain("Vacancy requirement is required.");
        candidate.RequirementReviews.ShouldBeEmpty();

        candidate.SetRequirementReview(42, true).IsSuccess.ShouldBeTrue();
        candidate.SetRequirementReview(42, false).IsSuccess.ShouldBeTrue();

        candidate.RequirementReviews.ShouldHaveSingleItem().Confirmed.ShouldBeFalse();
    }

    [Fact]
    public void Domain_import_orders_documents_by_position()
    {
        var result = Candidate.Import(ValidImportData(
        [
            ValidDocument(2, false),
            ValidDocument(1, true)
        ]));

        result.IsSuccess.ShouldBeTrue();
        result.Value.CvDocuments.Select(document => document.Position)
            .ShouldBe([1, 2]);
    }

    [Fact]
    public void Domain_import_rejects_duplicate_document_positions()
    {
        var result = Candidate.Import(ValidImportData(
        [
            ValidDocument(1, true),
            ValidDocument(1, false)
        ]));

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["documents"]
            .ShouldContain("CV document positions must be unique.");
    }

    [Fact]
    public void Domain_import_requires_exactly_one_primary_for_a_single_document_and_at_most_one_overall()
    {
        var missingPrimary = Candidate.Import(ValidImportData([ValidDocument(1, false)]));

        missingPrimary.IsFailure.ShouldBeTrue();
        missingPrimary.Error.ShouldBeOfType<ValidationError>()
            .Errors["documents"]
            .ShouldContain("A candidate with one CV document must have a primary document.");

        var multiplePrimary = Candidate.Import(ValidImportData(
        [
            ValidDocument(1, true),
            ValidDocument(2, true)
        ]));

        multiplePrimary.IsFailure.ShouldBeTrue();
        multiplePrimary.Error.ShouldBeOfType<ValidationError>()
            .Errors["documents"]
            .ShouldContain("A candidate can have at most one primary CV document.");
    }

    [Fact]
    public void Domain_received_at_is_the_source_sent_date_for_email_candidates()
    {
        var sentAt = new DateTimeOffset(2026, 8, 21, 8, 30, 0, TimeSpan.Zero);
        var candidate = CandidateTestData.CreateCandidate(1, sourceSentAt: sentAt);

        candidate.ReceivedAt.ShouldBe(sentAt);
    }

    [Fact]
    public void Domain_received_at_is_the_current_form_responses_parsed_timestamp()
    {
        var parsed = new DateTimeOffset(2026, 9, 12, 9, 58, 0, TimeSpan.Zero);
        var candidate = CreateFormCandidate(
            ["2026-09-12T09:58:00Z", "Applicant", "person@example.com"],
            parsed);

        candidate.ReceivedAt.ShouldBe(parsed);
    }

    [Fact]
    public void Domain_received_at_tracks_the_current_response_across_a_resubmission()
    {
        var olderParsed = new DateTimeOffset(2026, 9, 12, 9, 58, 0, TimeSpan.Zero);
        var newerParsed = new DateTimeOffset(2026, 9, 13, 11, 5, 0, TimeSpan.Zero);
        var candidate = CreateFormCandidate(
            ["2026-09-12T09:58:00Z", "Applicant", "person@example.com"],
            olderParsed);

        var resubmission = candidate.AddFormResponse(
            new CandidateFormResponseData(
                ["2026-09-13T11:05:00Z", "Applicant", "person@example.com"],
                "2026-09-13T11:05:00Z",
                newerParsed,
                "person@example.com",
                new DateTimeOffset(2026, 9, 19, 12, 0, 0, TimeSpan.Zero)),
            candidate.FormResponses.Single(response => response.IsCurrent),
            isResubmitted: true);

        resubmission.IsSuccess.ShouldBeTrue();
        candidate.IsResubmitted.ShouldBeTrue();
        candidate.ReceivedAt.ShouldBe(newerParsed);
    }

    [Fact]
    public void Domain_received_at_is_null_when_the_form_timestamp_is_unparsed()
    {
        var candidate = CreateFormCandidate(["not a timestamp"], parsed: null);

        candidate.ReceivedAt.ShouldBeNull();
    }

    [Fact]
    public void Domain_cv_link_reads_the_bound_cell_trimmed()
    {
        var candidate = CreateFormCandidate(
            ["Timestamp", "Applicant", "person@example.com", "  https://drive.example.com/cv  "],
            parsed: null);

        candidate.RefreshCvLink(CreateCvLinkLayout()).ShouldBeTrue();
        candidate.CvLink.ShouldBe("https://drive.example.com/cv");
        candidate.RefreshCvLink(CreateCvLinkLayout()).ShouldBeFalse();
    }

    [Fact]
    public void Domain_cv_link_is_null_for_email_candidates_even_with_a_bound_layout()
    {
        var candidate = CandidateTestData.CreateCandidate(1);

        candidate.RefreshCvLink(CreateCvLinkLayout()).ShouldBeFalse();
        candidate.CvLink.ShouldBeNull();
    }

    [Fact]
    public void Domain_cv_link_is_null_without_a_layout()
    {
        var candidate = CreateFormCandidate(
            ["Timestamp", "Applicant", "person@example.com", "https://drive.example.com/cv"],
            parsed: null);

        candidate.RefreshCvLink(null).ShouldBeFalse();
        candidate.CvLink.ShouldBeNull();
    }

    [Fact]
    public void Domain_cv_link_is_null_when_no_column_is_bound_to_the_role()
    {
        var unboundLayoutResult = FormLayout.Create(
            1,
            ["Timestamp", "Name", "Email", "Portfolio"],
            new FormLayoutDefinition([
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(3, null, "Portfolio")
            ]));
        unboundLayoutResult.IsSuccess.ShouldBeTrue();
        var candidate = CreateFormCandidate(
            ["Timestamp", "Applicant", "person@example.com", "https://drive.example.com/cv"],
            parsed: null);

        candidate.RefreshCvLink(unboundLayoutResult.Value).ShouldBeFalse();
        candidate.CvLink.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Belum ada")]
    [InlineData("drive.google.com/file/d/123")]
    [InlineData("/relative/cv.pdf")]
    [InlineData("javascript:alert(1)")]
    [InlineData("  JAVASCRIPT:alert(1)  ")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("ftp://example.com/cv.pdf")]
    [InlineData("file:///etc/passwd")]
    [InlineData("https:example.com/cv")]
    [InlineData("https:///path")]
    [InlineData("https://example.com/my cv")]
    public void Domain_cv_link_is_null_when_the_bound_cell_is_empty_or_not_an_http_url(string cell)
    {
        var candidate = CreateFormCandidate(
            ["Timestamp", "Applicant", "person@example.com", cell],
            parsed: null);

        candidate.RefreshCvLink(CreateCvLinkLayout()).ShouldBeFalse();
        candidate.CvLink.ShouldBeNull();
    }

    [Theory]
    [InlineData("http://example.com/cv.pdf", "http://example.com/cv.pdf")]
    [InlineData("  HTTPS://drive.example.com/file/d/abc/view  ", "HTTPS://drive.example.com/file/d/abc/view")]
    public void Domain_cv_link_accepts_absolute_http_and_https_urls(string cell, string expected)
    {
        var candidate = CreateFormCandidate(
            ["Timestamp", "Applicant", "person@example.com", cell],
            parsed: null);

        candidate.RefreshCvLink(CreateCvLinkLayout()).ShouldBeTrue();
        candidate.CvLink.ShouldBe(expected);
    }

    [Theory]
    [InlineData("0812-3456-7890", "081234567890")]
    [InlineData("+62 812 3456 7890", "6281234567890")]
    [InlineData("+62 (812) 3456-7890", "6281234567890")]
    [InlineData("(021) 555-1234", "0215551234")]
    [InlineData("0812.3456.7890", "081234567890")]
    [InlineData("  +62812345678901  ", "62812345678901")]
    public void Domain_form_identity_detects_phone_shaped_cells_when_no_email_exists(
        string phoneCell,
        string expectedKey)
    {
        var key = CandidateFormIdentity.Detect(["18/09/2026 08:15:00", "Siti", phoneCell]);

        key.ShouldBe(expectedKey);
    }

    [Theory]
    [InlineData("6.000.000-7.000.000/month")]
    [InlineData("5.000.000-6.000.000")]
    [InlineData("5.000.000 - 6.000.000")]
    [InlineData("10.000.000")]
    [InlineData("5000000-6000000")]
    [InlineData("2020-2024")]
    [InlineData("18-09-2026")]
    [InlineData("2026-09-18")]
    [InlineData("https://drive.google.com/file/d/1234567890/view")]
    [InlineData("3171012345678901")]
    [InlineData("1234567")]
    public void Domain_form_identity_ignores_non_phone_numeric_cells(string nonPhoneCell)
    {
        var key = CandidateFormIdentity.Detect(["18/09/2026 08:15:00", "Siti", nonPhoneCell]);

        key.ShouldBeNull();
    }

    [Fact]
    public void Domain_cv_link_is_null_when_the_row_is_shorter_than_the_bound_ordinal()
    {
        var candidate = CreateFormCandidate(["Timestamp", "Applicant"], parsed: null);

        candidate.RefreshCvLink(CreateCvLinkLayout()).ShouldBeFalse();
        candidate.CvLink.ShouldBeNull();
    }

    [Theory]
    [InlineData("intakeRoundId", "Intake round is required.")]
    [InlineData("sourceOriginalFilename", "The source filename is required.")]
    [InlineData("sourceStorageKey", "The source storage key is required.")]
    [InlineData("sourceSizeBytes", "The source email must not be empty.")]
    [InlineData("sourceSha256", "The source hash must be a SHA-256 hash.")]
    [InlineData("importedAt", "The import timestamp is required.")]
    [InlineData("sourceSenderName", "The value must contain between 1 and 300 characters after trimming.")]
    [InlineData("sourceSenderEmail", "The value must contain between 1 and 320 characters after trimming.")]
    public void Domain_import_rejects_invalid_source_metadata(string field, string expectedMessage)
    {
        var validData = ValidImportData();
        var invalidData = field switch
        {
            "intakeRoundId" => validData with { IntakeRoundId = 0 },
            "sourceOriginalFilename" => validData with { SourceOriginalFilename = " " },
            "sourceStorageKey" => validData with { SourceStorageKey = " " },
            "sourceSizeBytes" => validData with { SourceSizeBytes = 0 },
            "sourceSha256" => validData with { SourceSha256 = new byte[31] },
            "importedAt" => validData with { ImportedAt = default },
            "sourceSenderName" => validData with { SourceSenderName = " " },
            "sourceSenderEmail" => validData with { SourceSenderEmail = new string('e', 321) },
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null)
        };

        var result = Candidate.Import(invalidData);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors[field]
            .ShouldContain(expectedMessage);
    }

    [Theory]
    [InlineData("filename", "Each CV document filename is required.")]
    [InlineData("storageKey", "Each CV document storage key is required.")]
    [InlineData("position", "Each CV document position must be positive.")]
    [InlineData("size", "Each CV document must not be empty.")]
    [InlineData("hash", "Each CV document hash must be a SHA-256 hash.")]
    public void Domain_import_rejects_invalid_document_metadata(string field, string expectedMessage)
    {
        var result = Candidate.Import(ValidImportData([InvalidDocument(field)]));

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["documents"]
            .ShouldContain(expectedMessage);
    }

    private static Candidate CreateFormCandidate(
        IReadOnlyList<string> cells,
        DateTimeOffset? parsed)
    {
        var importedAt = new DateTimeOffset(2026, 9, 19, 10, 0, 0, TimeSpan.Zero);
        var candidateResult = Candidate.ImportForm(new CandidateFormImportData(1, importedAt));
        candidateResult.IsSuccess.ShouldBeTrue();
        var responseResult = candidateResult.Value.AddFormResponse(
            new CandidateFormResponseData(
                cells,
                cells[0],
                parsed,
                cells.Count > 2 ? cells[2] : null,
                importedAt),
            currentResponse: null,
            isResubmitted: false);
        responseResult.IsSuccess.ShouldBeTrue();
        return candidateResult.Value;
    }

    private static FormLayout CreateCvLinkLayout()
    {
        var result = FormLayout.Create(
            1,
            ["Timestamp", "Name", "Email", "CV link"],
            new FormLayoutDefinition([
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(3, FormLayoutRole.CvLink, null)
            ]));
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    private static CandidateImportData ValidImportData(
        IReadOnlyList<StoredCvDocument>? cvDocuments = null) =>
        new(
            1,
            "Candidate Applicant",
            "candidate@example.com",
            "Candidate application",
            "Please find my CV attached.",
            new DateTimeOffset(2026, 8, 20, 10, 0, 0, TimeSpan.Zero),
            "candidate.eml",
            "source-emails/candidate.eml",
            100,
            new byte[32],
            new DateTimeOffset(2026, 8, 20, 11, 0, 0, TimeSpan.Zero),
            cvDocuments ?? []);

    private static StoredCvDocument ValidDocument(int position, bool isPrimary) =>
        new(
            $"candidate-{position}.pdf",
            $"cv-documents/candidate-{position}.pdf",
            position,
            isPrimary,
            20,
            new byte[32]);

    private static StoredCvDocument InvalidDocument(string field)
    {
        var validDocument = ValidDocument(1, true);
        return field switch
        {
            "filename" => validDocument with { OriginalFilename = " " },
            "storageKey" => validDocument with { StorageKey = " " },
            "position" => validDocument with { Position = 0 },
            "size" => validDocument with { SizeBytes = 0 },
            "hash" => validDocument with { Sha256 = new byte[31] },
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null)
        };
    }
}