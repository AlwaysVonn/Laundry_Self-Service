using System.Text.Json.Serialization;
using LaundrySelfService.Controllers.Api;
using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// The fallback keeps design-time commands (dotnet ef migrations add) working
// without secrets. Runtime requires ConnectionStrings:Default from user-secrets
// or the ConnectionStrings__Default environment variable.
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Database=laundry_self_service;Username=postgres;Password=postgres";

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

if (builder.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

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
