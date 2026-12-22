using System.Text;
using Herring.Application.Features.Candidates.ImportForm;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.Vacancies;
using Herring.Domain.Vacancies.FormLayouts;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Herring.Tests.Candidates;

public sealed class ImportFormHandlerTests
{
    [Fact]
    public async Task Handle_Should_CreateFormCandidateWithOrderedRawCells_WhenCsvContainsMultilineCells() // US-01: HR imports a Google Forms response while retaining the raw row
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"2026-09-16T10:00:00Z\",\"Alice\nApplicant\",\" Alice@EXAMPLE.com \""),
            new DateTimeOffset(2026, 9, 16, 12, 0, 0, TimeSpan.Zero));

        result.RowsRead.ShouldBe(1);
        result.Created.ShouldBe(1);
        result.Updated.ShouldBe(0);
        result.SkippedOutdated.ShouldBe(0);

        var candidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync();
        candidate.IntakeSource.ShouldBe(CandidateIntakeSource.Form);
        candidate.SourceOriginalFilename.ShouldBeNull();
        candidate.SourceStorageKey.ShouldBeNull();
        candidate.SourceSha256.ShouldBeNull();
        candidate.IsResubmitted.ShouldBeFalse();

        var response = candidate.FormResponses.ShouldHaveSingleItem();
        response.Cells.ShouldBe([
            "2026-09-16T10:00:00Z",
            "Alice\nApplicant",
            " Alice@EXAMPLE.com "]);
        response.IdentityKey.ShouldBe("alice@example.com");
        response.IsCurrent.ShouldBeTrue();
        response.FormTimestampRaw.ShouldBe("2026-09-16T10:00:00Z");
    }

    [Fact]
    public async Task Handle_Should_PrefillBoundRolesAndStampProvenance_WhenFormCandidateIsImported()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyWithLayoutAsync(
            dbContext,
            ["Timestamp", "Applicant", "Email", "Phone"],
            [
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(3, FormLayoutRole.ContactPhone, null)
            ]);

        await ImportAsync(
            dbContext,
            vacancy,
            FormCsvWithHeaders(
                ["Timestamp", "Applicant", "Email", "Phone"],
                "\"2026-09-16T10:00:00Z\",\" Alice Applicant \",\" alice@example.com \",\" +62 812 \""),
            new DateTimeOffset(2026, 9, 16, 12, 0, 0, TimeSpan.Zero));

        var candidate = await dbContext.Candidates.SingleAsync();
        candidate.FullName.ShouldBe("Alice Applicant");
        candidate.ContactEmail.ShouldBe("alice@example.com");
        candidate.ContactPhone.ShouldBe("+62 812");
        candidate.FullNameProvenance.ShouldBe(CandidateDetailProvenance.FormPrefilled);
        candidate.ContactEmailProvenance.ShouldBe(CandidateDetailProvenance.FormPrefilled);
        candidate.ContactPhoneProvenance.ShouldBe(CandidateDetailProvenance.FormPrefilled);
    }

    [Fact]
    public async Task Handle_Should_LeaveInvalidPrefillFieldsEmpty_AndStillImportTheRow()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyWithLayoutAsync(
            dbContext,
            ["Timestamp", "Applicant", "Email", "Phone"],
            [
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(3, FormLayoutRole.ContactPhone, null)
            ]);
        var tooLongName = new string('n', 301);
        var tooLongPhone = new string('1', 101);

        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsvWithHeaders(
                ["Timestamp", "Applicant", "Email", "Phone"],
                $"\"2026-09-16T10:00:00Z\",\"{tooLongName}\",\"person@example.com\",\"{tooLongPhone}\""),
            new DateTimeOffset(2026, 9, 16, 12, 0, 0, TimeSpan.Zero));

        result.Created.ShouldBe(1);
        var candidate = await dbContext.Candidates.SingleAsync();
        candidate.FullName.ShouldBeNull();
        candidate.ContactEmail.ShouldBe("person@example.com");
        candidate.ContactPhone.ShouldBeNull();
        candidate.FullNameProvenance.ShouldBe(CandidateDetailProvenance.None);
        candidate.ContactEmailProvenance.ShouldBe(CandidateDetailProvenance.FormPrefilled);
        candidate.ContactPhoneProvenance.ShouldBe(CandidateDetailProvenance.None);
    }

    [Theory]
    [InlineData("-")]
    [InlineData("tidak ada")]
    [InlineData("not-an-email")]
    public async Task Handle_Should_LeaveNonEmailContactCellsEmpty_AndKeepRawCellsVerbatim(
        string invalidEmailCell)
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyWithLayoutAsync(
            dbContext,
            ["Timestamp", "Applicant", "Email", "Phone"],
            [
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(3, FormLayoutRole.ContactPhone, null)
            ]);

        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsvWithHeaders(
                ["Timestamp", "Applicant", "Email", "Phone"],
                $"\"2026-09-16T10:00:00Z\",\"Alice Applicant\",\"{invalidEmailCell}\",\"+62 812 3456 7890\""),
            new DateTimeOffset(2026, 9, 16, 12, 0, 0, TimeSpan.Zero));

        result.Created.ShouldBe(1);
        var candidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync();
        candidate.FullName.ShouldBe("Alice Applicant");
        candidate.ContactEmail.ShouldBeNull();
        candidate.ContactEmailProvenance.ShouldBe(CandidateDetailProvenance.None);
        candidate.FormResponses.ShouldHaveSingleItem().Cells[2].ShouldBe(invalidEmailCell);
    }

    [Fact]
    public async Task Handle_Should_KeepTypedDetails_WhenFreshFormResponseIsReuploaded()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyWithLayoutAsync(
            dbContext,
            ["Timestamp", "Applicant", "Email", "Phone"],
            [
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(3, FormLayoutRole.ContactPhone, null)
            ]);
        string[] headers = ["Timestamp", "Applicant", "Email", "Phone"];
        await ImportAsync(
            dbContext,
            vacancy,
            FormCsvWithHeaders(
                headers,
                "\"2026-09-16T10:00:00Z\",\"Form Name\",\"form@example.com\",\"111\""),
            new DateTimeOffset(2026, 9, 16, 10, 30, 0, TimeSpan.Zero));

        var candidate = await dbContext.Candidates.SingleAsync();
        candidate.UpdateDetails("Typed Name", "typed@example.com", "999")
            .IsSuccess
            .ShouldBeTrue();
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsvWithHeaders(
                headers,
                "\"2026-09-16T11:00:00Z\",\"New Form Name\",\"form@example.com\",\"222\""),
            new DateTimeOffset(2026, 9, 16, 12, 0, 0, TimeSpan.Zero));

        result.Updated.ShouldBe(1);
        candidate.FullName.ShouldBe("Typed Name");
        candidate.ContactEmail.ShouldBe("typed@example.com");
        candidate.ContactPhone.ShouldBe("999");
        candidate.FullNameProvenance.ShouldBe(CandidateDetailProvenance.Typed);
        candidate.ContactEmailProvenance.ShouldBe(CandidateDetailProvenance.Typed);
        candidate.ContactPhoneProvenance.ShouldBe(CandidateDetailProvenance.Typed);
    }

    [Fact]
    public async Task Handle_Should_RetainTheLatestRowAndPriorResponse_WhenAnIdentityIsDuplicatedInOneFile() // domain: Form Response keeps the latest Timestamp and retains earlier submissions
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"2026-09-16T10:00:00Z\",\"First\",\"person@example.com\"",
                "\"2026-09-16T11:00:00Z\",\"Latest\",\"PERSON@example.com\""),
            new DateTimeOffset(2026, 9, 16, 12, 0, 0, TimeSpan.Zero));

        result.RowsRead.ShouldBe(2);
        result.Created.ShouldBe(1);
        result.Updated.ShouldBe(0);
        result.SkippedOutdated.ShouldBe(0);

        var candidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync();
        candidate.FormResponses.Count.ShouldBe(2);
        candidate.FormResponses.Single(response => response.IsCurrent)
            .Cells[1]
            .ShouldBe("Latest");
        candidate.FormResponses.Single(response => !response.IsCurrent)
            .Cells[1]
            .ShouldBe("First");
    }

    [Fact]
    public async Task Handle_Should_UpdateOnlyFormResponseState_WhenAReuploadIsFresher() // domain: Resubmitted never changes review data or typed candidate details
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-16T10:00:00Z\",\"Original\",\"person@example.com\""),
            new DateTimeOffset(2026, 9, 16, 10, 30, 0, TimeSpan.Zero));

        var candidate = await dbContext.Candidates.SingleAsync();
        candidate.UpdateDetails("Typed Name", "typed@example.com").IsSuccess.ShouldBeTrue();
        candidate.UpdateNotes("Review note").IsSuccess.ShouldBeTrue();
        candidate.ApplyReview(CandidateReviewStatus.Flagged, "Review note").IsSuccess.ShouldBeTrue();
        candidate.SetRequirementReview(vacancy.Requirements.Single().Id, true)
            .IsSuccess
            .ShouldBeTrue();
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"2026-09-16T11:00:00Z\",\"Middle\",\"PERSON@example.com\"",
                "\"2026-09-16T12:00:00Z\",\"Newest\",\"person@example.com\""),
            new DateTimeOffset(2026, 9, 16, 13, 0, 0, TimeSpan.Zero));

        result.RowsRead.ShouldBe(2);
        result.Created.ShouldBe(0);
        result.Updated.ShouldBe(1);
        result.SkippedOutdated.ShouldBe(0);

        candidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .Include(item => item.RequirementReviews)
            .SingleAsync();
        candidate.IsResubmitted.ShouldBeTrue();
        candidate.FullName.ShouldBe("Typed Name");
        candidate.ContactEmail.ShouldBe("typed@example.com");
        candidate.Notes.ShouldBe("Review note");
        candidate.ReviewStatus.ShouldBe(CandidateReviewStatus.Flagged);
        candidate.RequirementReviews.ShouldHaveSingleItem().Confirmed.ShouldBeTrue();
        candidate.FormResponses.Count.ShouldBe(3);
        candidate.FormResponses.Single(response => response.IsCurrent)
            .Cells[1]
            .ShouldBe("Newest");
    }

    [Fact]
    public async Task Handle_Should_SkipAnOlderReupload_WithoutMarkingCandidateResubmitted() // domain: an older Form Response cannot replace the current response
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-16T10:00:00Z\",\"Current\",\"person@example.com\""),
            new DateTimeOffset(2026, 9, 16, 10, 30, 0, TimeSpan.Zero));

        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-16T09:00:00Z\",\"Older\",\"person@example.com\""),
            new DateTimeOffset(2026, 9, 16, 11, 0, 0, TimeSpan.Zero));

        result.RowsRead.ShouldBe(1);
        result.Created.ShouldBe(0);
        result.Updated.ShouldBe(0);
        result.SkippedOutdated.ShouldBe(1);

        var candidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync();
        candidate.IsResubmitted.ShouldBeFalse();
        candidate.FormResponses.ShouldHaveSingleItem().Cells[1].ShouldBe("Current");
    }

    [Fact]
    public async Task Handle_Should_SkipIdenticalReexportedRows_WithoutMarkingResubmittedOrDuplicatingResponses()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"2026-09-16T10:00:00Z\",\"Alice\",\"alice@example.com\"",
                "\"2026-09-16T10:05:00Z\",\"Bob\",\"bob@example.com\""),
            new DateTimeOffset(2026, 9, 16, 10, 30, 0, TimeSpan.Zero));

        var reexport = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"2026-09-16T10:00:00Z\",\"Alice\",\"alice@example.com\"",
                "\"2026-09-16T10:05:00Z\",\"Bob\",\"bob@example.com\"",
                "\"2026-09-16T10:10:00Z\",\"Charlie\",\"charlie@example.com\""),
            new DateTimeOffset(2026, 9, 16, 11, 0, 0, TimeSpan.Zero));

        reexport.RowsRead.ShouldBe(3);
        reexport.Created.ShouldBe(1);
        reexport.Updated.ShouldBe(0);
        reexport.SkippedOutdated.ShouldBe(2);

        var candidates = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .OrderBy(item => item.Id)
            .ToListAsync();
        candidates.Count.ShouldBe(3);
        candidates.ShouldAllBe(candidate => !candidate.IsResubmitted);
        candidates.ShouldAllBe(candidate => candidate.FormResponses.Count == 1);
    }

    [Fact]
    public async Task Handle_Should_NotDuplicateUnchangedRowAsPrior_WhenReexportIncludesSameAndNewerRow()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-16T10:00:00Z\",\"Alice v1\",\"alice@example.com\""),
            new DateTimeOffset(2026, 9, 16, 10, 30, 0, TimeSpan.Zero));

        var reexport = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"2026-09-16T10:00:00Z\",\"Alice v1\",\"alice@example.com\"",
                "\"2026-09-16T11:00:00Z\",\"Alice v2\",\"alice@example.com\""),
            new DateTimeOffset(2026, 9, 16, 11, 30, 0, TimeSpan.Zero));

        reexport.RowsRead.ShouldBe(2);
        reexport.Created.ShouldBe(0);
        reexport.Updated.ShouldBe(1);
        reexport.SkippedOutdated.ShouldBe(1);

        var candidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync();
        candidate.IsResubmitted.ShouldBeTrue();
        candidate.FormResponses.Count.ShouldBe(2);
        candidate.FormResponses.Single(response => response.IsCurrent).Cells[1].ShouldBe("Alice v2");
        candidate.FormResponses.Single(response => !response.IsCurrent).Cells[1].ShouldBe("Alice v1");
    }

    [Fact]
    public async Task Handle_Should_ResolveDeterministicTarget_WhenActiveRoundHasDuplicateIdentityKeyFromPromotion()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var round1 = vacancy.Rounds.Single();
        await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-16T10:00:00Z\",\"Alice Round 1\",\"alice@example.com\""),
            new DateTimeOffset(2026, 9, 16, 10, 30, 0, TimeSpan.Zero),
            round1.Id);
        var promotedCandidateId = (await dbContext.Candidates.SingleAsync()).Id;

        vacancy.CloseRound(round1.Id, new DateTimeOffset(2026, 9, 16, 11, 0, 0, TimeSpan.Zero))
            .IsSuccess
            .ShouldBeTrue();
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var round2Result = vacancy.CreateRound("Round 2");
        round2Result.IsSuccess.ShouldBeTrue();
        var round2 = round2Result.Value;
        await dbContext.SaveChangesAsync(CancellationToken.None);

        await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-17T10:00:00Z\",\"Alice Round 2\",\"alice@example.com\""),
            new DateTimeOffset(2026, 9, 17, 10, 30, 0, TimeSpan.Zero),
            round2.Id);
        var round2CandidateId = (await dbContext.Candidates
            .SingleAsync(item => item.Id != promotedCandidateId)).Id;

        vacancy.PromoteCandidates(
                round1.Id,
                [promotedCandidateId],
                new DateTimeOffset(2026, 9, 17, 11, 0, 0, TimeSpan.Zero))
            .IsSuccess
            .ShouldBeTrue();
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"2026-09-17T12:00:00Z\",\"Alice Round 2 Updated\",\"alice@example.com\"",
                "\"2026-09-17T12:05:00Z\",\"Bob\",\"bob@example.com\""),
            new DateTimeOffset(2026, 9, 17, 12, 30, 0, TimeSpan.Zero),
            round2.Id);

        result.RowsRead.ShouldBe(2);
        result.Created.ShouldBe(1);
        result.Updated.ShouldBe(1);
        result.SkippedOutdated.ShouldBe(0);
        result.PriorApplications.ShouldBe(1);

        var promotedCandidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync(item => item.Id == promotedCandidateId);
        promotedCandidate.IsResubmitted.ShouldBeFalse();
        promotedCandidate.FormResponses.ShouldHaveSingleItem().Cells[1].ShouldBe("Alice Round 1");

        var round2Candidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync(item => item.Id == round2CandidateId);
        round2Candidate.IsResubmitted.ShouldBeTrue();
        round2Candidate.FormResponses.Count.ShouldBe(2);
        round2Candidate.FormResponses.Single(response => response.IsCurrent)
            .Cells[1]
            .ShouldBe("Alice Round 2 Updated");
    }

    [Fact]
    public async Task Handle_Should_SkipUnchangedRowAndCreateUnrelatedCandidate_WhenActiveRoundHasDuplicateIdentityKeyFromPromotion()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var round1 = vacancy.Rounds.Single();
        await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-16T10:00:00Z\",\"Alice Round 1\",\"alice@example.com\""),
            new DateTimeOffset(2026, 9, 16, 10, 30, 0, TimeSpan.Zero),
            round1.Id);
        var promotedCandidateId = (await dbContext.Candidates.SingleAsync()).Id;

        vacancy.CloseRound(round1.Id, new DateTimeOffset(2026, 9, 16, 11, 0, 0, TimeSpan.Zero))
            .IsSuccess
            .ShouldBeTrue();
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var round2Result = vacancy.CreateRound("Round 2");
        round2Result.IsSuccess.ShouldBeTrue();
        var round2 = round2Result.Value;
        await dbContext.SaveChangesAsync(CancellationToken.None);

        await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-17T10:00:00Z\",\"Alice Round 2\",\"alice@example.com\""),
            new DateTimeOffset(2026, 9, 17, 10, 30, 0, TimeSpan.Zero),
            round2.Id);
        var round2CandidateId = (await dbContext.Candidates
            .SingleAsync(item => item.Id != promotedCandidateId)).Id;

        vacancy.PromoteCandidates(
                round1.Id,
                [promotedCandidateId],
                new DateTimeOffset(2026, 9, 17, 11, 0, 0, TimeSpan.Zero))
            .IsSuccess
            .ShouldBeTrue();
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"2026-09-17T10:00:00Z\",\"Alice Round 2\",\"alice@example.com\"",
                "\"2026-09-17T12:05:00Z\",\"Bob\",\"bob@example.com\""),
            new DateTimeOffset(2026, 9, 17, 12, 30, 0, TimeSpan.Zero),
            round2.Id);

        result.RowsRead.ShouldBe(2);
        result.Created.ShouldBe(1);
        result.Updated.ShouldBe(0);
        result.SkippedOutdated.ShouldBe(1);
        result.PriorApplications.ShouldBe(0);

        var promotedCandidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync(item => item.Id == promotedCandidateId);
        promotedCandidate.IsResubmitted.ShouldBeFalse();
        promotedCandidate.FormResponses.ShouldHaveSingleItem().Cells[1].ShouldBe("Alice Round 1");

        var round2Candidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync(item => item.Id == round2CandidateId);
        round2Candidate.IsResubmitted.ShouldBeFalse();
        round2Candidate.FormResponses.ShouldHaveSingleItem().Cells[1].ShouldBe("Alice Round 2");

        var bob = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync(item => item.Id != promotedCandidateId && item.Id != round2CandidateId);
        bob.IsResubmitted.ShouldBeFalse();
        bob.FormResponses.ShouldHaveSingleItem().Cells[1].ShouldBe("Bob");
    }

    [Fact]
    public async Task Handle_Should_UseTheLaterUnparseableRow_WhenAParsedRowIsOlderThanCurrent() // domain: unparseable timestamp rows use later file order without reviving an older response
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-16T10:00:00Z\",\"Current\",\"person@example.com\""),
            new DateTimeOffset(2026, 9, 16, 10, 30, 0, TimeSpan.Zero));

        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"not-a-timestamp\",\"Unparseable\",\"person@example.com\"",
                "\"2026-09-15T10:00:00Z\",\"Older parsed\",\"person@example.com\""),
            new DateTimeOffset(2026, 9, 16, 11, 0, 0, TimeSpan.Zero));

        result.Updated.ShouldBe(1);
        result.SkippedOutdated.ShouldBe(1);
        var candidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync();
        candidate.FormResponses.Single(response => response.IsCurrent)
            .Cells[1]
            .ShouldBe("Unparseable");
    }

    [Fact]
    public async Task Handle_Should_DedupePhoneKeysAndCreateNoKeyRowsIndependently() // domain: Form Response identity falls back to phone and no-key rows are always new
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var firstImport = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"2026-09-16T10:00:00Z\",\"Phone applicant\",\"+62 (812) 3456-7890\"",
                "\"2026-09-16T10:01:00Z\",\"No key\",\"No phone here\""),
            new DateTimeOffset(2026, 9, 16, 11, 0, 0, TimeSpan.Zero));

        firstImport.Created.ShouldBe(2);
        var phoneCandidate = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .SingleAsync(item => item.FormResponses.Single().IdentityKey == "6281234567890");

        var secondImport = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"2026-09-16T12:00:00Z\",\"Phone applicant updated\",\"6281234567890\"",
                "\"2026-09-16T12:01:00Z\",\"Another no key\",\"Still no phone\""),
            new DateTimeOffset(2026, 9, 16, 13, 0, 0, TimeSpan.Zero));

        secondImport.Created.ShouldBe(1);
        secondImport.Updated.ShouldBe(1);
        phoneCandidate.IsResubmitted.ShouldBeTrue();
        (await dbContext.Candidates.CountAsync()).ShouldBe(3);
        (await dbContext.Candidates
                .CountAsync(candidate => candidate.FormResponses.Single().IdentityKey == null))
            .ShouldBe(2);
    }

    [Fact]
    public async Task Handle_Should_CreateInActiveRoundAndNoticePriorApplication_WhenKeyExistsOnlyInClosedRound() // domain: Prior Application Notice spans rounds within one vacancy
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var closedRound = vacancy.Rounds.Single();
        await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-16T10:00:00Z\",\"Prior\",\"person@example.com\""),
            new DateTimeOffset(2026, 9, 16, 10, 30, 0, TimeSpan.Zero));
        vacancy.CloseRound(
                closedRound.Id,
                new DateTimeOffset(2026, 9, 16, 11, 0, 0, TimeSpan.Zero))
            .IsSuccess
            .ShouldBeTrue();
        await dbContext.SaveChangesAsync(CancellationToken.None);
        var activeRoundResult = vacancy.CreateRound("Second wave");
        activeRoundResult.IsSuccess.ShouldBeTrue();
        var activeRound = activeRoundResult.Value;
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv("\"2026-09-17T10:00:00Z\",\"Current\",\"person@example.com\""),
            new DateTimeOffset(2026, 9, 17, 11, 0, 0, TimeSpan.Zero),
            activeRound.Id);

        result.Created.ShouldBe(1);
        result.PriorApplications.ShouldBe(1);
        (await dbContext.Candidates.CountAsync()).ShouldBe(2);
        (await dbContext.Candidates.CountAsync(candidate => candidate.IntakeRoundId == closedRound.Id))
            .ShouldBe(1);
        (await dbContext.Candidates.CountAsync(candidate => candidate.IntakeRoundId == activeRound.Id))
            .ShouldBe(1);
    }

    [Fact]
    public async Task Handle_Should_ReturnConflict_WhenTargetRoundIsClosed() // domain: a closed Intake Round is read-only
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var round = vacancy.Rounds.Single();
        vacancy.CloseRound(round.Id, new DateTimeOffset(2026, 9, 16, 11, 0, 0, TimeSpan.Zero))
            .IsSuccess
            .ShouldBeTrue();
        await dbContext.SaveChangesAsync(CancellationToken.None);
        var handler = CreateHandler(dbContext, new DateTimeOffset(2026, 9, 16, 12, 0, 0, TimeSpan.Zero));
        await using var content = new MemoryStream(Encoding.UTF8.GetBytes(FormCsv(
            "\"2026-09-16T10:00:00Z\",\"Closed\",\"person@example.com\"")));

        var result = await handler.Handle(
            new ImportFormCommand(
                vacancy.Id,
                round.Id,
                new ImportFormFile("responses.csv", "text/csv", content.Length, content)),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("IntakeRounds.Closed");
    }

    [Fact]
    public async Task Handle_Should_ReturnValidationErrorNamingTheRow_WhenCsvIsRagged() // domain: malformed Form Response imports are rejected atomically
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var handler = CreateHandler(dbContext, DateTimeOffset.UtcNow);
        await using var content = new MemoryStream(Encoding.UTF8.GetBytes(
            "Timestamp,Name,Email\r\n\"2026-09-16T10:00:00Z\",\"Missing email\"\r\n"));

        var result = await handler.Handle(
            new ImportFormCommand(
                vacancy.Id,
                vacancy.Rounds.Single().Id,
                new ImportFormFile("responses.csv", "text/csv", content.Length, content)),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["file"]
            .ShouldContain(message => message.Contains("row 2", StringComparison.OrdinalIgnoreCase));
        (await dbContext.Candidates.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Handle_Should_ReturnValidationError_WhenCsvHasNoDataRows() // domain: an empty Form Response export is invalid
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var handler = CreateHandler(dbContext, DateTimeOffset.UtcNow);
        await using var content = new MemoryStream(Encoding.UTF8.GetBytes("Timestamp,Name,Email\r\n"));

        var result = await handler.Handle(
            new ImportFormCommand(
                vacancy.Id,
                vacancy.Rounds.Single().Id,
                new ImportFormFile("responses.csv", "text/csv", content.Length, content)),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["file"]
            .ShouldContain("The CSV must contain at least one data row.");
        (await dbContext.Candidates.CountAsync()).ShouldBe(0);
    }

    [Theory]
    [InlineData("Timestamp,Na\0me,Email\r\n\"2026-09-16T10:00:00Z\",\"Alice\",\"alice@example.com\"\r\n", "row 1")]
    [InlineData("Timestamp,Name,Email\r\n\"2026-09-16T10:00:00Z\",\"Ali\0ce\",\"alice@example.com\"\r\n", "row 2")]
    public async Task Handle_Should_ReturnValidationError_WhenCsvContainsNulByte(
        string csv,
        string expectedRow)
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);

        var result = await HandleRawAsync(dbContext, vacancy, csv, DateTimeOffset.UtcNow);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["file"]
            .ShouldContain(message =>
                message.Contains(expectedRow, StringComparison.OrdinalIgnoreCase) &&
                message.Contains("NUL", StringComparison.OrdinalIgnoreCase));
        (await dbContext.Candidates.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Handle_Should_ReturnValidationError_WhenCsvHasOnlyOneColumn()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var semicolonCsv = "Timestamp;Name;Email\r\n2026-09-16T10:00:00Z;Alice;alice@example.com\r\n";

        var result = await HandleRawAsync(dbContext, vacancy, semicolonCsv, DateTimeOffset.UtcNow);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["file"]
            .ShouldContain(message => message.Contains("comma-separated", StringComparison.OrdinalIgnoreCase));
        (await dbContext.Candidates.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Handle_Should_ParseIndonesianDayFirstAndDotTimeTimestampsConsistentlyAcrossFile()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyAsync(dbContext);
        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsv(
                "\"05/09/2026 08:15:00\",\"Earlier Applicant\",\"earlier@example.com\"",
                "\"18/09/2026 08:15:00\",\"Mid Applicant\",\"mid@example.com\"",
                "\"18/09/2026 08.30.00\",\"Dot Time Applicant\",\"dot@example.com\""),
            new DateTimeOffset(2026, 9, 20, 12, 0, 0, TimeSpan.Zero));

        result.Created.ShouldBe(3);

        var responses = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .Select(item => item.FormResponses.Single())
            .ToListAsync();

        responses.Single(item => item.IdentityKey == "earlier@example.com").FormTimestampParsed
            .ShouldBe(new DateTimeOffset(2026, 9, 5, 8, 15, 0, TimeSpan.Zero));
        responses.Single(item => item.IdentityKey == "mid@example.com").FormTimestampParsed
            .ShouldBe(new DateTimeOffset(2026, 9, 18, 8, 15, 0, TimeSpan.Zero));
        responses.Single(item => item.IdentityKey == "dot@example.com").FormTimestampParsed
            .ShouldBe(new DateTimeOffset(2026, 9, 18, 8, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Handle_Should_DefaultToDayFirstWhenEveryRowIsAmbiguous_AndDetectMonthFirstForUsExports()
    {
        await using var dbContext = new TestDbContext();
        var idVacancy = await AddVacancyAsync(dbContext);
        await ImportAsync(
            dbContext,
            idVacancy,
            FormCsv("\"05/09/2026 08:15:00\",\"Ambiguous ID\",\"id@example.com\""),
            new DateTimeOffset(2026, 9, 20, 12, 0, 0, TimeSpan.Zero));

        var usVacancy = await AddVacancyAsync(dbContext);
        await ImportAsync(
            dbContext,
            usVacancy,
            FormCsv(
                "\"9/5/2026 08:15:00\",\"Early US\",\"us1@example.com\"",
                "\"9/18/2026 08:15:00\",\"Late US\",\"us2@example.com\"",
                "\"2026-09-19T15:15:00+07:00\",\"Iso Applicant\",\"iso@example.com\""),
            new DateTimeOffset(2026, 9, 20, 12, 0, 0, TimeSpan.Zero));

        var responses = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .Select(item => item.FormResponses.Single())
            .ToListAsync();

        responses.Single(item => item.IdentityKey == "id@example.com").FormTimestampParsed
            .ShouldBe(new DateTimeOffset(2026, 9, 5, 8, 15, 0, TimeSpan.Zero));
        responses.Single(item => item.IdentityKey == "us1@example.com").FormTimestampParsed
            .ShouldBe(new DateTimeOffset(2026, 9, 5, 8, 15, 0, TimeSpan.Zero));
        responses.Single(item => item.IdentityKey == "us2@example.com").FormTimestampParsed
            .ShouldBe(new DateTimeOffset(2026, 9, 18, 8, 15, 0, TimeSpan.Zero));
        responses.Single(item => item.IdentityKey == "iso@example.com").FormTimestampParsed
            .ShouldBe(new DateTimeOffset(2026, 9, 19, 8, 15, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Handle_Should_NotCollideNoEmailApplicantsSharingSalaryYearSpanOrDriveUrlCells()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyWithLayoutAsync(
            dbContext,
            ["Timestamp", "Name", "Email", "Salary", "Years", "CV"],
            [
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(5, FormLayoutRole.CvLink, null)
            ]);

        var result = await ImportAsync(
            dbContext,
            vacancy,
            FormCsvWithHeaders(
                ["Timestamp", "Name", "Email", "Salary", "Years", "CV"],
                "\"18/09/2026 08:15:00\",\"Budi\",\"\",\"6.000.000-7.000.000/month\",\"2020-2024\",\"https://drive.google.com/file/d/1234567890/view\"",
                "\"18/09/2026 08:20:00\",\"Andi\",\"\",\"6.000.000-7.000.000/month\",\"2020-2024\",\"https://drive.google.com/file/d/1234567890/view\""),
            new DateTimeOffset(2026, 9, 20, 12, 0, 0, TimeSpan.Zero));

        result.Created.ShouldBe(2);
        result.Updated.ShouldBe(0);
        var candidates = await dbContext.Candidates
            .Include(item => item.FormResponses)
            .ToListAsync();
        candidates.Count.ShouldBe(2);
        candidates.ShouldAllBe(item => item.FormResponses.Single().IdentityKey == null);
    }

    [Fact]
    public async Task Handle_Should_RefreshMaterializedColumnsOnResubmissionAndDriftConfirm()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyWithLayoutAsync(
            dbContext,
            ["Timestamp", "Name", "Email", "Shift Willingness", "CV Link"],
            [
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(3, null, null),
                new FormLayoutColumn(4, FormLayoutRole.CvLink, null)
            ]);
        var layout = await dbContext.FormLayouts.SingleAsync();
        var ruleSet = ScreeningRuleSet.Create(
            vacancy.Id,
            layout,
            new ScreeningRuleDefinition([new ScreeningRule(3, ScreeningOperator.Equals, "no")])).Value;
        dbContext.ScreeningRuleSets.Add(ruleSet);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var firstImport = await ImportAsync(
            dbContext,
            vacancy,
            FormCsvWithHeaders(
                ["Timestamp", "Name", "Email", "Shift Willingness", "CV Link"],
                "\"2026-09-16T10:00:00Z\",\"Alice\",\"alice@example.com\",\"No\",\"https://drive.example.com/v1\"",
                "\"2026-09-16T10:05:00Z\",\"Bob\",\"bob@example.com\",\"No\",\"https://drive.example.com/bob\""),
            new DateTimeOffset(2026, 9, 16, 11, 0, 0, TimeSpan.Zero));
        firstImport.Created.ShouldBe(2);

        var aliceV1 = await dbContext.Candidates.AsNoTracking().SingleAsync(c => c.ContactEmail == "alice@example.com");
        aliceV1.ReceivedAt.GetValueOrDefault().DateTime
            .ShouldBe(new DateTime(2026, 9, 16, 10, 0, 0));
        aliceV1.CvLink.ShouldBe("https://drive.example.com/v1");
        aliceV1.ScreenedOut.ShouldBeTrue();
        aliceV1.FiredRules.ShouldHaveSingleItem().Display.ShouldBe("Shift Willingness · equals \"no\"");

        var driftHandler = CreateHandler(dbContext, new DateTimeOffset(2026, 9, 17, 12, 0, 0, TimeSpan.Zero));
        await using var driftContent = new MemoryStream(Encoding.UTF8.GetBytes(
            FormCsvWithHeaders(
                ["Timestamp", "Name", "Email", "Any Shift Ready", "CV Link"],
                "\"2026-09-17T09:00:00Z\",\"Alice\",\"alice@example.com\",\"Yes\",\"https://drive.example.com/v2\"")));
        var driftResult = await driftHandler.Handle(
            new ImportFormCommand(
                vacancy.Id,
                vacancy.Rounds.Single().Id,
                new ImportFormFile("responses.csv", "text/csv", driftContent.Length, driftContent),
                ConfirmDrift: true),
            CancellationToken.None);

        driftResult.IsSuccess.ShouldBeTrue();
        var aliceV2 = await dbContext.Candidates.AsNoTracking().SingleAsync(c => c.ContactEmail == "alice@example.com");
        var bobAfterDrift = await dbContext.Candidates.AsNoTracking().SingleAsync(c => c.ContactEmail == "bob@example.com");

        aliceV2.ReceivedAt.GetValueOrDefault().DateTime
            .ShouldBe(new DateTime(2026, 9, 17, 9, 0, 0));
        aliceV2.CvLink.ShouldBe("https://drive.example.com/v2");
        aliceV2.ScreenedOut.ShouldBeFalse();
        aliceV2.FiredRules.ShouldBeEmpty();
        bobAfterDrift.ScreenedOut.ShouldBeTrue();
        bobAfterDrift.FiredRules.ShouldHaveSingleItem().Display.ShouldBe("Any Shift Ready · equals \"no\"");
    }

    [Fact]
    public async Task Handle_Should_DetectDriftOnUnpickedScreenedColumn_AndAdoptSnapshotOnConfirm()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await AddVacancyWithLayoutAsync(
            dbContext,
            ["Timestamp", "Name", "Email", "Shift Willingness"],
            [
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null)
            ]);
        var layout = await dbContext.FormLayouts.SingleAsync();
        var ruleSet = ScreeningRuleSet.Create(
            vacancy.Id,
            layout,
            new ScreeningRuleDefinition([new ScreeningRule(3, ScreeningOperator.Equals, "no")])).Value;
        dbContext.ScreeningRuleSets.Add(ruleSet);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var initialImport = await ImportAsync(
            dbContext,
            vacancy,
            FormCsvWithHeaders(
                ["Timestamp", "Name", "Email", "Shift Willingness"],
                "\"2026-09-16T10:00:00Z\",\"Alice\",\"alice@example.com\",\"No\""),
            new DateTimeOffset(2026, 9, 16, 11, 0, 0, TimeSpan.Zero));
        initialImport.Created.ShouldBe(1);

        var renamedCsv = FormCsvWithHeaders(
            ["Timestamp", "Name", "Email", "Night Shift Ready"],
            "\"2026-09-17T10:00:00Z\",\"Bob\",\"bob@example.com\",\"No\"");
        var renamedResult = await HandleRawAsync(
            dbContext,
            vacancy,
            renamedCsv,
            new DateTimeOffset(2026, 9, 17, 11, 0, 0, TimeSpan.Zero));
        renamedResult.IsFailure.ShouldBeTrue();
        renamedResult.Error.Code.ShouldBe("Candidates.FormHeaderDrift");
        var renamedChanges = renamedResult.Error.Extensions!["changes"]
            .ShouldBeAssignableTo<IReadOnlyList<FormLayoutHeaderChange>>()!;
        var renamedChange = renamedChanges.ShouldHaveSingleItem();
        renamedChange.Ordinal.ShouldBe(3);
        renamedChange.Was.ShouldBe("Shift Willingness");
        renamedChange.Now.ShouldBe("Night Shift Ready");
        renamedChange.UsedByScreeningRule.ShouldBeTrue();

        var confirmRenamed = await HandleRawAsync(
            dbContext,
            vacancy,
            renamedCsv,
            new DateTimeOffset(2026, 9, 17, 11, 5, 0, TimeSpan.Zero),
            confirmDrift: true);
        confirmRenamed.IsSuccess.ShouldBeTrue();
        var aliceAfterRename = await dbContext.Candidates.AsNoTracking()
            .SingleAsync(candidate => candidate.ContactEmail == "alice@example.com");
        aliceAfterRename.FiredRules.ShouldHaveSingleItem()
            .Display.ShouldBe("Night Shift Ready · equals \"no\"");

        var shortenedCsv = FormCsvWithHeaders(
            ["Timestamp", "Name", "Email"],
            "\"2026-09-18T10:00:00Z\",\"Cara\",\"cara@example.com\"");
        var missingResult = await HandleRawAsync(
            dbContext,
            vacancy,
            shortenedCsv,
            new DateTimeOffset(2026, 9, 18, 11, 0, 0, TimeSpan.Zero));
        missingResult.IsFailure.ShouldBeTrue();
        missingResult.Error.Code.ShouldBe("Candidates.FormHeaderDrift");
        var missingChanges = missingResult.Error.Extensions!["changes"]
            .ShouldBeAssignableTo<IReadOnlyList<FormLayoutHeaderChange>>()!;
        var missingChange = missingChanges.ShouldHaveSingleItem();
        missingChange.Ordinal.ShouldBe(3);
        missingChange.Was.ShouldBe("Night Shift Ready");
        missingChange.Now.ShouldBe("column no longer present");
        missingChange.UsedByScreeningRule.ShouldBeTrue();

        var confirmShortened = await HandleRawAsync(
            dbContext,
            vacancy,
            shortenedCsv,
            new DateTimeOffset(2026, 9, 18, 11, 5, 0, TimeSpan.Zero),
            confirmDrift: true);
        confirmShortened.IsSuccess.ShouldBeTrue();

        var subsequentShortened = await HandleRawAsync(
            dbContext,
            vacancy,
            FormCsvWithHeaders(
                ["Timestamp", "Name", "Email"],
                "\"2026-09-19T10:00:00Z\",\"Dan\",\"dan@example.com\""),
            new DateTimeOffset(2026, 9, 19, 11, 0, 0, TimeSpan.Zero));
        subsequentShortened.IsSuccess.ShouldBeTrue();
    }

    private static ImportFormCommandHandler CreateHandler(
        TestDbContext dbContext,
        DateTimeOffset importedAt) =>
        new(dbContext, new FixedTimeProvider(importedAt));

    private static async Task<Vacancy> AddVacancyAsync(TestDbContext dbContext)
        => await AddVacancyWithLayoutAsync(
            dbContext,
            ["Timestamp", "Name", "Email"],
            [
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null)
            ]);

    private static async Task<Vacancy> AddVacancyWithLayoutAsync(
        TestDbContext dbContext,
        IReadOnlyList<string> headers,
        IReadOnlyList<FormLayoutColumn> columns)
    {
        var vacancy = CandidateTestData.CreateVacancy();
        dbContext.Vacancies.Add(vacancy);
        await dbContext.SaveChangesAsync(CancellationToken.None);
        var layoutResult = FormLayout.Create(
            vacancy.Id,
            headers,
            new FormLayoutDefinition(columns));
        layoutResult.IsSuccess.ShouldBeTrue();
        dbContext.FormLayouts.Add(layoutResult.Value);
        await dbContext.SaveChangesAsync(CancellationToken.None);
        return vacancy;
    }

    private static async Task<Result<ImportFormResponse>> HandleRawAsync(
        TestDbContext dbContext,
        Vacancy vacancy,
        string csv,
        DateTimeOffset importedAt,
        bool confirmDrift = false,
        long? roundId = null)
    {
        var bytes = Encoding.UTF8.GetBytes(csv);
        await using var content = new MemoryStream(bytes);
        return await CreateHandler(dbContext, importedAt).Handle(
            new ImportFormCommand(
                vacancy.Id,
                roundId ?? vacancy.Rounds.Single(round => round.IsOpen).Id,
                new ImportFormFile("responses.csv", "text/csv", bytes.Length, content),
                ConfirmDrift: confirmDrift),
            CancellationToken.None);
    }

    private static async Task<ImportFormResponse> ImportAsync(
        TestDbContext dbContext,
        Vacancy vacancy,
        string csv,
        DateTimeOffset importedAt,
        long? roundId = null)
    {
        var bytes = Encoding.UTF8.GetBytes(csv);
        await using var content = new MemoryStream(bytes);
        var result = await CreateHandler(dbContext, importedAt).Handle(
            new ImportFormCommand(
                vacancy.Id,
                roundId ?? vacancy.Rounds.Single(round => round.IsOpen).Id,
                new ImportFormFile("responses.csv", "text/csv", bytes.Length, content)),
            CancellationToken.None);
        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Message : string.Empty);
        return result.Value;
    }

    private static string FormCsv(params string[] rows) =>
        FormCsvWithHeaders(["Timestamp", "Name", "Email"], rows);

    private static string FormCsvWithHeaders(
        IReadOnlyList<string> headers,
        params string[] rows) =>
        $"{string.Join(",", headers)}\r\n{string.Join("\r\n", rows)}\r\n";
}