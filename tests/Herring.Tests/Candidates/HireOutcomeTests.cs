using Herring.Application.Abstractions.Data;
using Herring.Application.Features.Candidates.Shared;
using Herring.Application.Features.Candidates.UpdateOutcome;
using Herring.Application.Features.Candidates.UpdateReview;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.Candidates.FormResponses;
using Herring.Domain.Vacancies;
using Herring.Domain.Vacancies.FormLayouts;
using Shouldly;
using Xunit;

namespace Herring.Tests.Candidates;

public sealed class HireOutcomeTests
{
    [Fact]
    public void SetHireOutcome_Should_AllowSettledTransitions_WhenCandidateIsShortlisted() // domain: Hire Outcome
    {
        var candidate = CandidateTestData.CreateCandidate(1);
        candidate.ApplyReview(CandidateReviewStatus.Shortlisted, null).IsSuccess.ShouldBeTrue();

        candidate.SetHireOutcome(CandidateHireOutcome.Hired).IsSuccess.ShouldBeTrue();
        candidate.SetHireOutcome(CandidateHireOutcome.Runaway).IsSuccess.ShouldBeTrue();
        candidate.SetHireOutcome(CandidateHireOutcome.Hired).IsSuccess.ShouldBeTrue();
        candidate.SetHireOutcome(CandidateHireOutcome.None).IsSuccess.ShouldBeTrue();
        candidate.SetHireOutcome(CandidateHireOutcome.Declined).IsSuccess.ShouldBeTrue();
        candidate.SetHireOutcome(CandidateHireOutcome.Hired).IsSuccess.ShouldBeTrue();
        candidate.HireOutcome.ShouldBe(CandidateHireOutcome.Hired);
    }

    [Fact]
    public void SetHireOutcome_Should_RejectNonShortlistedCandidate_WhenSettingAnOutcome() // domain: Hire Outcome is set only on shortlisted candidates
    {
        var candidate = CandidateTestData.CreateCandidate(1);

        var result = candidate.SetHireOutcome(CandidateHireOutcome.Hired);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["reviewStatus"]
            .ShouldContain("A hire outcome can only be set for a shortlisted candidate.");
    }

    [Fact]
    public void SetHireOutcome_Should_RejectInvalidTransition_WhenOutcomeDoesNotFollowMatrix() // domain: Hire Outcome transition rules
    {
        var candidate = CandidateTestData.CreateCandidate(1);
        candidate.ApplyReview(CandidateReviewStatus.Shortlisted, null).IsSuccess.ShouldBeTrue();

        var runaway = candidate.SetHireOutcome(CandidateHireOutcome.Runaway);

        runaway.IsFailure.ShouldBeTrue();
        runaway.Error.ShouldBeOfType<ValidationError>()
            .Errors["hireOutcome"]
            .ShouldContain("The requested hire outcome transition is not allowed.");
    }

    [Theory]
    [InlineData(CandidateHireOutcome.Hired, CandidateReviewStatus.Flagged)]
    [InlineData(CandidateHireOutcome.Hired, CandidateReviewStatus.Rejected)]
    [InlineData(CandidateHireOutcome.Runaway, CandidateReviewStatus.Flagged)]
    [InlineData(CandidateHireOutcome.Declined, CandidateReviewStatus.Flagged)]
    [InlineData(CandidateHireOutcome.Declined, CandidateReviewStatus.Rejected)]
    public void ApplyReview_Should_RejectStatusChanges_WhenCandidateHasRecordedHireOutcome(
        CandidateHireOutcome recordedOutcome,
        CandidateReviewStatus requestedStatus) // domain: Hire Outcome locks Review Status
    {
        var candidate = CandidateTestData.CreateCandidate(1);
        candidate.ApplyReview(CandidateReviewStatus.Shortlisted, null).IsSuccess.ShouldBeTrue();
        if (recordedOutcome == CandidateHireOutcome.Runaway)
        {
            candidate.SetHireOutcome(CandidateHireOutcome.Hired).IsSuccess.ShouldBeTrue();
        }

        candidate.SetHireOutcome(recordedOutcome).IsSuccess.ShouldBeTrue();

        var result = candidate.ApplyReview(requestedStatus, null);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["reviewStatus"]
            .ShouldContain("Review status cannot change while a hire outcome is recorded.");
        candidate.ReviewStatus.ShouldBe(CandidateReviewStatus.Shortlisted);
    }

