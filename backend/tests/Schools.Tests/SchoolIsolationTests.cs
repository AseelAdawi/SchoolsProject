using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Schools.Domain;
using Schools.Infrastructure;

namespace Schools.Tests;

/// <summary>Runs the real application against the local test database (schools_test), emptied first.</summary>
public sealed class TestApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Connection = "Host=127.0.0.1;Port=5544;Database=schools_test;Username=schools";
    public Guid SchoolA, SchoolB;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", Connection);
        builder.UseSetting("Jwt:Key", "test-only-signing-key-0123456789-abcdefghij");
    }

    public SchoolsDbContext Db(ICurrentTenant tenant) =>
        new(new DbContextOptionsBuilder<SchoolsDbContext>().UseNpgsql(Connection).Options, tenant);

    public async Task InitializeAsync()
    {
        await using (var db = Db(FixedTenant.Platform))
            await db.Database.EnsureDeletedAsync();
        _ = Server;     // starts the application, which creates the schema and the roles

        await using var platform = Db(FixedTenant.Platform);
        var a = new School { Name = "School A" };
        var b = new School { Name = "School B" };
        platform.Schools.AddRange(a, b);
        platform.Students.Add(new Student { FullName = "Student of A", SchoolId = a.Id });
        platform.Students.Add(new Student { FullName = "Student of B", SchoolId = b.Id });
        await platform.SaveChangesAsync();
        (SchoolA, SchoolB) = (a.Id, b.Id);

        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        foreach (var (email, school, role) in new[] { ("admin-a@test.local", a.Id, Roles.SchoolAdmin), ("parent-b@test.local", b.Id, Roles.Guardian) })
        {
            var user = new AppUser { UserName = email, Email = email, FullName = email, SchoolId = school };
            Assert.True((await users.CreateAsync(user, "password-1")).Succeeded);
            await users.AddToRoleAsync(user, role);
        }

        // The guardian of school B has one child there.
        var parent = await users.FindByEmailAsync("parent-b@test.local");
        var child = await platform.Students.SingleAsync(s => s.SchoolId == b.Id);
        var guardian = new Guardian { FullName = "Parent of B", SchoolId = b.Id, UserId = parent!.Id };
        platform.StudentGuardians.Add(new StudentGuardian { SchoolId = b.Id, Student = child, Guardian = guardian, Relation = "father" });
        await platform.SaveChangesAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;
}

public class SchoolIsolationTests(TestApp app) : IClassFixture<TestApp>
{
    [Fact]
    public async Task A_school_sees_only_its_own_rows()
    {
        await using var a = app.Db(new FixedTenant(app.SchoolA));
        Assert.Equal(["Student of A"], await a.Students.Select(s => s.FullName).ToListAsync());

        await using var platform = app.Db(FixedTenant.Platform);
        Assert.Equal(2, await platform.Students.CountAsync());

        await using var nobody = app.Db(FixedTenant.Nobody);
        Assert.Equal(0, await nobody.Students.CountAsync());
    }

    [Fact]
    public async Task A_new_row_gets_the_users_school_and_cannot_be_written_into_another()
    {
        await using var a = app.Db(new FixedTenant(app.SchoolA));
        var teacher = new Teacher { FullName = "Teacher of A" };
        a.Teachers.Add(teacher);
        await a.SaveChangesAsync();
        Assert.Equal(app.SchoolA, teacher.SchoolId);

        a.Teachers.Add(new Teacher { FullName = "Smuggled", SchoolId = app.SchoolB });
        await Assert.ThrowsAsync<InvalidOperationException>(() => a.SaveChangesAsync());
    }

    [Fact]
    public async Task The_apps_sign_in_with_a_token_that_carries_the_school()
    {
        var client = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me")).StatusCode);

        var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email = "admin-a@test.local", password = "wrong-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        var me = await SignInAsync(client, "admin-a@test.local");
        Assert.Equal(app.SchoolA.ToString(), me.GetProperty("schoolId").GetString());
        Assert.Equal(Roles.SchoolAdmin, me.GetProperty("roles")[0].GetString());

        // A school administrator is not a guardian.
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/guardian/children")).StatusCode);
    }

    [Fact]
    public async Task A_guardian_gets_only_their_own_children()
    {
        var client = app.CreateClient();
        await SignInAsync(client, "parent-b@test.local");
        var children = await client.GetFromJsonAsync<JsonElement>("/api/guardian/children");
        Assert.Equal(1, children.GetArrayLength());
        Assert.Equal("Student of B", children[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task The_dashboard_asks_visitors_to_sign_in()
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/students");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/login", response.Headers.Location!.PathAndQuery);
    }

    /// <summary>Signs the client in and returns what /api/me says about the user.</summary>
    private static async Task<JsonElement> SignInAsync(HttpClient client, string email)
    {
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "password-1" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.GetFromJsonAsync<JsonElement>("/api/me");
    }
}
