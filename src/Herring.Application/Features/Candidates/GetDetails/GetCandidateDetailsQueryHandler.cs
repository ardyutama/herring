using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Domain;
using Herring.Domain.Candidates;
using Microsoft.EntityFrameworkCore;
using Herring.Application.Features.Candidates;

namespace Herring.Application.Features.Candidates.GetDetails;

internal sealed class GetCandidateDetailsQueryHandler(IApplicationDbContext dbContext)
    : IQueryHandler<GetCandidateDetailsQuery, CandidateDetailsResponse>
{
    public async Task<Result<CandidateDetailsResponse>> Handle(
        GetCandidateDetailsQuery query,
        CancellationToken cancellationToken)
    {
        return await CandidateDetailsReader.ReadAsync(
            query.VacancyId,
            query.RoundId,
            query.CandidateId,
            dbContext,
            cancellationToken);
    }
}