using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Domain;
using Herring.Domain.Candidates;
using Herring.Domain.Candidates.FormResponses;
using Herring.Domain.EmailTemplates;
using Herring.Domain.IntakeRounds;
using Herring.Domain.Vacancies;
using Herring.Domain.Vacancies.FormLayouts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Herring.Infrastructure;

public sealed class AppDbContext(
    DbContextOptions<AppDbContext> options,
    IDomainEventDispatcher? domainEventDispatcher = null)
    : DbContext(options), IApplicationDbContext
{
    public DbSet<Vacancy> Vacancies => Set<Vacancy>();
    public DbSet<VacancyRequirement> VacancyRequirements => Set<VacancyRequirement>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<CandidateFormResponse> CandidateFormResponses => Set<CandidateFormResponse>();
    public DbSet<IntakeRound> IntakeRounds => Set<IntakeRound>();
    public DbSet<CandidateRequirementReview> CandidateRequirementReviews => Set<CandidateRequirementReview>();
    public DbSet<CvDocument> CvDocuments => Set<CvDocument>();
    public DbSet<PendingFileDeletion> PendingFileDeletions => Set<PendingFileDeletion>();
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();
    public DbSet<FormLayout> FormLayouts => Set<FormLayout>();
    public DbSet<ScreeningRuleSet> ScreeningRuleSets => Set<ScreeningRuleSet>();

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        Database.BeginTransactionAsync(cancellationToken);

    public async Task<Vacancy?> FindVacancyForUpdateAsync(
        long id,
        CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A transaction is required before reading a vacancy for update.");
        }

        return await Vacancies
            .FromSql($"SELECT * FROM vacancy WHERE id = {id} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var trackedEntities = ChangeTracker
            .Entries<Entity>()
            .Where(entry => entry.Entity.DomainEvents.Count > 0)
            .Select(entry => entry.Entity)
            .ToList();
        var domainEvents = trackedEntities
            .SelectMany(entity => entity.DomainEvents)
            .ToArray();

        var result = await base.SaveChangesAsync(cancellationToken);

        foreach (var entity in trackedEntities)
        {
            entity.ClearDomainEvents();
        }

        if (domainEventDispatcher is not null && domainEvents.Length > 0)
        {
            await domainEventDispatcher.DispatchAsync(domainEvents, cancellationToken);
        }

        return result;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.Entity<Vacancy>().Ignore(item => item.DomainEvents);
        modelBuilder.Entity<VacancyRequirement>().Ignore(item => item.DomainEvents);
        modelBuilder.Entity<Candidate>().Ignore(item => item.DomainEvents);
        modelBuilder.Entity<CandidateFormResponse>().Ignore(item => item.DomainEvents);
        modelBuilder.Entity<IntakeRound>().Ignore(item => item.DomainEvents);
        modelBuilder.Entity<CandidateRequirementReview>().Ignore(item => item.DomainEvents);
        modelBuilder.Entity<CvDocument>().Ignore(item => item.DomainEvents);
        modelBuilder.Entity<EmailTemplate>().Ignore(item => item.DomainEvents);
        modelBuilder.Entity<FormLayout>().Ignore(item => item.DomainEvents);
        modelBuilder.Entity<ScreeningRuleSet>().Ignore(item => item.DomainEvents);
    }
}
