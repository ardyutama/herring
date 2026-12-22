using Microsoft.Extensions.Primitives;

namespace Herring.Web.Api;

internal static class SecurityBoundaries
{
    public static IApplicationBuilder UseSecurityBoundaries(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
            context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
            context.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");
            context.Response.Headers.TryAdd("Cross-Origin-Resource-Policy", "same-origin");

            if (!IsSafeMethod(context.Request.Method) &&
                IsCrossOriginRequest(
                    context.Request.Host,
                    context.Request.Headers["Sec-Fetch-Site"],
                    context.Request.Headers.Origin,
                    context.Request.Headers.Referer))
            {
                await Results.Problem(
                    title: "Cross-origin request blocked.",
                    detail: "State-changing requests must originate from the same origin.",
                    statusCode: StatusCodes.Status403Forbidden)
                    .ExecuteAsync(context);
                return;
            }

            await next(context);
        });
    }

    internal static bool IsCrossOriginRequest(
        HostString requestHost,
        StringValues secFetchSite,
        StringValues origin,
        StringValues referer)
    {
        if (secFetchSite.Count > 1 || origin.Count > 1 || referer.Count > 1)
        {
            return true;
        }

        var fetchSiteValue = secFetchSite.Count == 1 ? secFetchSite[0]?.Trim() : null;
        if (!string.IsNullOrEmpty(fetchSiteValue) &&
            !string.Equals(fetchSiteValue, "same-origin", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var originValue = origin.Count == 1 ? origin[0]?.Trim() : null;
        if (!string.IsNullOrEmpty(originValue))
        {
            return !MatchesHost(originValue, requestHost);
        }

        if (string.IsNullOrEmpty(fetchSiteValue))
        {
            var refererValue = referer.Count == 1 ? referer[0]?.Trim() : null;
            if (!string.IsNullOrEmpty(refererValue))
            {
                return !MatchesHost(refererValue, requestHost);
            }
        }

        return false;
    }

    private static bool IsSafeMethod(string method) =>
        HttpMethods.IsGet(method) ||
        HttpMethods.IsHead(method) ||
        HttpMethods.IsOptions(method) ||
        HttpMethods.IsTrace(method);

    private static bool MatchesHost(string rawUri, HostString requestHost)
    {
        if (!requestHost.HasValue ||
            !Uri.TryCreate(rawUri, UriKind.Absolute, out var uri) ||
            (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (!string.Equals(uri.Host, requestHost.Host, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var defaultPort = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            ? 443
            : 80;
        var expectedPort = requestHost.Port ?? defaultPort;
        return uri.Port == expectedPort;
    }
}
