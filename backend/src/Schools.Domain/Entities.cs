namespace Schools.Domain;

/// <summary>A row that belongs to exactly one school. Every query on such a
/// row is limited to the signed-in user's school by the database context.</summary>
public interface ISchoolOwned
{
    Guid SchoolId { get; set; }
}

public abstract class Entity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public abstract class SchoolEntity : Entity, ISchoolOwned
{
    public Guid SchoolId { get; set; }
}

/// <summary>A school using the platform (the tenant).</summary>
public class School : Entity
{
    public required string Name { get; set; }
    public string? City { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
    public PaymentPolicy PaymentPolicy { get; set; } = PaymentPolicy.CashOnly;
    /// <summary>The visual theme used by the school's dashboard.</summary>
    public DashboardTheme DashboardTheme { get; set; } = DashboardTheme.Light;
    public bool FinancialRemindersEnabled { get; set; } = true;
    public decimal SiblingDiscountPercent { get; set; }
    public string CurrencySymbol { get; set; } = "₪";
    public int AmountDecimals { get; set; } = 2;
    /// <summary>The default seat reservation fee for every grade in this school.</summary>
    public decimal? SeatReservationFee { get; set; }
    /// <summary>When the first lesson starts. With the length of a lesson it tells which period is going on now;
    /// breaks are not counted.</summary>
    public TimeOnly DayStartsAt { get; set; } = new(8, 0);
    public int PeriodMinutes { get; set; } = 45;
    /// <summary>The number of lessons available in each school day.</summary>
    public int PeriodsPerDay { get; set; } = 5;
    /// <summary>Comma-separated DayOfWeek values used by the school's timetable, e.g. 0,1,2,3,4.</summary>
    public string WorkingDays { get; set; } = "0,1,2,3,4";
}

public class AcademicYear : SchoolEntity
{
    public required string Name { get; set; }          // "2026/2027"
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    public bool IsCurrent { get; set; }
}

/// <summary>A grade such as "First grade"; classes belong to it.</summary>
public class GradeLevel : SchoolEntity
{
    public required string Name { get; set; }
    public int Order { get; set; }
    /// <summary>How many students the school expects in the grade; the students themselves are registered one by one.</summary>
    public int? Capacity { get; set; }
    /// <summary>The tuition charged to students in this grade for the current school year.</summary>
    public decimal? TuitionFee { get; set; }
    /// <summary>The seat reservation fee charged to students in this grade.</summary>
    public decimal? SeatReservationFee { get; set; }
}

/// <summary>One class (section) of a grade in an academic year, e.g. "First grade - A".</summary>
public class ClassRoom : SchoolEntity
{
    public Guid AcademicYearId { get; set; }
    public AcademicYear? AcademicYear { get; set; }
    public Guid GradeLevelId { get; set; }
    public GradeLevel? GradeLevel { get; set; }
    public required string Name { get; set; }
    public Guid? HomeroomTeacherId { get; set; }
    public Teacher? HomeroomTeacher { get; set; }
    public List<Enrollment> Enrollments { get; set; } = [];
    public List<ClassSubject> Subjects { get; set; } = [];
}

public class Subject : SchoolEntity
{
    public required string Name { get; set; }
    /// <summary>Which of the calm colours the subject is shown in, everywhere; null = one picked from its id.</summary>
    public int? ColorIndex { get; set; }
}

public class Teacher : SchoolEntity
{
    public required string FullName { get; set; }
    public string? Phone { get; set; }
    public string? Specialty { get; set; }
    public DateOnly? HiredOn { get; set; }
    public decimal BaseSalary { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>The teacher's sign-in account, once one is created.</summary>
    public Guid? UserId { get; set; }
}

/// <summary>A subject taught to a class by a teacher. Homework and exams hang off this.</summary>
public class ClassSubject : SchoolEntity
{
    public Guid ClassRoomId { get; set; }
    public ClassRoom? ClassRoom { get; set; }
    public Guid SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public Guid? TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
}

public enum Gender { Male = 1, Female = 2 }

public enum PaymentPolicy { CashOnly = 0, InstallmentsAllowed = 1 }

public enum DashboardTheme { Light = 0, Dark = 1 }

public enum FeeKind { SeatReservation = 0, Tuition = 1, Bus = 2, Other = 3 }

/// <summary>A school-defined area with one bus fare.</summary>
public class BusZone : SchoolEntity
{
    public required string Name { get; set; }
    public decimal Fare { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Student : SchoolEntity
{
    public required string FullName { get; set; }
    public string? StudentNumber { get; set; }
    public string? NationalId { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public DateOnly? BornOn { get; set; }
    public Gender? Gender { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Whether this student has a sibling enrolled in the school for discount purposes.</summary>
    public bool HasSibling { get; set; }
    /// <summary>Whether this student uses the school bus.</summary>
    public bool BusSubscribed { get; set; }
    /// <summary>The bus fare for this student, only when BusSubscribed is true.</summary>
    public decimal? BusFee { get; set; }
    /// <summary>The selected bus zone; the zone supplies the default fare.</summary>
    public Guid? BusZoneId { get; set; }
    public BusZone? BusZone { get; set; }
    /// <summary>Overrides the current grade's tuition for this student when set.</summary>
    public decimal? TuitionFeeOverride { get; set; }
    /// <summary>Overrides the current grade's seat reservation fee for this student when set.</summary>
    public decimal? SeatReservationFeeOverride { get; set; }
    public List<StudentSibling> Siblings { get; set; } = [];
    public List<Enrollment> Enrollments { get; set; } = [];
    public List<StudentGuardian> Guardians { get; set; } = [];
    public List<StudentInstallment> Installments { get; set; } = [];
    public List<StudentPayment> Payments { get; set; } = [];
}

/// <summary>An amount the school expects on a particular date for one student.</summary>
public class StudentInstallment : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public FeeKind Kind { get; set; }
    public DateOnly DueOn { get; set; }
    public decimal Amount { get; set; }
    public string? Note { get; set; }
    public List<StudentPayment> Payments { get; set; } = [];
}

/// <summary>A payment received from a student or their guardian.</summary>
public class StudentPayment : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public Guid? InstallmentId { get; set; }
    public StudentInstallment? Installment { get; set; }
    public FeeKind Kind { get; set; }
    public DateOnly PaidOn { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Draft payments are kept for review but are not counted as paid.</summary>
    public bool IsRecorded { get; set; } = true;
    public string? Note { get; set; }
}

/// <summary>A student's place in a class for that class's academic year.</summary>
public class Enrollment : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public Guid ClassRoomId { get; set; }
    public ClassRoom? ClassRoom { get; set; }
}

/// <summary>A parent or other guardian; signs in to the parents' app.</summary>
public class Guardian : SchoolEntity
{
    public required string FullName { get; set; }
    public string? Phone { get; set; }
    public Guid? UserId { get; set; }
    public List<StudentGuardian> Students { get; set; } = [];
}

public class StudentGuardian : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public Guid GuardianId { get; set; }
    public Guardian? Guardian { get; set; }
    public string? Relation { get; set; }               // father, mother, ...
}

/// <summary>A two-way sibling link used to identify the students covered by the sibling discount.</summary>
public class StudentSibling : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public Guid SiblingId { get; set; }
    public Student? Sibling { get; set; }
}

public enum AssignmentKind { Daily = 0, Weekly = 1 }

/// <summary>Homework or another task given to a class in a subject.</summary>
public class Assignment : SchoolEntity
{
    public AssignmentKind Kind { get; set; }
    public Guid ClassSubjectId { get; set; }
    public ClassSubject? ClassSubject { get; set; }
    public required string Title { get; set; }
    public string? Details { get; set; }
    public DateOnly AssignedOn { get; set; }
    public DateOnly DueOn { get; set; }
}

public enum AssignmentState { Pending = 0, Done = 1, Late = 2, Missing = 3 }

/// <summary>How one student did on one assignment.</summary>
public class AssignmentResult : SchoolEntity
{
    public Guid AssignmentId { get; set; }
    public Assignment? Assignment { get; set; }
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public AssignmentState State { get; set; }
    public string? TeacherNote { get; set; }
}

public class Exam : SchoolEntity
{
    public Guid ClassSubjectId { get; set; }
    public ClassSubject? ClassSubject { get; set; }
    public required string Title { get; set; }
    public DateOnly HeldOn { get; set; }
    public decimal MaxMark { get; set; } = 100;
    public List<ExamMark> Marks { get; set; } = [];
}

public class ExamMark : SchoolEntity
{
    public Guid ExamId { get; set; }
    public Exam? Exam { get; set; }
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public decimal? Mark { get; set; }                  // null = absent / not marked yet
    public string? TeacherNote { get; set; }
}

/// <summary>A teacher's written evaluation of a student (behaviour, effort, progress).</summary>
public class StudentEvaluation : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public Guid? ClassSubjectId { get; set; }           // null = general, by the homeroom teacher
    public ClassSubject? ClassSubject { get; set; }
    public DateOnly WrittenOn { get; set; }
    public int? Rating { get; set; }                    // 1..5
    public required string Comment { get; set; }
}

public enum AttendanceState { Present = 0, Absent = 1, Late = 2, Excused = 3 }
public enum AttendanceReason { None = 0, Sick = 1, Weather = 2, Emergency = 3, Other = 4 }

public class Attendance : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public Guid ClassRoomId { get; set; }
    public DateOnly Day { get; set; }
    public AttendanceState State { get; set; }
    public AttendanceReason Reason { get; set; }
    public string? Note { get; set; }
}

