using hr_sat.Application.Abstractions.Data;
using hr_sat.Application.Features.Candidates.Shared;
using hr_sat.Application.Features.Candidates.UpdateOutcome;
using hr_sat.Application.Features.Candidates.UpdateReview;
using hr_sat.Domain;
using hr_sat.Domain.Candidates;
using Shouldly;
using Xunit;

namespace hr_sat.Tests.Candidates;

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
}