    [Theory]
    [InlineData("flagged")]
    [InlineData("rejected")]
    public async Task UpdateReviewHandler_Should_RejectReviewStatusChange_WhenCandidateHireOutcomeIsDeclined(
        string requestedStatus)
    {
        await using var dbContext = new TestDbContext();
        var (vacancy, candidate) = await CandidateTestData.SeedCandidateAsync(dbContext);
        var roundId = vacancy.Rounds.Single().Id;
        var reviewHandler = new UpdateCandidateReviewCommandHandler(dbContext);
        var outcomeHandler = new UpdateCandidateOutcomeCommandHandler(dbContext);

        (await reviewHandler.Handle(
            new UpdateCandidateReviewCommand(vacancy.Id, roundId, candidate.Id, "shortlisted", null),
            CancellationToken.None)).IsSuccess.ShouldBeTrue();
        (await outcomeHandler.Handle(
            new UpdateCandidateOutcomeCommand(vacancy.Id, roundId, candidate.Id, "declined", null),
            CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var result = await reviewHandler.Handle(
            new UpdateCandidateReviewCommand(vacancy.Id, roundId, candidate.Id, requestedStatus, null),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["reviewStatus"]
            .ShouldContain("Review status cannot change while a hire outcome is recorded.");

        var listReader = new CandidateListReader(dbContext);
        var list = await listReader.ReadAsync(
            new CandidateListReadRequest(roundId, null, null, null, null, false, 1, 100),
            CancellationToken.None);
        list.Counts.Declined.ShouldBe(1);
        list.Counts.Shortlisted.ShouldBe(1);
    }

    [Theory]
    [InlineData(CandidateHireOutcome.Hired)]
    [InlineData(CandidateHireOutcome.Declined)]
    public void SetHireOutcome_Should_RejectScreenedOutCandidate_WhenSettingAnOutcome(
        CandidateHireOutcome outcome)
    {
        var importedAt = new DateTimeOffset(2026, 9, 19, 10, 0, 0, TimeSpan.Zero);
        var candidate = Candidate.ImportForm(new CandidateFormImportData(1, importedAt)).Value;
        candidate.ApplyScreening([new ScreeningRuleMatch(0, "Availability · equals \"no\"")]).ShouldBeTrue();
        candidate.ApplyReview(CandidateReviewStatus.Shortlisted, null).IsSuccess.ShouldBeTrue();

        var result = candidate.SetHireOutcome(outcome);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>()
            .Errors["hireOutcome"]
            .ShouldContain("A hire outcome cannot be set for a screened-out candidate.");
        candidate.HireOutcome.ShouldBe(CandidateHireOutcome.None);
    }

    [Theory]
    [InlineData(CandidateHireOutcome.Hired)]
    [InlineData(CandidateHireOutcome.Runaway)]
    [InlineData(CandidateHireOutcome.Declined)]
    public void RefreshScreening_Should_LeaveDecidedHireOutcomeUnscreened_WhenRulesMatch(
        CandidateHireOutcome recordedOutcome)
    {
        var importedAt = new DateTimeOffset(2026, 9, 19, 10, 0, 0, TimeSpan.Zero);
        var layout = FormLayout.Create(
            1,
            ["Timestamp", "Name", "Email", "Availability"],
            new FormLayoutDefinition([
                new FormLayoutColumn(1, FormLayoutRole.Name, null),
                new FormLayoutColumn(2, FormLayoutRole.ContactEmail, null),
                new FormLayoutColumn(3, null, "Availability")
            ])).Value;
        var ruleSet = ScreeningRuleSet.Create(
            1,
            layout,
            new ScreeningRuleDefinition([new ScreeningRule(3, ScreeningOperator.Equals, "no")])).Value;

        var candidate = Candidate.ImportForm(new CandidateFormImportData(1, importedAt)).Value;
        candidate.AddFormResponse(
            new CandidateFormResponseData(
                ["2026-09-19T10:00:00Z", "Alex", "alex@example.com", "No"],
                "2026-09-19T10:00:00Z",
                importedAt,
                "alex@example.com",
                importedAt),
            currentResponse: null,
            isResubmitted: false).IsSuccess.ShouldBeTrue();
        candidate.ApplyReview(CandidateReviewStatus.Shortlisted, null).IsSuccess.ShouldBeTrue();
        if (recordedOutcome == CandidateHireOutcome.Runaway)
        {
            candidate.SetHireOutcome(CandidateHireOutcome.Hired).IsSuccess.ShouldBeTrue();
        }

        candidate.SetHireOutcome(recordedOutcome).IsSuccess.ShouldBeTrue();

        candidate.RefreshScreening(layout, ruleSet).ShouldBeFalse();
        candidate.ScreenedOut.ShouldBeFalse();
        candidate.FiredRules.ShouldBeEmpty();
    }
}