using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Identity;
using Azure.AI.Projects;
using TrainingArchitect.Client.Services;
using TrainingArchitect.Components;
using TrainingArchitect.Endpoints;
using TrainingArchitect.Models;
using TrainingArchitect.Services;
using TrainingArchitect.Core.Constants;
using Microsoft.AspNetCore.DataProtection;
using TrainingArchitect.Core.Interfaces;
using TrainingArchitect.Core.Services;
using TrainingArchitect.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Azure.Cosmos;
using Microsoft.Identity.Web;
using Syncfusion.Blazor;
using System.Security.Claims;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Key Vault Configuration (production only)
// In development, secrets are set via dotnet user-secrets.
// In production, secrets are stored in Azure Key Vault and loaded here.
// Secret naming: "Section--Key" in KV maps to "Section:Key" in config.
// Example: "Syncfusion--LicenseKey" → configuration["Syncfusion:LicenseKey"]
// Uses System-Assigned Managed Identity in production.
// Requires: Key Vault Secrets User role on the Key Vault for the Managed Identity.
// ---------------------------------------------------------------------------
if (!builder.Environment.IsDevelopment())
{
    var keyVaultUrl = builder.Configuration["KeyVault:Url"];
    if (!string.IsNullOrEmpty(keyVaultUrl))
    {
        builder.Configuration.AddAzureKeyVault(
            new Uri(keyVaultUrl),
            new DefaultAzureCredential());
    }
}

// Register Syncfusion Community License key.
// Set via user-secrets locally: dotnet user-secrets set "Syncfusion:LicenseKey" "..."
// Set via App Service Configuration in production: Syncfusion__LicenseKey
var syncfusionKey = builder.Configuration["Syncfusion:LicenseKey"];
if (!string.IsNullOrWhiteSpace(syncfusionKey)
    && !syncfusionKey.StartsWith("__", StringComparison.Ordinal)
    && !syncfusionKey.StartsWith("@Microsoft.KeyVault(", StringComparison.OrdinalIgnoreCase))
    Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense(syncfusionKey);

// Application Insights
// Automatically tracks requests, dependencies (Cosmos DB, Key Vault, Storage),
// exceptions, and performance metrics.
// Connection string is set via App Service configuration:
// APPLICATIONINSIGHTS_CONNECTION_STRING
// In version 3.x the SDK throws when no connection string is present,
// so we only register it when the value is actually configured.
// Authentication uses DefaultAzureCredential (Managed Identity in production,
// developer identity locally) instead of the instrumentation key.
// Requires: Monitoring Metrics Publisher role on the Application Insights resource.
if (!string.IsNullOrEmpty(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
{
    builder.Services.AddApplicationInsightsTelemetry();
    builder.Services.Configure<Microsoft.ApplicationInsights.Extensibility.TelemetryConfiguration>(config =>
        config.SetAzureTokenCredential(new DefaultAzureCredential()));
}

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();
builder.Services.AddSyncfusionBlazor();
builder.Services.AddHttpContextAccessor();
builder.Services.AddCascadingAuthenticationState();

// Required for GitHub Codespaces and reverse proxy environments:
// Trust only X-Forwarded-Proto and X-Forwarded-Host so ASP.NET Core knows
// the request is HTTPS and the original host. We intentionally do not trust
// X-Forwarded-For here to avoid spoofable client IP handling at app level.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto
        | ForwardedHeaders.XForwardedHost;

    // Keep this limited to one proxy hop to reduce header spoofing risk.
    options.ForwardLimit = 1;

    // Clear default restrictions so the Codespaces proxy host is trusted.
    // For production, prefer restricting origin access to Cloudflare only.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var dataProtectionBuilder = builder.Services.AddDataProtection()
    .SetApplicationName("training-architect");

// Persist DataProtection keys to disk in development so that
// dotnet watch restarts don't invalidate in-flight OIDC correlation cookies.
if (builder.Environment.IsDevelopment())
{
    var keysDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".aspnet", "DataProtection-Keys", "training-architect");
    Directory.CreateDirectory(keysDir);
    dataProtectionBuilder.PersistKeysToFileSystem(new DirectoryInfo(keysDir));
}

builder.Services.AddMicrosoftIdentityWebAppAuthentication(builder.Configuration);

// Use PostConfigure so our settings run AFTER Microsoft.Identity.Web's
// own PostConfigure, which would otherwise override Configure calls.
//
// SameSite=None + SecurePolicy=Always is required in reverse proxy environments
// (production, GitHub Codespaces) where the OIDC callback crosses a site boundary.
// On Windows localhost (direct HTTPS), browser defaults apply — no override needed.
var isReverseProxy = !builder.Environment.IsDevelopment() ||
    Environment.GetEnvironmentVariable("CODESPACES") == "true";

builder.Services.PostConfigure<CookieAuthenticationOptions>(
    CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    });

