using System.Text.Json;
using ApexPost.Client.Generated;
using ApiProblem = ApexPost.Client.Generated.ProblemDetails;
using ApiValidationProblem = ApexPost.Client.Generated.ValidationProblemDetails;

namespace ApexPost.Admin.Services;

/// <summary>A failed API call, reduced to what the UI needs to show.</summary>
public sealed record ApiError(int Status, string Title, string? Detail, IReadOnlyDictionary<string, string[]> FieldErrors, string? TraceId)
{
    public static readonly IReadOnlyDictionary<string, string[]> NoFieldErrors = new Dictionary<string, string[]>();

    public bool IsValidation => Status == 400 && FieldErrors.Count > 0;
    public bool IsUnauthorized => Status == 401;
    public bool IsForbidden => Status == 403;
    public bool IsNotFound => Status == 404;
    public bool IsConflict => Status == 409;
}

/// <summary>
/// Converts what the generated client throws into an <see cref="ApiError"/>:
/// ValidationProblemDetails (400 with field errors), ProblemDetails (401/403/404/409/429/5xx), a non-JSON
/// error body, an expired session, or the API being unreachable / timing out.
/// </summary>
public static class ApiErrorMapper
{
    /// <summary>True for every exception type this mapper understands (anything else is a bug and should surface).</summary>
    public static bool IsApiFailure(Exception exception) =>
        exception is ApexPostApiException or SessionExpiredException or HttpRequestException or TaskCanceledException;

    public static ApiError From(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception switch
        {
            ApexPostApiException<ApiValidationProblem> validation => FromValidation(validation.StatusCode, validation.Result),
            ApexPostApiException<ApiProblem> problem => FromProblem(problem.StatusCode, problem.Result),
            ApexPostApiException other => FromRawBody(other.StatusCode, other.Response),
            SessionExpiredException expired => new ApiError(401, "Session expired", expired.Message, ApiError.NoFieldErrors, null),
            TaskCanceledException => new ApiError(504, "The API did not respond in time",
                "The request timed out. Check that ApexPost.Api is running and try again.", ApiError.NoFieldErrors, null),
            HttpRequestException => new ApiError(503, "The API is unreachable",
                "ApexPost.Api could not be reached. Check that it is running and that its HTTPS certificate is trusted.", ApiError.NoFieldErrors, null),
            _ => new ApiError(500, "Unexpected error", exception.Message, ApiError.NoFieldErrors, null)
        };
    }

    /// <summary>Default heading for a status code when the API sent no title.</summary>
    public static string DefaultTitle(int status) => status switch
    {
        400 => "The request was not valid",
        401 => "Session expired",
        403 => "Not allowed",
        404 => "Not found",
        409 => "Conflict",
        415 => "Unsupported request format",
        429 => "Too many requests",
        >= 500 => "Server error",
        _ => $"Request failed ({status})"
    };

    private static ApiError FromValidation(int status, ApiValidationProblem? problem)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        if (problem?.Errors is not null)
        {
            foreach (var (key, messages) in problem.Errors)
                errors[NormalizeFieldKey(key)] = messages?.ToArray() ?? [];
        }

        return new ApiError(status, problem?.Title ?? DefaultTitle(status), problem?.Detail, errors,
            ReadTraceId(problem?.AdditionalProperties));
    }

    private static ApiError FromProblem(int status, ApiProblem? problem)
    {
        if (problem is null)
            return new ApiError(status, DefaultTitle(status), null, ApiError.NoFieldErrors, null);

        var effectiveStatus = problem.Status ?? status;
        var title = string.IsNullOrWhiteSpace(problem.Title) ? DefaultTitle(effectiveStatus) : problem.Title;
        return new ApiError(effectiveStatus, title, problem.Detail, ApiError.NoFieldErrors, ReadTraceId(problem.AdditionalProperties));
    }

    /// <summary>Error bodies the contract does not describe (for example a 502 from a proxy) may still be ProblemDetails JSON.</summary>
    private static ApiError FromRawBody(int status, string? body)
    {
        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    var title = root.TryGetProperty("title", out var t) ? t.GetString() : null;
                    var detail = root.TryGetProperty("detail", out var d) ? d.GetString() : null;
                    var traceId = root.TryGetProperty("traceId", out var id) ? id.GetString() : null;
                    return new ApiError(status, title ?? DefaultTitle(status), detail, ApiError.NoFieldErrors, traceId);
                }
            }
            catch (JsonException)
            {
                // Not JSON: fall through to the generic message. The raw body is never shown to the user.
            }
        }

        return new ApiError(status, DefaultTitle(status), null, ApiError.NoFieldErrors, null);
    }

    /// <summary>"$.recipientPhone" or "RecipientPhone" or "Scans[0].Notes" -> a key matched case-insensitively to a form field.</summary>
    public static string NormalizeFieldKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return string.Empty;
        var trimmed = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        return trimmed.Length > 0 ? char.ToUpperInvariant(trimmed[0]) + trimmed[1..] : trimmed;
    }

    /// <summary>Generic so it works whatever nullability the generator gives the extension-data dictionary.</summary>
    private static string? ReadTraceId<TValue>(IDictionary<string, TValue>? additional) =>
        additional is not null && additional.TryGetValue("traceId", out var value) ? value?.ToString() : null;
}
