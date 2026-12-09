using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Schools.Domain;
using Schools.Infrastructure;

namespace Schools.Web;

/// <summary>A choice in a drop-down list.</summary>
public sealed record Option(Guid Id, string Label);

/// <summary>Small things the dashboard pages share.</summary>
public static class Ui
{
    /// <summary>The days a timetable can use, in the order a school week runs.</summary>
    public static readonly DayOfWeek[] SchoolDays =
        [DayOfWeek.Saturday, DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday];

    public static string Name(this DayOfWeek day) => day switch
    {
        DayOfWeek.Saturday => "السبت",
        DayOfWeek.Sunday => "الأحد",
        DayOfWeek.Monday => "الاثنين",
        DayOfWeek.Tuesday => "الثلاثاء",
        DayOfWeek.Wednesday => "الأربعاء",
        DayOfWeek.Thursday => "الخميس",
        _ => "الجمعة",
    };

    public static string Name(this Audience audience) => audience switch
    {
        Audience.Guardians => "الأهل",
        Audience.Students => "الطلاب",
        Audience.Teachers => "المعلمون",
        _ => "الجميع",
    };

    public static string Name(this EventKind kind) => kind switch
    {
        EventKind.Meeting => "اجتماع",
        EventKind.Holiday => "عطلة",
        _ => "نشاط",
    };

    public static string Name(this AssignmentKind kind) => kind == AssignmentKind.Weekly ? "أسبوعية" : "يومية";

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public static string Show(this DateOnly day) => day.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
    /// <summary>The form of a date that an HTML date field takes.</summary>
    public static string Field(this DateOnly? day) => day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
    public static string Money(this decimal amount) => amount.ToString("#,0.##", CultureInfo.InvariantCulture);
    public static string Field(this decimal? amount) => amount?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";

    /// <summary>This year's classes, as "grade - class".</summary>
    public static Task<List<Option>> CurrentClassesAsync(this SchoolsDbContext db) =>
        db.ClassRooms.Where(c => c.AcademicYear!.IsCurrent)
            .OrderBy(c => c.GradeLevel!.Order).ThenBy(c => c.Name)
            .Select(c => new Option(c.Id, c.GradeLevel!.Name + " - " + c.Name)).ToListAsync();

    /// <summary>Saves, and reports false when the database refuses, which here means
    /// the row to delete is still used by other rows.</summary>
    public static async Task<bool> TrySaveAsync(this SchoolsDbContext db)
    {
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