builder.Services.PostConfigure<OpenIdConnectOptions>(
    OpenIdConnectDefaults.AuthenticationScheme, options =>
    {
        if (isReverseProxy)
        {
            options.NonceCookie.SameSite = SameSiteMode.None;
            options.NonceCookie.SecurePolicy = CookieSecurePolicy.Always;
            options.CorrelationCookie.SameSite = SameSiteMode.None;
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
        }

        // Fix for GitHub Codespaces: ASP.NET Core binds to 127.0.0.1
        // internally but Entra ID only accepts localhost for http URIs.
        // Chain after Microsoft.Identity.Web's existing handler (if any).
        options.Events ??= new OpenIdConnectEvents();
        var existingRedirectHandler = options.Events.OnRedirectToIdentityProvider;
        options.Events.OnRedirectToIdentityProvider = async context =>
        {
            if (existingRedirectHandler != null)
                await existingRedirectHandler(context);

            if (context.ProtocolMessage.RedirectUri?.Contains("127.0.0.1") == true)
            {
                context.ProtocolMessage.RedirectUri =
                    context.ProtocolMessage.RedirectUri
                        .Replace("127.0.0.1", "localhost");
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.DocumentFilter<DatasetOnlyDocumentFilter>();
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("CoachApi", policy =>
    {
        policy
            .WithOrigins(
                "https://localhost:7000",
                "https://localhost:7001",
                "https://127.0.0.1:7000",
                "https://127.0.0.1:7001")
            .WithMethods("POST")
            .WithHeaders("Content-Type", IntervalsHeaders.AthleteId, IntervalsHeaders.ApiKey)
            .AllowCredentials();
    });
});

// Rate limiting configuration to prevent abuse and ensure fair usage.
builder.Services.AddRateLimiter(options =>
{
    // Global rate limiter applied to all incoming requests (100 requests per 10s per IP)
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var clientIp = ResolveClientIp(httpContext) ?? "unknown-ip";
        return RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: clientIp,
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromSeconds(10),
                SegmentsPerWindow = 5,
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

    // Endpoint-specific policy for the /api/coach endpoint
    options.AddPolicy("coach", httpContext =>
        RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: ResolveCoachRateLimitKey(httpContext),
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 6,
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.Headers["Retry-After"] = "10";

        var logger = context.HttpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("RateLimiting");

        var clientIp = ResolveClientIp(context.HttpContext) ?? "unknown-ip";
        var path = context.HttpContext.Request.Path;

        logger.LogWarning("Rate limit exceeded for IP {ClientIp} on path {Path}", clientIp, path);

        await Task.CompletedTask;
    };
});

static string ResolveCoachRateLimitKey(HttpContext context)
{
    var clientIp = ResolveClientIp(context) ?? "unknown-ip";
    var athleteId = context.Request.Headers[IntervalsHeaders.AthleteId].ToString();

    if (string.IsNullOrWhiteSpace(athleteId))
    {
        athleteId = "unknown-athlete";
    }
    else
    {
        athleteId = athleteId.Trim();
    }

    return $"{clientIp}|{athleteId}";
}

static string? ResolveClientIp(HttpContext context)
{
    var cfConnectingIp = context.Request.Headers["CF-Connecting-IP"].ToString();
    if (!string.IsNullOrWhiteSpace(cfConnectingIp)
        && !string.IsNullOrWhiteSpace(context.Request.Headers["CF-Ray"].ToString())
        && IPAddress.TryParse(cfConnectingIp, out _))
    {
        return cfConnectingIp.Trim();
    }

    return context.Connection.RemoteIpAddress?.ToString();
}


// Cosmos DB client (singleton, thread-safe)
// Authentication via DefaultAzureCredential:
//   - locally: Azure CLI credentials (az login)
//   - production: System-Assigned Managed Identity
builder.Services.AddSingleton(sp =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    return new CosmosClient(
        cfg["CosmosDb:EndpointUri"]!,
        new DefaultAzureCredential(),
        new CosmosClientOptions
        {
            SerializerOptions = new CosmosSerializationOptions
            {
                PropertyNamingPolicy = CosmosPropertyNamingPolicy.CamelCase
            }
        });
});

builder.Services.AddSingleton(sp =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    var endpoint = cfg["FoundryProjectEndpoint"]
        ?? throw new InvalidOperationException("Configuration key 'FoundryProjectEndpoint' is required.");

    // The 100 s default network timeout aborts long plan generations and retries them from scratch.
    var options = new AIProjectClientOptions
    {
        NetworkTimeout = TimeSpan.FromMinutes(10)
    };

    return new AIProjectClient(
        endpoint: new Uri(endpoint),
        tokenProvider: new DefaultAzureCredential(),
        options: options);
});