/// <summary>One teacher's salary for one month.</summary>
public class SalaryPayment : SchoolEntity
{
    public Guid TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal BaseSalary { get; set; }
    public decimal Allowances { get; set; }
    public decimal Deductions { get; set; }
    public decimal Net => BaseSalary + Allowances - Deductions;
    public DateOnly? PaidOn { get; set; }
    public string? Note { get; set; }
}

/// <summary>Something the school keeps in stock (paper, markers, ...).</summary>
public class SupplyItem : SchoolEntity
{
    public required string Name { get; set; }
    public string? Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal ReorderBelow { get; set; }
}

/// <summary>Stock coming in (positive) or going out (negative).</summary>
public class SupplyMovement : SchoolEntity
{
    public Guid SupplyItemId { get; set; }
    public SupplyItem? SupplyItem { get; set; }
    public decimal Change { get; set; }
    public DateOnly Day { get; set; }
    public decimal? UnitCost { get; set; }
    public string? Note { get; set; }
}

/// <summary>One lesson in a class's weekly timetable: which subject is taught in which period of which day.</summary>
public class TimetableSlot : SchoolEntity
{
    public Guid ClassRoomId { get; set; }
    public ClassRoom? ClassRoom { get; set; }
    public Guid ClassSubjectId { get; set; }
    public ClassSubject? ClassSubject { get; set; }
    public DayOfWeek Day { get; set; }
    public int Period { get; set; }                     // 1 = first lesson of the day
}

