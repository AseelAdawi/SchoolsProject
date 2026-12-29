using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Schools.Domain;
using Schools.Infrastructure;
using Schools.Web;
using Schools.Web.Components;

var builder = WebApplication.CreateBuilder(args);

var defaultConnection = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
// Render runs the migration process separately before the web process. Neon
// recommends the direct endpoint for migrations and the pooled endpoint for
// normal application traffic, so allow the two connection strings to differ.
var connection = NormalizePostgresConnectionString(
    args.Contains("--migrate")
        ? builder.Configuration.GetConnectionString("Migration") ?? defaultConnection
        : defaultConnection
);
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrEmpty(jwtKey) || jwtKey.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be configured with at least 32 characters.");

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentTenant, HttpTenant>();
builder.Services.AddDbContext<SchoolsDbContext>(o => o.UseNpgsql(connection));

builder.Services.AddIdentity<AppUser, IdentityRole<Guid>>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequireUppercase = false;
        o.Lockout.MaxFailedAccessAttempts = 8;
    })
    .AddEntityFrameworkStores<SchoolsDbContext>()
    .AddClaimsPrincipalFactory<SchoolClaimsFactory>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/login";
    // A signed-in user who opens a page that is not theirs goes back to their home page.
    o.AccessDeniedPath = "/";
    o.ExpireTimeSpan = TimeSpan.FromHours(12);
    o.SlidingExpiration = true;
});

// The mobile apps sign in through /api and send a bearer token; the dashboard uses the cookie.
builder.Services.AddAuthentication().AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = ApiTokens.Issuer,
        ValidateAudience = true,
        ValidAudience = ApiTokens.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromMinutes(1),
    };
});
builder.Services.AddAuthorization();
// On a developer's machine the app also runs in a browser, from another address.
builder.Services.AddCors(o => o.AddPolicy("apps", p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddSingleton(new ApiTokens(jwtKey));
builder.Services.AddHostedService<ReminderService>();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddRazorComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
// Error pages are for the dashboard; the apps get the bare status code from /api.
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api"),
    dashboard => dashboard.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true));

if (app.Environment.IsDevelopment()) app.UseCors("apps");
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "schools" }));
app.MapStaticAssets();
app.MapRazorComponents<App>();
app.MapApi();
app.MapStudentImport();
app.MapStudentExport();

// The schema is updated on start only on a developer's machine and in tests;
// production is migrated deliberately with `--migrate`.
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing") || args.Contains("--migrate"))
    await Startup.MigrateAndSeedAsync(app.Services, app.Configuration);
if (args.Contains("--migrate")) return;
// A whole school to try things with; never on a real installation.
if (args.Contains("--seed-demo"))
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("--seed-demo is for a developer's machine only.");
    await DemoSeed.RunAsync(app.Services);
    return;
}

app.Run();

static string NormalizePostgresConnectionString(string raw)
{
    var value = raw.Trim();
    if (value.StartsWith("psql ", StringComparison.OrdinalIgnoreCase))
        value = value[5..].Trim();
    if (value.Length >= 2 &&
        ((value[0] == '\'' && value[^1] == '\'') ||
         (value[0] == '"' && value[^1] == '"')))
        value = value[1..^1].Trim();
    if (value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase))
        value = "postgresql://" + value["postgres://".Length..];

    if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
        (uri.Scheme != "postgresql" && uri.Scheme != "postgres"))
    {
        if (value.Contains("://", StringComparison.Ordinal))
            throw new InvalidOperationException(
                "ConnectionStrings:Default must be a PostgreSQL URL or an Npgsql key-value connection string.");
        return value;
    }

    var separator = uri.UserInfo.IndexOf(':');
    if (separator <= 0)
        throw new InvalidOperationException("The PostgreSQL URL must include a username and password.");

    var username = Uri.UnescapeDataString(uri.UserInfo[..separator]);
    var password = Uri.UnescapeDataString(uri.UserInfo[(separator + 1)..]);
    var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));

    var npgsql = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.IsDefaultPort ? 5432 : uri.Port,
        Database = database,
        Username = username,
        Password = password,
        SslMode = SslMode.Require,
    };

    return npgsql.ConnectionString;
}

public partial class Program;
