using ApexPost.Observability.Logging;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;

namespace ApexPost.Observability;

/// <summary>
/// Composition helpers so every ApexPost web host logs and traces the same way.
/// Levels, overrides and sinks come from the "Serilog" configuration section; the enrichers and the
/// masking enricher are always added in code so they cannot be switched off by configuration.
/// </summary>
public static class ObservabilityExtensions
{
    /// <summary>Configuration key for the Application Insights connection string (environment variable or user-secrets).</summary>
    public const string ApplicationInsightsKey = "APPLICATIONINSIGHTS_CONNECTION_STRING";

    /// <summary>Optional OTLP endpoint (Jaeger, Aspire dashboard, OpenTelemetry Collector) for local traces and metrics.</summary>
    public const string OtlpEndpointKey = "OpenTelemetry:OtlpEndpoint";

    /// <summary>Adds Serilog (replacing the default providers) and OpenTelemetry tracing/metrics.</summary>
    /// <param name="builder">The web application builder.</param>
    /// <param name="serviceName">service.name in traces, and the Application property in logs.</param>
    /// <param name="activitySources">Custom ActivitySource names to record.</param>
    /// <param name="meters">Custom Meter names to record.</param>
    public static WebApplicationBuilder AddApexPostObservability(this WebApplicationBuilder builder, string serviceName,
        string[]? activitySources = null, string[]? meters = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        // Serilog becomes the only logging pipeline. writeToProviders lets the OpenTelemetry/Azure Monitor
        // logger provider (if registered) receive the already-masked events.
        builder.Logging.ClearProviders();
        builder.Services.AddSerilog((services, configuration) =>
                ConfigureSerilog(configuration, builder.Configuration, serviceName).ReadFrom.Services(services),
            writeToProviders: true);

        builder.AddApexPostTelemetry(serviceName, activitySources ?? [], meters ?? []);
        return builder;
    }

    /// <summary>The shared Serilog configuration. Public so tests can build exactly the same logger.</summary>
    public static LoggerConfiguration ConfigureSerilog(LoggerConfiguration loggerConfiguration, IConfiguration configuration,
        string serviceName)
    {
        ArgumentNullException.ThrowIfNull(loggerConfiguration);
        ArgumentNullException.ThrowIfNull(configuration);

        return loggerConfiguration
            .ReadFrom.Configuration(configuration)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithEnvironmentName()
            .Enrich.WithThreadId()
            .Enrich.WithProperty("Application", serviceName)
            .Enrich.With<ActivityTraceEnricher>()
            // Must stay last: it sees the properties added by every enricher above.
            .Enrich.With<SensitiveDataMaskingEnricher>();
    }

    /// <summary>
    /// Correlation ID first (so even rejected requests are correlated), then one summary event per request.
    /// Call <see cref="UseApexPostUserLogContext"/> after UseAuthentication.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <param name="addCorrelationId">False when the host already has its own correlation middleware (ApexPost.Web).</param>
    public static WebApplication UseApexPostRequestLogging(this WebApplication app, bool addCorrelationId = true)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (addCorrelationId)
            app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0} ms";
            options.GetLevel = GetRequestLogLevel;
            options.EnrichDiagnosticContext = (diagnostics, httpContext) =>
            {
                var (userId, courierId) = UserLogContextMiddleware.ReadIdentifiers(httpContext.User);
                diagnostics.Set("UserId", userId);
                if (courierId is not null)
                    diagnostics.Set("CourierId", courierId);
                diagnostics.Set("EndpointName", httpContext.GetEndpoint()?.DisplayName ?? "(none)");
                // Never the query string, headers, body or client IP: they can carry tokens or personal data.
            };
        });
        return app;
    }

    /// <summary>Adds UserId/CourierId to the log context. Must run after UseAuthentication.</summary>
    public static WebApplication UseApexPostUserLogContext(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseMiddleware<UserLogContextMiddleware>();
        return app;
    }

    /// <summary>Health probes are noise (Verbose); 4xx is Warning; 5xx or an exception is Error.</summary>
    public static LogEventLevel GetRequestLogLevel(HttpContext httpContext, double elapsedMilliseconds, Exception? exception)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        if (exception is not null || httpContext.Response.StatusCode >= StatusCodes.Status500InternalServerError)
            return LogEventLevel.Error;
        if (httpContext.Request.Path.StartsWithSegments("/health"))
            return LogEventLevel.Verbose;
        return httpContext.Response.StatusCode >= StatusCodes.Status400BadRequest
            ? LogEventLevel.Warning
            : LogEventLevel.Information;
    }

    private static void AddApexPostTelemetry(this WebApplicationBuilder builder, string serviceName,
        string[] activitySources, string[] meters)
    {
        var configuration = builder.Configuration;
        var applicationInsights = configuration[ApplicationInsightsKey] ?? configuration["ApplicationInsights:ConnectionString"];
        var useAzureMonitor = !string.IsNullOrWhiteSpace(applicationInsights);
        var otlpEndpoint = configuration[OtlpEndpointKey];

        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(serviceName, serviceVersion: typeof(ObservabilityExtensions).Assembly.GetName().Version?.ToString())
                .AddAttributes([new KeyValuePair<string, object>("deployment.environment", builder.Environment.EnvironmentName)]))
            .WithTracing(tracing =>
            {
                tracing.AddSource(activitySources);
                if (!useAzureMonitor)
                {
                    // The Azure Monitor distro adds these itself; adding them twice would duplicate spans.
                    tracing.AddAspNetCoreInstrumentation(options =>
                            options.Filter = context => !context.Request.Path.StartsWithSegments("/health"))
                        .AddHttpClientInstrumentation()
                        .AddSqlClientInstrumentation();
                }
                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                    tracing.AddOtlpExporter(options => options.Endpoint = new Uri(otlpEndpoint));
            })
            .WithMetrics(metrics =>
            {
                metrics.AddMeter(meters);
                if (!useAzureMonitor)
                    metrics.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation();
                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                    metrics.AddOtlpExporter(options => options.Endpoint = new Uri(otlpEndpoint));
            });

        if (useAzureMonitor)
        {
            // Requests, dependencies (SQL and HTTP), exceptions, logs and metrics go to Application Insights.
            telemetry.UseAzureMonitor(options => options.ConnectionString = applicationInsights);
        }
    }
}