public enum Audience { Everyone = 0, Guardians = 1, Students = 2, Teachers = 3 }

/// <summary>A notice from the school to parents, students or teachers.</summary>
public class Announcement : SchoolEntity
{
    public required string Title { get; set; }
    public required string Body { get; set; }
    public Audience Audience { get; set; }
    public Guid? ClassRoomId { get; set; }              // null = the whole school
    public ClassRoom? ClassRoom { get; set; }
    public DateOnly PublishedOn { get; set; }
}

/// <summary>A complaint about a student's behaviour, and how it was dealt with.</summary>
public class StudentComplaint : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public DateOnly Day { get; set; }
    public required string Title { get; set; }
    public string? Details { get; set; }
    public string? ReportedBy { get; set; }
    public DateOnly? ResolvedOn { get; set; }           // null = still open
    public string? Resolution { get; set; }
}

public enum EventKind { Activity = 0, Meeting = 1, Holiday = 2 }

/// <summary>Something happening at the school: a trip, a parents' meeting, a holiday.</summary>
public class SchoolEvent : SchoolEntity
{
    public EventKind Kind { get; set; }
    public required string Title { get; set; }
    public string? Details { get; set; }
    public string? Location { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
    public TimeOnly? At { get; set; }                   // when it starts on its first day, if it has an hour
    /// <summary>True once the half-hour reminder of a meeting has gone out.</summary>
    public bool ReminderSent { get; set; }
    public Guid? ClassRoomId { get; set; }              // null = the whole school
    public ClassRoom? ClassRoom { get; set; }
}

/// <summary>What the morning school radio talks about on a day, or through a whole week.</summary>
public class RadioTopic : SchoolEntity
{
    public DateOnly Day { get; set; }                   // the day, or the first day of the week
    public bool WholeWeek { get; set; }
    public required string Title { get; set; }
    public string? Details { get; set; }
    public Guid? ClassRoomId { get; set; }              // the class presenting it
    public ClassRoom? ClassRoom { get; set; }
    public Guid? TeacherId { get; set; }                // the teacher supervising it
    public Teacher? Teacher { get; set; }
}

/// <summary>A meeting between the school's administration and a teacher, or all teachers.</summary>
public class StaffMeeting : SchoolEntity
{
    public Guid? TeacherId { get; set; }                // null = all teachers
    public Teacher? Teacher { get; set; }
    public DateOnly Day { get; set; }
    public TimeOnly? At { get; set; }
    public required string Topic { get; set; }
    public string? Notes { get; set; }
    /// <summary>True when the teacher asked for it; the administration then confirms it.</summary>
    public bool RequestedByTeacher { get; set; }
    public bool Confirmed { get; set; } = true;
    /// <summary>True once the half-hour reminder has gone out.</summary>
    public bool ReminderSent { get; set; }
}

public enum NotificationKind { Announcement = 0, Event = 1, Meeting = 2, MeetingReminder = 3, MeetingRequest = 4 }

/// <summary>Something one person is told about, shown on their phone and kept in their list.</summary>
public class Notification : SchoolEntity
{
    /// <summary>The account it is for.</summary>
    public Guid UserId { get; set; }
    public NotificationKind Kind { get; set; }
    /// <summary>The announcement, event or meeting it is about.</summary>
    public Guid SourceId { get; set; }
    public required string Title { get; set; }
    public string? Body { get; set; }
    public DateTime? ReadAt { get; set; }
}
