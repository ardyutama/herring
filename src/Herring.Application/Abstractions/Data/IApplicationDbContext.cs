using Herring.Domain.Candidates;
using Herring.Domain.EmailTemplates;
using Herring.Domain.IntakeRounds;
using Herring.Domain.Vacancies;
using Herring.Domain.Candidates.FormResponses;
using Herring.Domain.Vacancies.FormLayouts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Herring.Application.Abstractions.Data;

public interface IApplicationDbContext
{
    DbSet<Vacancy> Vacancies { get; }
    DbSet<VacancyRequirement> VacancyRequirements { get; }
    DbSet<Candidate> Candidates { get; }
    DbSet<CandidateFormResponse> CandidateFormResponses { get; }
    DbSet<IntakeRound> IntakeRounds { get; }
    DbSet<CandidateRequirementReview> CandidateRequirementReviews { get; }
    DbSet<CvDocument> CvDocuments { get; }
    DbSet<PendingFileDeletion> PendingFileDeletions { get; }
    DbSet<EmailTemplate> EmailTemplates { get; }
    DbSet<FormLayout> FormLayouts { get; }
    DbSet<ScreeningRuleSet> ScreeningRuleSets { get; }

    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    Task<Vacancy?> FindVacancyForUpdateAsync(long id, CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}