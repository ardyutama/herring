using Herring.Domain;

namespace Herring.Web.Api;

public static class CustomResults
{
    public static IResult Problem(Error error) =>
        error is ValidationError validationError
            ? TypedResults.ValidationProblem(
                validationError.Errors,
                title: validationError.Code,
                detail: validationError.Message,
                extensions: validationError.Extensions)
            : TypedResults.Problem(
                statusCode: GetStatusCode(error.Type),
                title: error.Code,
                detail: error.Message,
                extensions: error.Extensions);

    private static int GetStatusCode(ErrorType errorType) => errorType switch
    {
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Failure => StatusCodes.Status500InternalServerError,
        _ => StatusCodes.Status400BadRequest
    };
}