using System.Net.Http;
using ApexPost.Admin.Services;
using ApexPost.Client.Generated;
using Xunit;

namespace ApexPost.Admin.Tests;

/// <summary>Every failure the generated client can raise becomes a clear message (B3).</summary>
public sealed class ApiErrorMapperTests
{
    private static readonly IReadOnlyDictionary<string, IEnumerable<string>> NoHeaders = new Dictionary<string, IEnumerable<string>>();

    [Fact]
    public void From_ValidationProblemDetails_KeepsFieldErrorsKeyedByFormField()
    {
        // Arrange
        var problem = new ValidationProblemDetails
        {
            Title = "One or more validation errors occurred.",
            Status = 400,
            Errors = new Dictionary<string, ICollection<string>>
            {
                ["RecipientPhone"] = ["Recipient phone must be a valid international number."],
                ["$.weight"] = ["The JSON value could not be converted."]
            }
        };
        var exception = new ApexPostApiException<ValidationProblemDetails>("Bad Request", 400, "{}", NoHeaders, problem,
            new InvalidOperationException("inner"));

        // Act
        var error = ApiErrorMapper.From(exception);

        // Assert
        Assert.True(error.IsValidation);
        Assert.Contains("RecipientPhone", error.FieldErrors.Keys);
        Assert.Contains("Weight", error.FieldErrors.Keys);
    }

    [Theory]
    [InlineData(401, "Unauthorized")]
    [InlineData(403, "Forbidden")]
    [InlineData(404, "Shipment not found")]
    [InlineData(409, "Shipment conflict")]
    public void From_ProblemDetails_KeepsStatusTitleAndDetail(int status, string title)
    {
        // Arrange
        var problem = new ProblemDetails { Status = status, Title = title, Detail = "detail text" };
        var exception = new ApexPostApiException<ProblemDetails>(title, status, "{}", NoHeaders, problem,
            new InvalidOperationException("inner"));

        // Act
        var error = ApiErrorMapper.From(exception);

        // Assert
        Assert.Equal(status, error.Status);
        Assert.Equal(title, error.Title);
        Assert.Equal("detail text", error.Detail);
        Assert.False(error.IsValidation);
    }

    [Fact]
    public void From_UndocumentedStatusWithProblemJson_ReadsTitleAndTraceId()
    {
        var exception = new ApexPostApiException("Bad Gateway", 502,
            """{"title":"Upstream failed","detail":"try later","traceId":"00-abc-01"}""", NoHeaders, new InvalidOperationException("inner"));

        var error = ApiErrorMapper.From(exception);

        Assert.Equal(502, error.Status);
        Assert.Equal("Upstream failed", error.Title);
        Assert.Equal("00-abc-01", error.TraceId);
    }

    [Fact]
    public void From_NonJsonBody_UsesDefaultTitleAndNeverShowsTheRawBody()
    {
        var exception = new ApexPostApiException("Error", 500, "<html>stack trace here</html>", NoHeaders, new InvalidOperationException("inner"));

        var error = ApiErrorMapper.From(exception);

        Assert.Equal("Server error", error.Title);
        Assert.Null(error.Detail);
    }

    [Fact]
    public void From_SessionExpired_Is401()
    {
        var error = ApiErrorMapper.From(new SessionExpiredException());

        Assert.True(error.IsUnauthorized);
    }

    [Fact]
    public void From_ApiUnreachable_Is503WithAHelpfulMessage()
    {
        var error = ApiErrorMapper.From(new HttpRequestException("No connection could be made"));

        Assert.Equal(503, error.Status);
        Assert.Contains("ApexPost.Api", error.Detail);
    }

    [Theory]
    [InlineData("$.recipientPhone", "RecipientPhone")]
    [InlineData("RecipientCity", "RecipientCity")]
    [InlineData("weight", "Weight")]
    [InlineData("", "")]
    public void NormalizeFieldKey_MatchesFormModelPropertyNames(string key, string expected) =>
        Assert.Equal(expected, ApiErrorMapper.NormalizeFieldKey(key));

    [Theory]
    [InlineData(typeof(ApexPostApiException), true)]
    [InlineData(typeof(SessionExpiredException), true)]
    [InlineData(typeof(HttpRequestException), true)]
    [InlineData(typeof(TaskCanceledException), true)]
    [InlineData(typeof(NullReferenceException), false)]
    public void IsApiFailure_OnlyExpectedFailuresAreHandled(Type exceptionType, bool expected)
    {
        var exception = exceptionType == typeof(ApexPostApiException)
            ? new ApexPostApiException("x", 500, string.Empty, NoHeaders, new InvalidOperationException("inner"))
            : (Exception)Activator.CreateInstance(exceptionType)!;

        Assert.Equal(expected, ApiErrorMapper.IsApiFailure(exception));
    }
}
