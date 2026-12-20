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
using Schools.Web;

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
        Assert.Equal(2, await platform.Students.CountAsync(s => s.SchoolId == app.SchoolA || s.SchoolId == app.SchoolB));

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

    [Fact]
    public async Task Every_dashboard_page_opens_for_the_school_administrator_with_data_in_it()
    {
        // One of everything in school A, so each page runs its queries on real rows.
        await using (var a = app.Db(new FixedTenant(app.SchoolA)))
        {
            var year = new AcademicYear { Name = "2026/2027", StartsOn = new(2026, 9, 1), EndsOn = new(2027, 6, 30), IsCurrent = true };
            var room = new ClassRoom { AcademicYear = year, GradeLevel = new GradeLevel { Name = "Grade 1", Order = 1 }, Name = "A" };
            var teacher = new Teacher { FullName = "Timetable teacher", BaseSalary = 1000 };
            var link = new ClassSubject { ClassRoom = room, Subject = new Subject { Name = "Maths" }, Teacher = teacher };
            var student = await a.Students.SingleAsync();
            a.AddRange(
                new Enrollment { Student = student, ClassRoom = room },
                new TimetableSlot { ClassRoom = room, ClassSubject = link, Day = DayOfWeek.Sunday, Period = 1 },
                new Assignment { ClassSubject = link, Kind = AssignmentKind.Weekly, Title = "Homework 1", AssignedOn = new(2026, 12, 6), DueOn = new(2026, 12, 10) },
                new Exam { ClassSubject = link, Title = "Exam 1", HeldOn = new(2026, 12, 9) },
                new Announcement { Title = "Notice 1", Body = "Body", Audience = Audience.Guardians, ClassRoom = room, PublishedOn = new(2026, 12, 8) },
                new StudentComplaint { Student = student, Day = new(2026, 12, 8), Title = "Complaint 1" },
                new SchoolEvent { Title = "Event 1", StartsOn = new(2099, 1, 1), ClassRoom = room },
                new SalaryPayment { Teacher = teacher, Year = DateTime.Now.Year, Month = DateTime.Now.Month, BaseSalary = 1000, Allowances = 50, Deductions = 25 },
                new SupplyMovement { SupplyItem = new SupplyItem { Name = "Paper", Quantity = 2, ReorderBelow = 5 }, Change = 2, Day = new(2026, 12, 8) });
            await a.SaveChangesAsync();
        }

        var client = app.CreateClient();
        var login = await client.GetStringAsync("/login");
        var token = System.Text.RegularExpressions.Regex.Match(login, "name=\"__RequestVerificationToken\" value=\"([^\"]+)\"").Groups[1].Value;
        var signedIn = await client.PostAsync("/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "login", ["__RequestVerificationToken"] = token,
            ["Input.Email"] = "admin-a@test.local", ["Input.Password"] = "password-1",
        }));
        Assert.Equal("/", signedIn.RequestMessage!.RequestUri!.AbsolutePath);

        var expected = new Dictionary<string, string>
        {
            ["/"] = "School A", ["/classes"] = "Grade 1", ["/subjects"] = "Maths", ["/teachers"] = "Timetable teacher",
            ["/students"] = "Student of A", ["/timetable"] = "Timetable teacher", ["/assignments"] = "Homework 1",
            ["/announcements"] = "Notice 1", ["/events"] = "Event 1", ["/complaints"] = "Complaint 1",
            ["/salaries"] = "1,025", ["/supplies"] = "Paper", ["/reports"] = "Grade 1 - A",
        };
        foreach (var (path, text) in expected)
        {
            var response = await client.GetAsync(path);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path} answered {(int)response.StatusCode}");
            Assert.Contains(text, await response.Content.ReadAsStringAsync());
        }

        // The other school's administrator would see none of it.
        await using var b = app.Db(new FixedTenant(app.SchoolB));
        Assert.Equal(0, await b.TimetableSlots.CountAsync() + await b.Announcements.CountAsync() + await b.StudentComplaints.CountAsync()
            + await b.SchoolEvents.CountAsync() + await b.SalaryPayments.CountAsync() + await b.SupplyItems.CountAsync());
    }

    [Fact]
    public async Task The_app_serves_a_teacher_the_administration_and_a_guardian_through_a_school_week()
    {
        // School C: one class, two teachers each with a subject, two students, one parent of the first.
        var school = new School { Name = "School C" };
        var year = new AcademicYear { SchoolId = school.Id, Name = "2026/2027", StartsOn = new(2026, 9, 1), EndsOn = new(2027, 6, 30), IsCurrent = true };
        var room = new ClassRoom { SchoolId = school.Id, AcademicYear = year, GradeLevel = new GradeLevel { SchoolId = school.Id, Name = "Grade 2", Order = 2 }, Name = "A" };
        var maths = new Teacher { SchoolId = school.Id, FullName = "Maths teacher" };
        var arabic = new Teacher { SchoolId = school.Id, FullName = "Arabic teacher" };
        var mathsLink = new ClassSubject { SchoolId = school.Id, ClassRoom = room, Subject = new Subject { SchoolId = school.Id, Name = "Maths C" }, Teacher = maths };
        var arabicLink = new ClassSubject { SchoolId = school.Id, ClassRoom = room, Subject = new Subject { SchoolId = school.Id, Name = "Arabic C" }, Teacher = arabic };
        var first = new Student { SchoolId = school.Id, FullName = "First child" };
        var second = new Student { SchoolId = school.Id, FullName = "Second child" };
        var parent = new Guardian { SchoolId = school.Id, FullName = "Parent of first" };
        await using (var db = app.Db(FixedTenant.Platform))
        {
            db.Schools.Add(school);
            await db.SaveChangesAsync();
        }
        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            async Task<Guid> AddUserAsync(string email, string role)
            {
                var user = new AppUser { UserName = email, Email = email, FullName = email, SchoolId = school.Id };
                Assert.True((await users.CreateAsync(user, "password-1")).Succeeded);
                await users.AddToRoleAsync(user, role);
                return user.Id;
            }
            await AddUserAsync("admin-c@test.local", Roles.SchoolAdmin);
            maths.UserId = await AddUserAsync("maths-c@test.local", Roles.Teacher);
            arabic.UserId = await AddUserAsync("arabic-c@test.local", Roles.Teacher);
            parent.UserId = await AddUserAsync("parent-c@test.local", Roles.Guardian);
        }
        await using (var db = app.Db(FixedTenant.Platform))
        {
            db.AddRange(mathsLink, arabicLink,
                new Enrollment { SchoolId = school.Id, Student = first, ClassRoom = room },
                new Enrollment { SchoolId = school.Id, Student = second, ClassRoom = room },
                new StudentGuardian { SchoolId = school.Id, Student = first, Guardian = parent },
                new TimetableSlot { SchoolId = school.Id, ClassRoom = room, ClassSubject = mathsLink, Day = DayOfWeek.Monday, Period = 2 },
                new SchoolEvent { SchoolId = school.Id, Kind = EventKind.Holiday, Title = "Winter holiday", StartsOn = new(2099, 1, 1) },
                new Announcement { SchoolId = school.Id, Title = "For teachers only", Body = "x", Audience = Audience.Teachers, PublishedOn = new(2026, 12, 8) },
                new Announcement { SchoolId = school.Id, Title = "For parents", Body = "x", Audience = Audience.Guardians, PublishedOn = new(2026, 12, 8) });
            await db.SaveChangesAsync();
        }
        var today = DateOnly.FromDateTime(DateTime.Now);
        async Task<HttpClient> AsAsync(string email)
        {
            var client = app.CreateClient();
            await SignInAsync(client, email);
            return client;
        }
        var teacher = await AsAsync("maths-c@test.local");
        var other = await AsAsync("arabic-c@test.local");
        var admin = await AsAsync("admin-c@test.local");
        var guardian = await AsAsync("parent-c@test.local");
        static async Task<JsonElement> Json(HttpResponseMessage response)
        {
            Assert.True(response.IsSuccessStatusCode, $"{response.RequestMessage!.RequestUri} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }

        // The teacher sees their own lessons and subjects, with the students.
        var lessons = await teacher.GetFromJsonAsync<JsonElement>("/api/teacher/timetable");
        Assert.Equal(1, lessons.GetArrayLength());
        Assert.Equal("Maths C", lessons[0].GetProperty("subject").GetString());
        Assert.Matches("^#[0-9A-F]{6}$", lessons[0].GetProperty("color").GetString());
        var subjects = await teacher.GetFromJsonAsync<JsonElement>("/api/teacher/subjects");
        Assert.Equal(1, subjects.GetArrayLength());
        Assert.Equal(2, subjects[0].GetProperty("students").GetArrayLength());

        // A task goes only to a subject the teacher teaches.
        var task = new { classSubjectId = arabicLink.Id, kind = 1, title = "Project", dueOn = today.AddDays(2) };
        Assert.Equal(HttpStatusCode.BadRequest, (await teacher.PostAsJsonAsync("/api/teacher/assignments", task)).StatusCode);
        await Json(await teacher.PostAsJsonAsync("/api/teacher/assignments", task with { classSubjectId = mathsLink.Id }));
        Assert.Equal(1, (await teacher.GetFromJsonAsync<JsonElement>("/api/teacher/assignments")).GetArrayLength());
        Assert.Equal(0, (await other.GetFromJsonAsync<JsonElement>("/api/teacher/assignments")).GetArrayLength());

        // An exam out of 20: a mark above it is refused, a good one is kept.
        var examId = (await Json(await teacher.PostAsJsonAsync("/api/teacher/exams", new { classSubjectId = mathsLink.Id, title = "Quiz", heldOn = today, maxMark = 20 })))
            .GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.BadRequest, (await teacher.PutAsJsonAsync($"/api/teacher/exams/{examId}/marks", new[] { new { studentId = second.Id, mark = 25 } })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await teacher.PutAsJsonAsync($"/api/teacher/exams/{examId}/marks", new[] { new { studentId = first.Id, mark = 18 } })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/teacher/exams/{examId}")).StatusCode);
        var exam = await teacher.GetFromJsonAsync<JsonElement>($"/api/teacher/exams/{examId}");
        var marks = exam.GetProperty("students").EnumerateArray().ToDictionary(x => x.GetProperty("name").GetString()!, x => x.GetProperty("mark"));
        Assert.Equal(18, marks["First child"].GetDecimal());
        Assert.Equal(JsonValueKind.Null, marks["Second child"].ValueKind);

        // The week's evaluation: sending it again changes it, it does not add a second.
        foreach (var rating in new[] { 5, 4 })
            Assert.Equal(HttpStatusCode.NoContent, (await teacher.PostAsJsonAsync("/api/teacher/evaluations",
                new { studentId = first.Id, classSubjectId = mathsLink.Id, rating, comment = "Works well" })).StatusCode);
        var evaluations = await teacher.GetFromJsonAsync<JsonElement>($"/api/teacher/evaluations?classSubjectId={mathsLink.Id}");
        Assert.Equal(1, evaluations.GetArrayLength());
        Assert.Equal(4, evaluations[0].GetProperty("rating").GetInt32());

        // The teacher asks for a meeting; only they and the administration see it; the administration confirms.
        var meetingId = (await Json(await teacher.PostAsJsonAsync("/api/meetings", new { day = today.AddDays(1), at = "10:30:00", topic = "About the quiz" })))
            .GetProperty("id").GetString();
        Assert.Equal(0, (await other.GetFromJsonAsync<JsonElement>("/api/meetings")).GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await teacher.PostAsync($"/api/meetings/{meetingId}/confirm", null)).StatusCode);
        Assert.False((await admin.GetFromJsonAsync<JsonElement>("/api/meetings"))[0].GetProperty("confirmed").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/meetings/{meetingId}/confirm", null)).StatusCode);
        Assert.True((await teacher.GetFromJsonAsync<JsonElement>("/api/meetings"))[0].GetProperty("confirmed").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await teacher.DeleteAsync($"/api/meetings/{meetingId}")).StatusCode);

        // The school radio is set by the administration and read by teachers.
        var topic = new { day = today, wholeWeek = true, title = "Kindness" };
        Assert.Equal(HttpStatusCode.Forbidden, (await teacher.PostAsJsonAsync("/api/radio", topic)).StatusCode);
        await Json(await admin.PostAsJsonAsync("/api/radio", topic));
        Assert.Equal("Kindness", (await teacher.GetFromJsonAsync<JsonElement>("/api/radio"))[0].GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await guardian.GetAsync("/api/radio")).StatusCode);

        // The administration sees how each teacher's week is going.
        var teachers = (await admin.GetFromJsonAsync<JsonElement>("/api/admin/teachers")).EnumerateArray().ToDictionary(x => x.GetProperty("name").GetString()!);
        Assert.Equal(2, teachers.Count);
        var busy = teachers["Maths teacher"];
        Assert.Equal((1, 1, 1, 0), (busy.GetProperty("tasksThisWeek").GetInt32(), busy.GetProperty("evaluationsThisWeek").GetInt32(),
            busy.GetProperty("exams").GetInt32(), busy.GetProperty("examsWaitingMarks").GetInt32()));
        Assert.Equal(0, teachers["Arabic teacher"].GetProperty("tasksThisWeek").GetInt32());
        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/admin/teachers/{maths.Id}");
        Assert.Equal(1, detail.GetProperty("assignments").GetArrayLength());
        Assert.Equal(2, (await admin.GetFromJsonAsync<JsonElement>("/api/admin/summary")).GetProperty("teachers").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await teacher.GetAsync("/api/admin/teachers")).StatusCode);

        // The parent sees the week of their own child in one word, the tasks and the marks.
        var week = await guardian.GetFromJsonAsync<JsonElement>($"/api/guardian/children/{first.Id}/week");
        Assert.Equal("متميز", week.GetProperty("word").GetString());
        Assert.Equal("Project", week.GetProperty("tasks")[0].GetProperty("title").GetString());
        var report = await guardian.GetFromJsonAsync<JsonElement>($"/api/guardian/children/{first.Id}/marks");
        Assert.Equal(90, report.GetProperty("average").GetDecimal());
        Assert.Equal(18, report.GetProperty("exams")[0].GetProperty("mark").GetDecimal());
        // Not another family's child, and not for a parent of another school.
        Assert.Equal(HttpStatusCode.NotFound, (await guardian.GetAsync($"/api/guardian/children/{second.Id}/week")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await guardian.GetAsync($"/api/guardian/children/{second.Id}/marks")).StatusCode);
        var stranger = await AsAsync("parent-b@test.local");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/guardian/children/{first.Id}/week")).StatusCode);

        // Events reach everyone of the school; an announcement only those it is for.
        Assert.Equal("Winter holiday", (await guardian.GetFromJsonAsync<JsonElement>("/api/events"))[0].GetProperty("title").GetString());
        Assert.Equal(0, (await stranger.GetFromJsonAsync<JsonElement>("/api/events")).GetArrayLength());
        Assert.Equal(["For parents"], (await guardian.GetFromJsonAsync<JsonElement>("/api/announcements")).EnumerateArray().Select(x => x.GetProperty("title").GetString()));
        Assert.Equal(["For teachers only"], (await teacher.GetFromJsonAsync<JsonElement>("/api/announcements")).EnumerateArray().Select(x => x.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task Each_person_is_told_once_about_what_is_for_them_and_again_half_an_hour_before_a_meeting()
    {
        // School D: two teachers, a parent with a child in class A and another with a child in class B.
        var school = new School { Name = "School D" };
        var year = new AcademicYear { SchoolId = school.Id, Name = "2026/2027", StartsOn = new(2026, 9, 1), EndsOn = new(2027, 6, 30), IsCurrent = true };
        var grade = new GradeLevel { SchoolId = school.Id, Name = "Grade 3", Order = 3 };
        var roomA = new ClassRoom { SchoolId = school.Id, AcademicYear = year, GradeLevel = grade, Name = "A" };
        var roomB = new ClassRoom { SchoolId = school.Id, AcademicYear = year, GradeLevel = grade, Name = "B" };
        var first = new Teacher { SchoolId = school.Id, FullName = "First teacher" };
        var second = new Teacher { SchoolId = school.Id, FullName = "Second teacher" };
        var parentA = new Guardian { SchoolId = school.Id, FullName = "Parent A" };
        var parentB = new Guardian { SchoolId = school.Id, FullName = "Parent B" };
        await using (var db = app.Db(FixedTenant.Platform))
        {
            db.Schools.Add(school);
            await db.SaveChangesAsync();
        }
        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            async Task<Guid> AddUserAsync(string email, string role)
            {
                var user = new AppUser { UserName = email, Email = email, FullName = email, SchoolId = school.Id };
                Assert.True((await users.CreateAsync(user, "password-1")).Succeeded);
                await users.AddToRoleAsync(user, role);
                return user.Id;
            }
            await AddUserAsync("admin-d@test.local", Roles.SchoolAdmin);
            first.UserId = await AddUserAsync("first-d@test.local", Roles.Teacher);
            second.UserId = await AddUserAsync("second-d@test.local", Roles.Teacher);
            parentA.UserId = await AddUserAsync("parent-a-d@test.local", Roles.Guardian);
            parentB.UserId = await AddUserAsync("parent-b-d@test.local", Roles.Guardian);
        }
        var childA = new Student { SchoolId = school.Id, FullName = "Child A" };
        var childB = new Student { SchoolId = school.Id, FullName = "Child B" };
        await using (var db = app.Db(FixedTenant.Platform))
        {
            db.AddRange(first, second,
                new Enrollment { SchoolId = school.Id, Student = childA, ClassRoom = roomA },
                new Enrollment { SchoolId = school.Id, Student = childB, ClassRoom = roomB },
                new StudentGuardian { SchoolId = school.Id, Student = childA, Guardian = parentA },
                new StudentGuardian { SchoolId = school.Id, Student = childB, Guardian = parentB });
            await db.SaveChangesAsync();
        }
        async Task<HttpClient> AsAsync(string email)
        {
            var client = app.CreateClient();
            await SignInAsync(client, email);
            return client;
        }
        var admin = await AsAsync("admin-d@test.local");
        var teacher = await AsAsync("first-d@test.local");
        var other = await AsAsync("second-d@test.local");
        var mother = await AsAsync("parent-a-d@test.local");
        var father = await AsAsync("parent-b-d@test.local");
        // The titles of what a person has been told, oldest first.
        static async Task<List<string>> ToldAsync(HttpClient client) =>
            (await client.GetFromJsonAsync<JsonElement>("/api/notifications")).GetProperty("items").EnumerateArray()
                .Select(n => n.GetProperty("title").GetString()!).Reverse().ToList();
        var meetingDay = DateOnly.FromDateTime(DateTime.Now).AddDays(3);

        // A meeting with one teacher is for that teacher; a meeting with all is for both.
        var one = await admin.PostAsJsonAsync("/api/meetings", new { teacherId = first.Id, day = meetingDay, at = "10:00:00", topic = "Plan" });
        var meetingId = Guid.Parse((await one.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!);
        await admin.PostAsJsonAsync("/api/meetings", new { day = meetingDay, at = "13:00:00", topic = "Staff" });
        Assert.Equal(["اجتماع مع الإدارة: Plan", "اجتماع مع الإدارة: Staff"], await ToldAsync(teacher));
        Assert.Equal(["اجتماع مع الإدارة: Staff"], await ToldAsync(other));

        // A teacher's request goes to the administration; confirming it goes back to that teacher.
        var asked = await other.PostAsJsonAsync("/api/meetings", new { day = meetingDay, at = "09:00:00", topic = "Books" });
        var askedId = (await asked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        Assert.Equal(["طلب اجتماع من Second teacher: Books"], await ToldAsync(admin));
        Assert.Single(await ToldAsync(other));
        await admin.PostAsync($"/api/meetings/{askedId}/confirm", null);
        await admin.PostAsync($"/api/meetings/{askedId}/confirm", null);
        Assert.Equal(["اجتماع مع الإدارة: Staff", "تم تأكيد اجتماعك: Books"], await ToldAsync(other));

        // Announcements and events, as the dashboard sends them: teachers' are not parents', and a class's are its parents'.
        await using (var db = app.Db(new FixedTenant(school.Id)))
        {
            var forTeachers = new Announcement { Title = "Teachers only", Body = "x", Audience = Audience.Teachers, PublishedOn = meetingDay };
            var forClassA = new Announcement { Title = "Class A parents", Body = "x", Audience = Audience.Guardians, ClassRoomId = roomA.Id, PublishedOn = meetingDay };
            var trip = new SchoolEvent { Kind = EventKind.Activity, Title = "Trip", StartsOn = meetingDay };
            var parentsMeeting = new SchoolEvent { Kind = EventKind.Meeting, Title = "Parents evening", StartsOn = meetingDay, At = new(17, 0), ClassRoomId = roomB.Id };
            db.AddRange(forTeachers, forClassA, trip, parentsMeeting);
            await Notifications.AnnounceAsync(db, school.Id, forTeachers);
            await Notifications.AnnounceAsync(db, school.Id, forClassA);
            await Notifications.EventAsync(db, school.Id, trip);
            await Notifications.EventAsync(db, school.Id, parentsMeeting);
            await db.SaveChangesAsync();
        }
        Assert.Equal(["Class A parents", "نشاط: Trip"], (await ToldAsync(mother)).Order());
        Assert.Equal(["اجتماع: Parents evening", "نشاط: Trip"], (await ToldAsync(father)).Order());
        Assert.Contains("Teachers only", await ToldAsync(teacher));
        Assert.DoesNotContain("Class A parents", await ToldAsync(teacher));

        // The reminder: nothing 40 minutes before, one at 25 minutes before, and never a second.
        await using (var platform = app.Db(FixedTenant.Platform))
        {
            Assert.Equal(0, await Notifications.SendRemindersAsync(platform, meetingDay.ToDateTime(new(9, 20))));
            Assert.Equal(1, await Notifications.SendRemindersAsync(platform, meetingDay.ToDateTime(new(9, 35))));
            Assert.Equal(0, await Notifications.SendRemindersAsync(platform, meetingDay.ToDateTime(new(9, 40))));
            Assert.Equal(1, await Notifications.SendRemindersAsync(platform, meetingDay.ToDateTime(new(16, 45))));
        }
        Assert.Equal(1, (await ToldAsync(teacher)).Count(t => t == "بعد نصف ساعة: Plan"));
        Assert.DoesNotContain("بعد نصف ساعة: Plan", await ToldAsync(other));
        Assert.Contains("بعد نصف ساعة: Parents evening", await ToldAsync(father));
        Assert.DoesNotContain("بعد نصف ساعة: Parents evening", await ToldAsync(mother));

        // Reading clears the count; removing a meeting removes what was said about it.
        Assert.True((await teacher.GetFromJsonAsync<JsonElement>("/api/notifications")).GetProperty("unread").GetInt32() >= 4);
        await teacher.PostAsync("/api/notifications/read", null);
        Assert.Equal(0, (await teacher.GetFromJsonAsync<JsonElement>("/api/notifications")).GetProperty("unread").GetInt32());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/meetings/{meetingId}")).StatusCode);
        Assert.DoesNotContain(await ToldAsync(teacher), t => t.EndsWith(": Plan"));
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

public class DemoSchoolTests
{
    [Fact]
    public void The_demo_timetable_has_nobody_in_two_places_and_gives_each_teacher_20_or_21_lessons()
    {
        var lessons = DemoSeed.Timetable(rooms: 6);
        Assert.Equal(6 * 17, lessons.Count);
        // A class has one lesson in a period, and a subject at most once a day.
        Assert.Equal(lessons.Count, lessons.Select(l => (l.Room, l.Day, l.Period)).Distinct().Count());
        Assert.Equal(lessons.Count, lessons.Select(l => (l.Room, l.Subject, l.Day)).Distinct().Count());
        // A teacher is in one class in a period.
        var byTeacher = lessons.Select(l => (Teacher: DemoSeed.TeacherOf(l.Subject, l.Room), l.Day, l.Period)).ToList();
        Assert.Equal(byTeacher.Count, byTeacher.Distinct().Count());
        Assert.Equal([20, 21, 21, 20, 20], Enumerable.Range(0, 5).Select(t => byTeacher.Count(l => l.Teacher == t)));
        Assert.All(lessons, l => Assert.InRange(l.Period, 1, 5));
        Assert.All(lessons, l => Assert.InRange(l.Day, 0, 4));
    }
}
