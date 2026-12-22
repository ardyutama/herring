namespace Herring.Web.Api;

public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}