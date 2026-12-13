using ApexPost.Admin.Components;
using ApexPost.Admin.Security;
using ApexPost.Admin.Services;
using ApexPost.Observability;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;

var builder = WebApplication.CreateBuilder(args);

// ---- Logging and telemetry: same conventions as the API, so one trace spans Admin -> API -> SQL ----
builder.AddApexPostObservability("ApexPost.Admin");
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// ---- Blazor: interactive server rendering (the login page is static SSR so it can set the cookie) ----
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, TokenExpiryAuthenticationStateProvider>();

// ---- Authentication: an encrypted, HttpOnly cookie that holds the API's JWT. The JWT never reaches the browser's JavaScript. ----
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "ApexPost.Admin.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.LoginPath = "/login";
        options.LogoutPath = "/account/logout";
        options.AccessDeniedPath = "/login";
        // The cookie never outlives the JWT inside it (ExpiresUtc is set at sign-in), and is never renewed.
        options.SlidingExpiration = false;
        options.Events = AdminCookieEvents.Create();
    });
builder.Services.AddAuthorization();

// ---- The API is the only backend: NSwag typed client over a named HttpClient ----
var apiBaseUrl = ApexApiOptions.ReadBaseUrl(builder.Configuration);
builder.Services.AddHttpClient(ApexApiSession.HttpClientName, client =>
{
    client.BaseAddress = apiBaseUrl;
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("ApexApi:TimeoutSeconds", 15));
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ApexApiSession>();
builder.Services.AddScoped<AdminSignInService>();
builder.Services.AddScoped<ShipmentAdminClient>();

var app = builder.Build();

app.UseApexPostRequestLogging();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseMiddleware<AdminSecurityHeadersMiddleware>();
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseApexPostUserLogContext();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapAccountEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

/// <summary>Entry point (partial so tests can reference the assembly).</summary>
public partial class Program
{
    protected Program()
    {
    }
}
