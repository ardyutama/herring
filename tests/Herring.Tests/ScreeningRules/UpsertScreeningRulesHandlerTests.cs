using Herring.Application.Abstractions.Data;
using Herring.Application.Features.Candidates.Shared;
using Herring.Application.Features.Candidates.UpdateOutcome;
using Herring.Application.Features.Candidates.UpdateReview;
using Herring.Application.Features.ScreeningRules;
using Herring.Application.Features.ScreeningRules.Upsert;
using Herring.Application.Features.Vacancies;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.Candidates.FormResponses;
using Herring.Domain.Vacancies;
using Herring.Domain.Vacancies.FormLayouts;
using Herring.Tests.Candidates;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Herring.Tests.ScreeningRules;

public sealed class UpsertScreeningRulesHandlerTests
{
    [Fact]
    public async Task Handle_Should_ReturnNotFound_WhenVacancyDoesNotExist() // domain: Screening Rules are vacancy-owned
    {
        await using var dbContext = new TestDbContext();
        var handler = new UpsertScreeningRulesCommandHandler(dbContext);
        var command = new UpsertScreeningRulesCommand(
            999,
            [new ScreeningRule(1, ScreeningOperator.Equals, "Yes")]);

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(VacancyErrors.NotFound(command.VacancyId));
    }