// Repositories
builder.Services.AddSingleton<IAthleteRepository, AthleteRepository>();
builder.Services.AddSingleton<ILevelRepository, LevelRepository>();
builder.Services.AddSingleton<IArticleRepository, ArticleRepository>();
builder.Services.AddSingleton<IProjectRepository, ProjectRepository>();
builder.Services.AddSingleton<IAboutRepository, AboutRepository>();
builder.Services.AddSingleton<IFaqRepository, FaqRepository>();
builder.Services.AddSingleton<IUsageCounterRepository, UsageCounterRepository>();
builder.Services.AddHostedService<GlobalUsageCounterRefreshService>();

builder.Services.AddScoped<IOwnerService, OwnerService>();
builder.Services.AddScoped<IAthleteDataService, McpAthleteDataService>();

// MCP tool calls can run for several minutes. The default HttpClient timeout of 100s
// aborts the TLS read mid-call and surfaces as TaskCanceledException, so the per-call
// deadline is enforced by McpAthleteDataService instead.
builder.Services.AddHttpClient(McpAthleteDataService.HttpClientName, client =>
    {
        client.Timeout = Timeout.InfiniteTimeSpan;
    })
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
        ConnectTimeout = TimeSpan.FromSeconds(30),
        KeepAlivePingDelay = TimeSpan.FromSeconds(30),
        KeepAlivePingTimeout = TimeSpan.FromSeconds(15),
        KeepAlivePingPolicy = HttpKeepAlivePingPolicy.WithActiveRequests,
        EnableMultipleHttp2Connections = true
    });

builder.Services.AddScoped<ICoachingAgent, FoundryCoachingAgent>();
builder.Services.AddScoped<IPlanValidator, TssPlanValidator>();
builder.Services.AddScoped<IPlanOrchestrator, PlanOrchestrator>();

// The /coach page is an InteractiveWebAssembly route, but the server still
// needs to construct the component endpoint pipeline and resolve injected
// services. Register the client-side scoped services here to avoid 500 errors
// during initial route handling.
builder.Services.AddScoped<ICredentialStore, ServerCredentialStore>();
builder.Services.AddScoped<IAthleteSession, ServerAthleteSession>();
builder.Services.AddScoped<CoachPageState>();

// Training Architect stubs — replace with real implementations once the
// orchestration layer is connected.
// IAuthContext: resolved server-side; tier must never come from client input.
// TODO: Replace StubAuthContext with an OIDC + entitlement-store backed implementation.
builder.Services.AddScoped<IAuthContext, StubAuthContext>();
// TODO: Replace StubChatService with the AI orchestration pipeline.
builder.Services.AddScoped<IChatService, StubChatService>();

