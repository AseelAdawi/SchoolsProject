using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Schools.Domain;
using Schools.Infrastructure;

namespace Schools.Web;

public static class AppClaims
{
    public const string School = "school";
    public const string FullName = "full_name";
}

/// <summary>Reads the signed-in user's school from the request, for the database filter.</summary>
public sealed class HttpTenant(IHttpContextAccessor accessor) : ICurrentTenant
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;
    public Guid? SchoolId => Guid.TryParse(User?.FindFirstValue(AppClaims.School), out var id) ? id : null;
    public bool SeesAllSchools => User?.IsInRole(Roles.PlatformOwner) == true;
}

/// <summary>Adds the user's school and name to the sign-in (cookie and token alike).</summary>
public sealed class SchoolClaimsFactory(UserManager<AppUser> users, RoleManager<IdentityRole<Guid>> roles,
    IOptions<IdentityOptions> options) : UserClaimsPrincipalFactory<AppUser, IdentityRole<Guid>>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(AppClaims.FullName, user.FullName));
        if (user.SchoolId is { } school) identity.AddClaim(new Claim(AppClaims.School, school.ToString()));
        return identity;
    }
}

/// <summary>Issues the bearer tokens the mobile apps use.</summary>
public sealed class ApiTokens(string key)
{
    public const string Issuer = "schools";
    public const string Audience = "schools-apps";
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    public string Create(ClaimsPrincipal user)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(Issuer, Audience, user.Claims, expires: DateTime.UtcNow.Add(Lifetime), signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public static class Startup
{
    public static async Task MigrateAndSeedAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SchoolsDbContext>().Database.MigrateAsync();

        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[] { Roles.PlatformOwner, Roles.SchoolAdmin, Roles.Teacher, Roles.Guardian })
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole<Guid>(role));

        // The first platform owner comes from configuration; without it nobody is created.
        var email = configuration["Owner:Email"];
        var password = configuration["Owner:Password"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password)) return;
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        if (await users.FindByEmailAsync(email) is not null) return;
        var owner = new AppUser { UserName = email, Email = email, FullName = configuration["Owner:Name"] ?? "Platform owner" };
        var created = await users.CreateAsync(owner, password);
        if (!created.Succeeded)
            throw new InvalidOperationException("Cannot create the platform owner: " + string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(owner, Roles.PlatformOwner);
    }
}

public static partial class Api
{
    public record LoginRequest(string Email, string Password);

    public static void MapApi(this WebApplication app)
    {
        var api = app.MapGroup("/api").DisableAntiforgery();

        api.MapPost("/auth/login", async (LoginRequest request, UserManager<AppUser> users,
            SignInManager<AppUser> signIn, ApiTokens tokens) =>
        {
            var user = await users.FindByEmailAsync(request.Email ?? "");
            if (user is null || !user.IsActive) return Results.Unauthorized();
            var check = await signIn.CheckPasswordSignInAsync(user, request.Password ?? "", lockoutOnFailure: true);
            if (!check.Succeeded) return Results.Unauthorized();
            var principal = await signIn.CreateUserPrincipalAsync(user);
            return Results.Ok(new { token = tokens.Create(principal), user = Describe(principal) });
        });

        api.MapGet("/me", (ClaimsPrincipal user) => Describe(user)).RequireAuthorization(Bearer());

        // A guardian's own children with their current classes.
        api.MapGet("/guardian/children", async (ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            var userId = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
            return await db.StudentGuardians
                .Where(link => link.Guardian!.UserId == userId)
                .Select(link => new
                {
                    id = link.StudentId,
                    name = link.Student!.FullName,
                    relation = link.Relation,
                    classes = link.Student.Enrollments
                        .Where(e => e.ClassRoom!.AcademicYear!.IsCurrent)
                        .Select(e => new { id = e.ClassRoomId, name = e.ClassRoom!.Name, grade = e.ClassRoom.GradeLevel!.Name }),
                })
                .ToListAsync();
        }).RequireAuthorization(Bearer(Roles.Guardian));

        MapAppApi(api);

        app.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.Redirect("/login");
        });
    }

    /// <summary>Signed in with a bearer token, and in one of the roles when any are given.</summary>
    private static Action<Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder> Bearer(params string[] roles) => policy =>
    {
        policy.AddAuthenticationSchemes(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme).RequireAuthenticatedUser();
        if (roles.Length > 0) policy.RequireRole(roles);
    };

    private static object Describe(ClaimsPrincipal user) => new
    {
        id = user.FindFirstValue(ClaimTypes.NameIdentifier),
        email = user.FindFirstValue(ClaimTypes.Email),
        name = user.FindFirstValue(AppClaims.FullName),
        schoolId = user.FindFirstValue(AppClaims.School),
        roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value),
    };
}
