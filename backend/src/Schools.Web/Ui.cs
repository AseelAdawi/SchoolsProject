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

    public static readonly DayOfWeek[] AllDays =
        [DayOfWeek.Saturday, DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    public static DayOfWeek[] WorkingDays(string? value)
    {
        var days = (value ?? "0,1,2,3,4")
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.TryParse(part, out var day) && day is >= 0 and <= 6 ? (DayOfWeek?)day : null)
            .Where(day => day is not null)
            .Select(day => day!.Value)
            .Distinct()
            .ToArray();
        return days.Length == 0 ? [DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday] : days;
    }

    public static string SerializeWorkingDays(IEnumerable<int> days) =>
        string.Join(',', days.Distinct().Where(day => day is >= 0 and <= 6).Order());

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

    /// <summary>The calm colours subjects are shown in. No yellow: that is the colour of "nobody set yet".</summary>
    public static readonly string[] SubjectColors =
        ["#2F7D5B", "#3B77B5", "#7A5BB0", "#C4594B", "#2A8C8C", "#B85A8D", "#4E5FB8", "#8A6A4A", "#6F8A3A", "#5B6F82"];

    /// <summary>A subject's colour: the one chosen for it, or always the same one from its id.</summary>
    public static string SubjectColor(Guid id, int? index) =>
        SubjectColors[(index ?? (int)(BitConverter.ToUInt32(id.ToByteArray(), 12) % (uint)SubjectColors.Length)) % SubjectColors.Length];

    /// <summary>A row's values for its "edit" button, as the browser's form takes them:
    /// field name to text, in JSON. The page's script fills the window from it.</summary>
    public static string Edit(params (string Field, object? Value)[] fields) =>
        System.Text.Json.JsonSerializer.Serialize(fields.ToDictionary(f => f.Field, f => f.Value switch
        {
            null => "",
            DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly time => time.ToString("HH:mm", CultureInfo.InvariantCulture),
            decimal amount => amount.ToString("0.##", CultureInfo.InvariantCulture),
            bool flag => flag ? "true" : "false",
            Enum value => Convert.ToInt32(value).ToString(CultureInfo.InvariantCulture),
            IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
            var other => other.ToString() ?? "",
        }));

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
