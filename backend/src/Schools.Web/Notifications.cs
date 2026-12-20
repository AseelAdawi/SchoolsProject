using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Schools.Domain;
using Schools.Infrastructure;

namespace Schools.Web;

/// <summary>Who is told what. Each person gets one notification for an
/// announcement or an event, and two for a meeting: when it is set, and half
/// an hour before it starts. Teachers and parents get only what is for them.</summary>
public static class Notifications
{
    /// <summary>How long before a meeting its reminder goes out.</summary>
    public static readonly TimeSpan ReminderLead = TimeSpan.FromMinutes(30);

    private static string When(DateOnly day, TimeOnly? at) =>
        day.DayOfWeek.Name() + " " + day.Show() + (at is { } time ? " الساعة " + time.ToString("HH:mm", CultureInfo.InvariantCulture) : "");

    private static string Short(string text) => text.Length <= 200 ? text : text[..200] + "…";

    private static Task<List<Guid>> TeacherUsersAsync(SchoolsDbContext db, Guid schoolId, Guid? teacherId = null) =>
        db.Teachers.Where(t => t.SchoolId == schoolId && t.IsActive && t.UserId != null && (teacherId == null || t.Id == teacherId))
            .Select(t => t.UserId!.Value).ToListAsync();

    /// <summary>The parents of the school, or only those with a child in the class.</summary>
    private static Task<List<Guid>> GuardianUsersAsync(SchoolsDbContext db, Guid schoolId, Guid? classRoomId) =>
        db.Guardians.Where(g => g.SchoolId == schoolId && g.UserId != null
                && (classRoomId == null || g.Students.Any(link => link.Student!.Enrollments.Any(e => e.ClassRoomId == classRoomId))))
            .Select(g => g.UserId!.Value).ToListAsync();

    private static Task<List<Guid>> AdminUsersAsync(SchoolsDbContext db, Guid schoolId) =>
        db.Users.Where(u => u.SchoolId == schoolId && u.IsActive && db.UserRoles.Any(link => link.UserId == u.Id
                && db.Roles.Any(role => role.Id == link.RoleId && role.Name == Roles.SchoolAdmin)))
            .Select(u => u.Id).ToListAsync();

    /// <summary>Queues a notification for each person who does not have this one yet. Saved with the caller's changes.</summary>
    private static async Task AddAsync(SchoolsDbContext db, Guid schoolId, IEnumerable<Guid> users, NotificationKind kind, Guid sourceId, string title, string? body)
    {
        var has = await db.Notifications.Where(n => n.Kind == kind && n.SourceId == sourceId).Select(n => n.UserId).ToListAsync();
        foreach (var user in users.Distinct().Except(has))
            db.Notifications.Add(new Notification { SchoolId = schoolId, UserId = user, Kind = kind, SourceId = sourceId, Title = title, Body = body });
    }

    /// <summary>An announcement goes to those it is addressed to: teachers, parents, or both.</summary>
    public static async Task AnnounceAsync(SchoolsDbContext db, Guid schoolId, Announcement announcement)
    {
        var users = new List<Guid>();
        if (announcement.Audience is Audience.Everyone or Audience.Teachers)
            users.AddRange(await TeacherUsersAsync(db, schoolId));
        // What is for students reaches them through their parents' accounts.
        if (announcement.Audience is not Audience.Teachers)
            users.AddRange(await GuardianUsersAsync(db, schoolId, announcement.ClassRoomId));
        await AddAsync(db, schoolId, users, NotificationKind.Announcement, announcement.Id, announcement.Title, Short(announcement.Body));
    }

    /// <summary>An event goes to the teachers and to the parents it concerns.</summary>
    public static async Task EventAsync(SchoolsDbContext db, Guid schoolId, SchoolEvent item)
    {
        var users = await TeacherUsersAsync(db, schoolId);
        users.AddRange(await GuardianUsersAsync(db, schoolId, item.ClassRoomId));
        var body = When(item.StartsOn, item.At) + (item.Location is null ? "" : " · " + item.Location);
        await AddAsync(db, schoolId, users, NotificationKind.Event, item.Id, item.Kind.Name() + ": " + item.Title, body);
    }