    [Fact]
    public async Task Handle_Should_ReturnSnapshotRequired_WhenFormLayoutDoesNotExist() // domain: Screening Rules require a valid Form Layout
    {
        await using var dbContext = new TestDbContext();
        var vacancy = CandidateTestData.CreateVacancy();
        dbContext.Vacancies.Add(vacancy);
        await dbContext.SaveChangesAsync(CancellationToken.None);
        var handler = new UpsertScreeningRulesCommandHandler(dbContext);

        var result = await handler.Handle(
            new UpsertScreeningRulesCommand(
                vacancy.Id,
                [new ScreeningRule(1, ScreeningOperator.Equals, "Yes")]),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(ScreeningRuleSetErrors.SnapshotRequired(vacancy.Id));
        (await dbContext.ScreeningRuleSets.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Handle_Should_RefuseChanges_WhenVacancyIsClosed() // domain: closed Vacancy is read-only
    {
        await using var dbContext = new TestDbContext();
        var vacancy = CandidateTestData.CreateVacancy(closed: true);
        dbContext.Vacancies.Add(vacancy);
        await dbContext.SaveChangesAsync(CancellationToken.None);
        var handler = new UpsertScreeningRulesCommandHandler(dbContext);

        var result = await handler.Handle(
            new UpsertScreeningRulesCommand(
                vacancy.Id,
                [new ScreeningRule(1, ScreeningOperator.Equals, "Yes")]),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        var error = result.Error.ShouldBeOfType<ValidationError>();
        error.Code.ShouldBe("Vacancies.Invalid");
        error.Errors["status"].ShouldHaveSingleItem()
            .ShouldBe("A closed vacancy must be reopened before its Screening Rules can be changed.");
        (await dbContext.ScreeningRuleSets.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Handle_Should_ReturnInvalid_WhenRuleDoesNotReferenceTheFormSnapshot() // domain: Screening Rules reference form columns by ordinal
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await SeedVacancyWithLayoutAsync(dbContext);
        var handler = new UpsertScreeningRulesCommandHandler(dbContext);

        var result = await handler.Handle(
            new UpsertScreeningRulesCommand(
                vacancy.Id,
                [new ScreeningRule(4, ScreeningOperator.Equals, "Yes")]),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        var error = result.Error.ShouldBeOfType<ValidationError>();
        error.Code.ShouldBe("ScreeningRules.Invalid");
        error.Errors.ShouldContainKey("rules[0].ordinal");
        (await dbContext.ScreeningRuleSets.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Handle_Should_PersistRulesAndRaiseDomainEvent_WhenVacancyIsOpen() // domain: Screening Rules are vacancy-owned and live
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await SeedVacancyWithLayoutAsync(dbContext);
        var handler = new UpsertScreeningRulesCommandHandler(dbContext);

        var result = await handler.Handle(
            new UpsertScreeningRulesCommand(
                vacancy.Id,
                [new ScreeningRule(3, ScreeningOperator.Equals, "  Yes  ")]),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.VacancyId.ShouldBe(vacancy.Id);
        result.Value.Rules.ShouldBe([
            new ScreeningRuleResponse(3, "equals", "Yes")
        ]);
        var persisted = await dbContext.ScreeningRuleSets.SingleAsync();
        persisted.VacancyId.ShouldBe(vacancy.Id);
        persisted.Rules.ShouldBe([
            new ScreeningRule(3, ScreeningOperator.Equals, "Yes")
        ]);
        vacancy.DomainEvents.ShouldContain(item => item is ScreeningRuleSetUpsertedDomainEvent);
    }

    [Fact]
    public async Task Handle_Should_RecomputeActiveRoundScreeningAndLeaveClosedRoundFrozen_WhenRulesChange()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = await SeedVacancyWithLayoutAsync(dbContext);
        var layout = await dbContext.FormLayouts.SingleAsync();
        var closedRound = vacancy.Rounds.Single();
        var importedAt = new DateTimeOffset(2026, 9, 18, 10, 0, 0, TimeSpan.Zero);

        var closedCandidate = AddFormCandidate(closedRound.Id, ["2026-09-18T10:00:00Z", "Closed", "closed@example.com", "No"], importedAt);
        dbContext.Candidates.Add(closedCandidate);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var handler = new UpsertScreeningRulesCommandHandler(dbContext);
        (await handler.Handle(
            new UpsertScreeningRulesCommand(
                vacancy.Id,
                [new ScreeningRule(3, ScreeningOperator.Equals, "no")]),
            CancellationToken.None)).IsSuccess.ShouldBeTrue();

        vacancy.CloseRound(closedRound.Id, importedAt.AddHours(1)).IsSuccess.ShouldBeTrue();
        var activeRound = vacancy.CreateRound("Wave 2").Value;
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var activeScreened = AddFormCandidate(activeRound.Id, ["2026-09-19T10:00:00Z", "Active No", "no@example.com", "\tNo\n"], importedAt);
        var activePassing = AddFormCandidate(activeRound.Id, ["2026-09-19T11:00:00Z", "Active Yes", "yes@example.com", "Yes"], importedAt);
        var activeEmail = CandidateTestData.CreateCandidate(activeRound.Id);
        activeScreened.RefreshScreening(layout, await dbContext.ScreeningRuleSets.SingleAsync());
        dbContext.Candidates.AddRange(activeScreened, activePassing, activeEmail);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var updateResult = await handler.Handle(
            new UpsertScreeningRulesCommand(
                vacancy.Id,
                [new ScreeningRule(3, ScreeningOperator.Equals, "yes")]),
            CancellationToken.None);

        updateResult.IsSuccess.ShouldBeTrue();
        var persistedClosed = await dbContext.Candidates.AsNoTracking().SingleAsync(c => c.Id == closedCandidate.Id);
        var persistedActiveNo = await dbContext.Candidates.AsNoTracking().SingleAsync(c => c.Id == activeScreened.Id);
        var persistedActiveYes = await dbContext.Candidates.AsNoTracking().SingleAsync(c => c.Id == activePassing.Id);
        var persistedEmail = await dbContext.Candidates.AsNoTracking().SingleAsync(c => c.Id == activeEmail.Id);

        persistedClosed.ScreenedOut.ShouldBeTrue();
        persistedClosed.FiredRules.ShouldHaveSingleItem().Display.ShouldBe("Availability · equals \"no\"");
        persistedActiveNo.ScreenedOut.ShouldBeFalse();
        persistedActiveNo.FiredRules.ShouldBeEmpty();
        persistedActiveYes.ScreenedOut.ShouldBeTrue();
        persistedActiveYes.FiredRules.ShouldHaveSingleItem().Display.ShouldBe("Availability · equals \"yes\"");
        persistedEmail.ScreenedOut.ShouldBeFalse();
    }

    [Fact]
    public async Task Handle_Should_ExemptCandidatesWithHireOutcomeAndKeepActiveHiresConsistent_WhenRulesTighten()
    {
        await using var dbContext = new TestDbContext();
        var vacancy = Vacancy.Create(
            "Data Analyst",
            new DateOnly(2026, 8, 20),
            ["SQL"],
            neededHires: 1).Value;
        dbContext.Vacancies.Add(vacancy);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var layout = FormLayout.Create(
            vacancy.Id,
            ["Timestamp", "Name", "Email", "Availability"],
            new FormLayoutDefinition([
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(3, null, "Availability")
            ])).Value;
        dbContext.FormLayouts.Add(layout);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var round = vacancy.Rounds.Single();
        var importedAt = new DateTimeOffset(2026, 9, 19, 10, 0, 0, TimeSpan.Zero);
        var hiredFormCandidate = AddFormCandidate(
            round.Id,
            ["2026-09-19T10:00:00Z", "Hired Person", "hired@example.com", "No"],
            importedAt);
        var newFormCandidate = AddFormCandidate(
            round.Id,
            ["2026-09-19T11:00:00Z", "Unreviewed Person", "new@example.com", "No"],
            importedAt);
        dbContext.Candidates.AddRange(hiredFormCandidate, newFormCandidate);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var reviewHandler = new UpdateCandidateReviewCommandHandler(dbContext);
        var outcomeHandler = new UpdateCandidateOutcomeCommandHandler(dbContext);
        (await reviewHandler.Handle(
            new UpdateCandidateReviewCommand(vacancy.Id, round.Id, hiredFormCandidate.Id, "shortlisted", null),
            CancellationToken.None)).IsSuccess.ShouldBeTrue();
        (await outcomeHandler.Handle(
            new UpdateCandidateOutcomeCommand(vacancy.Id, round.Id, hiredFormCandidate.Id, "hired", null),
            CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var upsertHandler = new UpsertScreeningRulesCommandHandler(dbContext);
        (await upsertHandler.Handle(
            new UpsertScreeningRulesCommand(
                vacancy.Id,
                [new ScreeningRule(3, ScreeningOperator.Equals, "no")]),
            CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var persistedHired = await dbContext.Candidates.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == hiredFormCandidate.Id);
        var persistedNew = await dbContext.Candidates.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == newFormCandidate.Id);
        persistedHired.ScreenedOut.ShouldBeFalse();
        persistedHired.FiredRules.ShouldBeEmpty();
        persistedNew.ScreenedOut.ShouldBeTrue();

        var details = await VacancyProgress.GetDetailsAsync(vacancy, dbContext, CancellationToken.None);
        var summary = (await VacancyProgress.GetSummariesAsync(dbContext, CancellationToken.None)).Single();
        var list = await new CandidateListReader(dbContext).ReadAsync(
            new CandidateListReadRequest(round.Id, null, null, null, null, false, 1, 100),
            CancellationToken.None);

        details.Progress.TotalCandidates.ShouldBe(1);
        details.Hiring!.ActiveHires.ShouldBe(1);
        summary.Hiring!.ActiveHires.ShouldBe(1);
        list.Counts.Hired.ShouldBe(1);
        list.Counts.ScreenedOut.ShouldBe(1);
        list.Total.ShouldBe(1);
    }

    private static Candidate AddFormCandidate(
        long roundId,
        IReadOnlyList<string> cells,
        DateTimeOffset importedAt)
    {
        var candidate = Candidate.ImportForm(new CandidateFormImportData(roundId, importedAt)).Value;
        candidate.AddFormResponse(
            new CandidateFormResponseData(cells, cells[0], importedAt, cells[2], importedAt),
            currentResponse: null,
            isResubmitted: false).IsSuccess.ShouldBeTrue();
        return candidate;
    }

    private static async Task<Vacancy> SeedVacancyWithLayoutAsync(TestDbContext dbContext)
    {
        var vacancy = CandidateTestData.CreateVacancy();
        dbContext.Vacancies.Add(vacancy);
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var layoutResult = FormLayout.Create(
            vacancy.Id,
            ["Timestamp", "Name", "Email", "Availability"],
            new FormLayoutDefinition([
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(3, null, "Availability")
            ]));
        layoutResult.IsSuccess.ShouldBeTrue();
        dbContext.FormLayouts.Add(layoutResult.Value);
        await dbContext.SaveChangesAsync(CancellationToken.None);
        return vacancy;
    }
}