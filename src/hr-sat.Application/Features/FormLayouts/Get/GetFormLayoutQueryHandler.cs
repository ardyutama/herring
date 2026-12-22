using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Domain;
using Herring.Domain.Vacancies;
using Herring.Domain.Vacancies.FormLayouts;
using Microsoft.EntityFrameworkCore;

namespace Herring.Application.Features.FormLayouts.Get;

internal sealed class GetFormLayoutQueryHandler(IApplicationDbContext dbContext)
    : IQueryHandler<GetFormLayoutQuery, FormLayoutResponse>
{
    public async Task<Result<FormLayoutResponse>> Handle(
        GetFormLayoutQuery query,
        CancellationToken cancellationToken)
    {
        var layout = await dbContext.FormLayouts
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.VacancyId == query.VacancyId,
                cancellationToken);
        return layout is null
            ? Result<FormLayoutResponse>.Failure(FormLayoutErrors.NotFound(query.VacancyId))
            : FormLayoutResponse.From(layout);
    }
}