    /// <summary>A meeting set by the administration goes to its teacher, or to all teachers;
    /// one a teacher asked for goes to the administration, to be confirmed.</summary>
    public static async Task MeetingAsync(SchoolsDbContext db, Guid schoolId, StaffMeeting meeting)
    {
        if (meeting.Confirmed)
        {
            await AddAsync(db, schoolId, await TeacherUsersAsync(db, schoolId, meeting.TeacherId), NotificationKind.Meeting, meeting.Id,
                (meeting.RequestedByTeacher ? "تم تأكيد اجتماعك: " : "اجتماع مع الإدارة: ") + meeting.Topic, When(meeting.Day, meeting.At));
            return;
        }
        var teacher = await db.Teachers.Where(t => t.Id == meeting.TeacherId).Select(t => t.FullName).SingleOrDefaultAsync();
        await AddAsync(db, schoolId, await AdminUsersAsync(db, schoolId), NotificationKind.MeetingRequest, meeting.Id,
            $"طلب اجتماع من {teacher}: {meeting.Topic}", When(meeting.Day, meeting.At));
    }

    /// <summary>Sends the reminder of every meeting that starts within the next half hour
    /// and has not had one. Returns how many meetings were reminded of.</summary>
    public static async Task<int> SendRemindersAsync(SchoolsDbContext db, DateTime now)
    {
        var first = DateOnly.FromDateTime(now);
        var last = DateOnly.FromDateTime(now + ReminderLead);
        bool Due(DateOnly day, TimeOnly? at) => at is { } time && day.ToDateTime(time) is var start && start > now && start <= now + ReminderLead;

        var meetings = (await db.StaffMeetings.Where(m => m.Confirmed && !m.ReminderSent && m.At != null && m.Day >= first && m.Day <= last).ToListAsync())
            .Where(m => Due(m.Day, m.At)).ToList();
        foreach (var meeting in meetings)
        {
            await AddAsync(db, meeting.SchoolId, await TeacherUsersAsync(db, meeting.SchoolId, meeting.TeacherId), NotificationKind.MeetingReminder, meeting.Id,
                "بعد نصف ساعة: " + meeting.Topic, When(meeting.Day, meeting.At));
            meeting.ReminderSent = true;
        }

        var events = (await db.SchoolEvents.Where(e => e.Kind == EventKind.Meeting && !e.ReminderSent && e.At != null && e.StartsOn >= first && e.StartsOn <= last).ToListAsync())
            .Where(e => Due(e.StartsOn, e.At)).ToList();
        foreach (var item in events)
        {
            var users = await TeacherUsersAsync(db, item.SchoolId);
            users.AddRange(await GuardianUsersAsync(db, item.SchoolId, item.ClassRoomId));
            await AddAsync(db, item.SchoolId, users, NotificationKind.MeetingReminder, item.Id,
                "بعد نصف ساعة: " + item.Title, When(item.StartsOn, item.At) + (item.Location is null ? "" : " · " + item.Location));
            item.ReminderSent = true;
        }

        if (meetings.Count + events.Count > 0) await db.SaveChangesAsync();
        return meetings.Count + events.Count;
    }
}

/// <summary>Looks every half minute for meetings about to start and sends their reminders.</summary>
public sealed class ReminderService(IServiceScopeFactory scopes, ILogger<ReminderService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (await timer.WaitForNextTickAsync(stop))
        {
            try
            {
                using var scope = scopes.CreateScope();
                // Reminders are for every school, so this reads as the platform does.
                var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<SchoolsDbContext>>();
                await using var db = new SchoolsDbContext(options, FixedTenant.Platform);
                await Notifications.SendRemindersAsync(db, DateTime.Now);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Meeting reminders could not be sent this time.");
            }
        }
    }
}
