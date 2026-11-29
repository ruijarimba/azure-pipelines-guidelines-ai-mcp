using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace AzurePipelines.Guidelines.Mcp.Host;

internal static class McpOriginValidator
{
    internal static void ValidateConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string? configuredOrigins = configuration["MCP_ALLOWED_ORIGINS"];
        if (configuredOrigins is null)
        {
            return;
        }

        foreach (string value in configuredOrigins.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!TryParseOrigin(value, out _))
            {
                throw new InvalidOperationException("MCP_ALLOWED_ORIGINS must contain only HTTP or HTTPS origins without paths.");
            }
        }
    }

    internal static bool IsAllowed(HttpRequest request, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(configuration);

        if (!request.Headers.TryGetValue("Origin", out Microsoft.Extensions.Primitives.StringValues values))
        {
            return true;
        }

        if (values.Count != 1 || !TryParseOrigin(values[0], out Uri? origin))
        {
            return false;
        }

        string? configuredOrigins = configuration["MCP_ALLOWED_ORIGINS"];
        if (configuredOrigins is not null)
        {
            foreach (string value in configuredOrigins.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (TryParseOrigin(value, out Uri? allowed) && SameOrigin(origin, allowed))
                {
                    return true;
                }
            }
        }

        if (!Uri.TryCreate($"{request.Scheme}://{request.Host}", UriKind.Absolute, out Uri? requestOrigin))
        {
            return false;
        }

        return origin.IsLoopback && requestOrigin.IsLoopback && SameOrigin(origin, requestOrigin);
    }

    private static bool TryParseOrigin(string? value, [NotNullWhen(true)] out Uri? origin)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out Uri? result)
            && (result.Scheme == Uri.UriSchemeHttp || result.Scheme == Uri.UriSchemeHttps)
            && result.AbsolutePath == "/"
            && string.IsNullOrEmpty(result.Query)
            && string.IsNullOrEmpty(result.Fragment)
            && string.IsNullOrEmpty(result.UserInfo))
        {
            origin = result;
            return true;
        }

        origin = null;
        return false;
    }

    private static bool SameOrigin(Uri left, Uri right) =>
        string.Equals(left.Scheme, right.Scheme, StringComparison.OrdinalIgnoreCase)
        && string.Equals(left.IdnHost, right.IdnHost, StringComparison.OrdinalIgnoreCase)
        && left.Port == right.Port;
}
