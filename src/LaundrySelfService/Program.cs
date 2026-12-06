using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using LaundrySelfService.Controllers.Api;
using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// The fallback keeps design-time commands (dotnet ef migrations add) working
// without secrets. Runtime requires ConnectionStrings:Default from user-secrets
// or the ConnectionStrings__Default environment variable.
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Database=laundry_self_service;Username=postgres;Password=postgres";

// MonsterASP/IIS terminates TLS in front of the app. When an extra reverse proxy
// sits ahead of the site, set ReverseProxy:Enabled=true so the forwarded scheme,
// host and client IP are applied to the request. The switch is explicit because
// trusting arbitrary X-Forwarded-* headers would let clients spoof their IP and
// bypass the login throttle and rate limiter.
if (builder.Configuration.GetValue<bool>("ReverseProxy:Enabled"))
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders =
            ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure())
    .UseSnakeCaseNamingConvention());

builder.Services.AddScoped<IClock, AppClock>();
builder.Services.AddScoped<PricingService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<TransactionService>();
builder.Services.AddScoped<MachineService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<AvailabilityService>();
builder.Services.AddSingleton<IQrCodeService, QrCodeService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<LoginThrottle>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.LogoutPath = "/logout";
        options.AccessDeniedPath = "/akses-ditolak";
        options.Cookie.Name = "LaundrySelfService.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;

        // API clients must receive JSON status responses, not redirects to the login page.
        options.Events.OnRedirectToLogin = async context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Tidak terautentikasi",
                    Detail = "Silakan login terlebih dahulu.",
                    Instance = context.Request.Path
                });
                return;
            }

            context.Response.Redirect(context.RedirectUri);
        };

        options.Events.OnRedirectToAccessDenied = async context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Akses ditolak",
                    Detail = "Anda tidak memiliki izin untuk mengakses endpoint ini.",
                    Instance = context.Request.Path
                });
                return;
            }

            context.Response.Redirect(context.RedirectUri);
        };
    });

builder.Services.AddAuthorization(options =>
{
    // Everything requires a signed-in user unless the endpoint allows anonymous access.
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Public read endpoints (availability and status lookup) are anonymous, so
    // cap each client IP at 60 requests per minute to stop scraping loops.
    options.AddPolicy("public-read", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.OnRejected = async (context, ct) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        if (context.HttpContext.Request.Path.StartsWithSegments("/api"))
        {
            await context.HttpContext.Response.WriteAsJsonAsync(
                new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Terlalu banyak permintaan",
                    Detail = "Coba lagi sebentar lagi.",
                    Instance = context.HttpContext.Request.Path
                },
                options: null,
                contentType: "application/problem+json",
                cancellationToken: ct);
        }
    };
});

builder.Services.AddScoped<ApiExceptionFilter>();
builder.Services
    .AddControllersWithViews()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Laundry Self-Service API",
        Version = "v1",
        Description = "REST API untuk sistem manajemen laundry swalayan."
    });

    // Only document REST endpoints, never the MVC views.
    options.DocInclusionPredicate((_, api) =>
        api.RelativePath is not null &&
        api.RelativePath.StartsWith("api/v1", StringComparison.OrdinalIgnoreCase));
});

var app = builder.Build();

// Must be the first middleware so every later component sees the real scheme
// and client address when the app runs behind a proxy.
if (builder.Configuration.GetValue<bool>("ReverseProxy:Enabled"))
{
    app.UseForwardedHeaders();
}

if (builder.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    var seedDemo = builder.Configuration.GetValue<bool>("SeedDemo");
    var clock = scope.ServiceProvider.GetRequiredService<IClock>();
    await DbSeeder.SeedAsync(db, seedDemo, clock.Now);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

// Baseline hardening headers for every response, including static files.
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";
    headers["Cross-Origin-Opener-Policy"] = "same-origin";
    headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
        "font-src 'self' data: https://cdn.jsdelivr.net; " +
        "img-src 'self' data:; " +
        "connect-src 'self'; " +
        "frame-ancestors 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'";

    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Laundry Self-Service API v1");
    options.DocumentTitle = "Laundry Self-Service API";
});

app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute("/not-found"));

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Anonymous liveness probe for monitoring and deployment smoke tests.
app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
{
    try
    {
        if (await db.Database.CanConnectAsync(ct))
        {
            return Results.Ok(new { status = "healthy", database = "connected" });
        }
    }
    catch
    {
        // Reported below as an unhealthy response.
    }

    return Results.Json(
        new { status = "unhealthy", database = "disconnected" },
        statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.Run();

public partial class Program;