// ClientConfig must be available in server-side DI for Blazor WASM prerender.
// The WASM client fetches this at startup via /api/config; during SSR prerender
// the server resolves the same values directly from IConfiguration.
builder.Services.AddSingleton(sp =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    var blobEndpoint = cfg["Storage:BlobEndpoint"] ?? string.Empty;
    return new TrainingArchitect.Client.Models.ClientConfig
    {
        SyncfusionLicenseKey = cfg["Syncfusion:LicenseKey"] ?? string.Empty,
        ImageContainerUrl = blobEndpoint.TrimEnd('/') + "/images/"
    };
});

var app = builder.Build();

var siteUrlValue = builder.Configuration["SiteUrl"];
Uri? canonicalSiteUri = null;

if (!string.IsNullOrWhiteSpace(siteUrlValue)
    && !siteUrlValue.StartsWith("__", StringComparison.Ordinal)
    && Uri.TryCreate(siteUrlValue, UriKind.Absolute, out var parsedSiteUri))
{
    canonicalSiteUri = parsedSiteUri;
}

var websiteSlotName = builder.Configuration["WEBSITE_SLOT_NAME"]
    ?? Environment.GetEnvironmentVariable("WEBSITE_SLOT_NAME");

var isProductionSlot = string.IsNullOrWhiteSpace(websiteSlotName)
    || string.Equals(websiteSlotName.Trim(), "production", StringComparison.OrdinalIgnoreCase);

// Configure the HTTP request pipeline.

// Must be first in the pipeline so all subsequent middleware
// (including HTTPS redirect and authentication) sees the correct scheme.
app.UseForwardedHeaders();

// Enforce canonical production host for SEO and avoid indexing the
// *.azurewebsites.net origin. Canonical target comes from SiteUrl config.
app.Use(async (context, next) =>
{
    if (!isProductionSlot || canonicalSiteUri is null)
    {
        await next();
        return;
    }

    var requestHost = context.Request.Host.Host.Trim().TrimEnd('.');
    var canonicalHost = canonicalSiteUri.Host.Trim().TrimEnd('.');

    if (string.Equals(requestHost, canonicalHost, StringComparison.OrdinalIgnoreCase))
    {
        await next();
        return;
    }

    // Redirect only Azure App Service default hostnames in the production slot.
    // This keeps staging and custom domains untouched.
    if (!requestHost.EndsWith(".azurewebsites.net", StringComparison.OrdinalIgnoreCase))
    {
        await next();
        return;
    }

    var target = $"{canonicalSiteUri.Scheme}://{canonicalSiteUri.Authority}{context.Request.Path}{context.Request.QueryString}";
    context.Response.Redirect(target, permanent: true);
    return;
});

// Internet-facing apps receive constant automated path probing
// (e.g., /.env, /phpmyadmin, /wp-admin). Return 204 early to keep
// telemetry noise and alert floods under control.
var suppressedProbePathFragments = new[]
{
    "/.env",
    "/wp-",
    "/wordpress",
    "/phpmyadmin",
    "/cgi-bin",
    "/server-status",
    "/.git",
    "/boaform",
    "/actuator",
    "/jenkins",
    "/webhook-test/",
    "/var/task/",
    "/src/config/",
    "/s3.key"
};

app.Use(async (context, next) =>
{
    var requestPath = context.Request.Path.Value ?? string.Empty;
    if (suppressedProbePathFragments.Any(fragment =>
        requestPath.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
    {
        context.Response.StatusCode = StatusCodes.Status204NoContent;
        return;
    }

    await next();
});

// Normalize 127.0.0.1 → localhost so the OIDC correlation cookie
// is set and sent back with the same host in both the login request
// and the Entra ID callback. Without this, the browser stores the
// cookie for 127.0.0.1 but the callback arrives at localhost (or
// vice versa), causing "Correlation failed".
app.Use(async (context, next) =>
{
    if (context.Request.Host.Host == "127.0.0.1")
    {
        context.Request.Host = new HostString(
            "localhost",
            context.Request.Host.Port ?? 5000);
    }
    await next();
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute(
        "/not-found",
        createScopeForStatusCodePages: true));

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var enableSwagger = app.Environment.IsDevelopment() || app.Environment.IsProduction();

if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Training Architect API v1");
    });
}

