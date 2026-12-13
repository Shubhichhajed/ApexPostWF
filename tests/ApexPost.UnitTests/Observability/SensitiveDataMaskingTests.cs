using ApexPost.Observability.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace ApexPost.UnitTests.Observability;

/// <summary>
/// Proof for OBSERVABILITY.md "What is never logged": tokens, passwords, API keys and personal data are masked
/// before any sink sees them, even when a developer logs them by mistake.
/// </summary>
public sealed class SensitiveDataMaskingTests
{
    private const string Jwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJzdGFmZi0xIn0.c2lnbmF0dXJlLXZhbHVl";

    [Fact]
    public void Log_SensitivePropertyNames_AreMasked()
    {
        // Arrange
        var (logger, sink) = CreateLogger();

        // Act
        logger.Information("Login for {Email} with {Password} and key {ApiKey}", "admin4@apexpost.local", "P@ssw0rd!", "partner-key-123");

        // Assert
        var rendered = sink.Single().RenderMessage();
        Assert.DoesNotContain("admin4@apexpost.local", rendered);
        Assert.DoesNotContain("P@ssw0rd!", rendered);
        Assert.DoesNotContain("partner-key-123", rendered);
        Assert.Contains(SensitiveData.Mask, rendered);
    }

    [Fact]
    public void Log_DestructuredObject_MasksNestedPersonalData()
    {
        // Arrange
        var (logger, sink) = CreateLogger();
        var request = new { TrackingNumber = "APX-10000001", Recipient = new { Name = "Alex Morgan", City = "Springfield" }, RecipientPhone = "+44 20 7946 0958" };

        // Act
        logger.Information("Creating {@Request}", request);

        // Assert
        var logEvent = sink.Single();
        var rendered = logEvent.RenderMessage();
        Assert.Contains("APX-10000001", rendered);
        Assert.DoesNotContain("Alex Morgan", rendered);
        Assert.DoesNotContain("7946", rendered);
    }

    [Fact]
    public void Log_JwtOrSecretInsideFreeText_IsRedacted()
    {
        // Arrange
        var (logger, sink) = CreateLogger();

        // Act
        logger.Warning("Upstream said {Reason}", $"Authorization: Bearer {Jwt} rejected; Server=db;Password=Sup3rSecret;");

        // Assert
        var rendered = sink.Single().RenderMessage();
        Assert.DoesNotContain(Jwt, rendered);
        Assert.DoesNotContain("Sup3rSecret", rendered);
    }

    [Fact]
    public void Log_OrdinaryProperties_AreUnchanged()
    {
        // Arrange
        var (logger, sink) = CreateLogger();

        // Act
        logger.Information("Shipment {TrackingNumber} moved to {Status}", "APX-10000001", "InTransit");

        // Assert
        Assert.Equal("Shipment \"APX-10000001\" moved to \"InTransit\"", sink.Single().RenderMessage());
    }

    [Theory]
    [InlineData("RecipientPhone", true)]
    [InlineData("access_token", true)]
    [InlineData("X-Api-Key", true)]
    [InlineData("ConnectionStrings:DefaultConnection", true)]
    [InlineData("TrackingNumber", false)]
    [InlineData("CorrelationId", false)]
    [InlineData("UserId", false)]
    public void IsSensitiveName_KnownNames(string name, bool expected) =>
        Assert.Equal(expected, SensitiveData.IsSensitiveName(name));

    private static (ILogger Logger, List<LogEvent> Sink) CreateLogger()
    {
        var sink = new CollectingSink();
        var logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.With<SensitiveDataMaskingEnricher>()
            .WriteTo.Sink(sink)
            .CreateLogger();
        return (logger, sink.Events);
    }

    private sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];
        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
