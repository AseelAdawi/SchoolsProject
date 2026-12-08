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

public class Student : SchoolEntity
{
    public required string FullName { get; set; }
    public string? StudentNumber { get; set; }
    public DateOnly? BornOn { get; set; }
    public Gender? Gender { get; set; }
    public bool IsActive { get; set; } = true;
    public List<Enrollment> Enrollments { get; set; } = [];
    public List<StudentGuardian> Guardians { get; set; } = [];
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

/// <summary>Homework or another task given to a class in a subject.</summary>
public class Assignment : SchoolEntity
{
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

public class Attendance : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public Guid ClassRoomId { get; set; }
    public DateOnly Day { get; set; }
    public AttendanceState State { get; set; }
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