app.UseAntiforgery();

// blazor.web.js (even in Release builds) dynamically imports the Hot Reload
// bridge module. In production the file doesn't exist → 404 → unhandled
// promise rejection → WASM never activates on Safari / Edge (Mac).
// Return an empty JS module so the import() resolves cleanly.
app.MapGet("/_content/Microsoft.DotNet.HotReload.WebAssembly.Browser/{**rest}",
    () => Results.Content(string.Empty, "application/javascript"))
    .AllowAnonymous();

app.MapSitemapEndpoints();

app.MapGet("/logout", () =>
    Results.SignOut(
        new AuthenticationProperties { RedirectUri = "/" },
        [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]))
    .AllowAnonymous();

app.MapStaticAssets().DisableRateLimiting();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(TrainingArchitect.Client._Imports).Assembly);

// User info endpoint for WASM auth state
app.MapGet("/api/user", (HttpContext context) =>
{
    if (context.User.Identity?.IsAuthenticated != true)
        return Results.Ok(new UserInfo { IsAuthenticated = false });

    var roles = context.User.Claims
        .Where(c => c.Type is ClaimTypes.Role or "roles")
        .Select(c => c.Value)
        .Distinct()
        .ToList();

    return Results.Ok(new UserInfo
    {
        IsAuthenticated = true,
        Name = context.User.Identity.Name ?? string.Empty,
        Roles = roles
    });
}).AllowAnonymous();

// Admin API endpoints (require SiteAdmin role; called by WASM client)
app.MapAboutEndpoints();
app.MapFaqEndpoints();
app.MapProjectEndpoints();
app.MapArticleEndpoints();
app.MapAdminEndpoints();
app.MapImageEndpoints();
app.MapAthleteDataEndpoints();
app.MapCoachEndpoints();
app.MapFeedbackEndpoints();

// Client config endpoint (non-sensitive values for WASM startup)
app.MapConfigEndpoints();

// Login: redirect to Microsoft login
app.MapGet("/login", (string? returnUrl) =>
{
    var redirectUri = string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl;
    return Results.Challenge(
        new AuthenticationProperties { RedirectUri = redirectUri },
        [OpenIdConnectDefaults.AuthenticationScheme]);
});

// Logout: sign out locally and from Azure AD
app.MapPost("/logout", async (HttpContext context) =>
{
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    await context.SignOutAsync(OpenIdConnectDefaults.AuthenticationScheme,
        new AuthenticationProperties { RedirectUri = "/" });
});

// Lightweight health endpoint used by CI/CD slot validation and swap workflows.
app.MapGet("/health", () =>
    Results.Ok(new
    {
        status = "Healthy",
        timestampUtc = DateTime.UtcNow
    }))
    .AllowAnonymous();

app.Run();

internal sealed class DatasetOnlyDocumentFilter : IDocumentFilter
{
    private static readonly string[] IncludedPaths =
    [
        "/api/dataset",
        "/api/validate",
        "/api/upload"
    ];

    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        var datasetOperations = swaggerDoc.Paths
            .Where(path => IncludedPaths.Any(includedPath => path.Key.StartsWith(includedPath, StringComparison.OrdinalIgnoreCase)))
            .ToDictionary(path => path.Key, path => path.Value);

        swaggerDoc.Paths = new OpenApiPaths();
        foreach (var item in datasetOperations)
        {
            swaggerDoc.Paths[item.Key] = item.Value;
        }

        swaggerDoc.Components = new OpenApiComponents();
        swaggerDoc.SecurityRequirements.Clear();
    }
}
