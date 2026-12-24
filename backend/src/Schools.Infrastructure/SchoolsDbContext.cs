using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Schools.Domain;

namespace Schools.Infrastructure;

public class AppUser : IdentityUser<Guid>
{
    public required string FullName { get; set; }
    /// <summary>Null only for the platform owner.</summary>
    public Guid? SchoolId { get; set; }
    public School? School { get; set; }
    public bool IsActive { get; set; } = true;
}

public class SchoolsDbContext(DbContextOptions<SchoolsDbContext> options, ICurrentTenant tenant)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    // Read by the query filters below on every query, so one model serves all schools.
    private Guid? CurrentSchoolId => tenant.SchoolId;
    private bool SeesAllSchools => tenant.SeesAllSchools;

    public DbSet<School> Schools => Set<School>();
    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();
    public DbSet<GradeLevel> GradeLevels => Set<GradeLevel>();
    public DbSet<ClassRoom> ClassRooms => Set<ClassRoom>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<ClassSubject> ClassSubjects => Set<ClassSubject>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<Guardian> Guardians => Set<Guardian>();
    public DbSet<StudentGuardian> StudentGuardians => Set<StudentGuardian>();
    public DbSet<StudentSibling> StudentSiblings => Set<StudentSibling>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<AssignmentResult> AssignmentResults => Set<AssignmentResult>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<ExamMark> ExamMarks => Set<ExamMark>();
    public DbSet<StudentEvaluation> StudentEvaluations => Set<StudentEvaluation>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<SalaryPayment> SalaryPayments => Set<SalaryPayment>();
    public DbSet<SupplyItem> SupplyItems => Set<SupplyItem>();
    public DbSet<SupplyMovement> SupplyMovements => Set<SupplyMovement>();
    public DbSet<TimetableSlot> TimetableSlots => Set<TimetableSlot>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<StudentComplaint> StudentComplaints => Set<StudentComplaint>();
    public DbSet<SchoolEvent> SchoolEvents => Set<SchoolEvent>();
    public DbSet<RadioTopic> RadioTopics => Set<RadioTopic>();
    public DbSet<StaffMeeting> StaffMeetings => Set<StaffMeeting>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<StudentInstallment> StudentInstallments => Set<StudentInstallment>();
    public DbSet<StudentPayment> StudentPayments => Set<StudentPayment>();
    public DbSet<BusZone> BusZones => Set<BusZone>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        foreach (var type in b.Model.GetEntityTypes().Where(t => typeof(ISchoolOwned).IsAssignableFrom(t.ClrType)))
        {
            // WHERE SeesAllSchools OR SchoolId = CurrentSchoolId. With nobody
            // signed in the school is null, which matches no row.
            var row = Expression.Parameter(type.ClrType, "row");
            var schoolId = Expression.Convert(Expression.Property(row, nameof(ISchoolOwned.SchoolId)), typeof(Guid?));
            var me = Expression.Constant(this);
            var filter = Expression.OrElse(
                Expression.Property(me, nameof(SeesAllSchools)),
                Expression.Equal(schoolId, Expression.Property(me, nameof(CurrentSchoolId))));
            b.Entity(type.ClrType).HasQueryFilter(Expression.Lambda(filter, row));
            b.Entity(type.ClrType).HasIndex(nameof(ISchoolOwned.SchoolId));
            b.Entity(type.ClrType).HasOne(typeof(School)).WithMany()
                .HasForeignKey(nameof(ISchoolOwned.SchoolId)).OnDelete(DeleteBehavior.Restrict);
        }

        // Deleting a row never silently deletes the rows that point to it.
        foreach (var key in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys())
                     .Where(k => !k.DeclaringEntityType.ClrType.Namespace!.StartsWith("Microsoft")))
            key.DeleteBehavior = DeleteBehavior.Restrict;

        foreach (var property in b.Model.GetEntityTypes().SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            property.SetPrecision(12);
            property.SetScale(2);
        }

        b.Entity<AppUser>().HasOne(u => u.School).WithMany().HasForeignKey(u => u.SchoolId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Enrollment>().HasIndex(e => new { e.StudentId, e.ClassRoomId }).IsUnique();
        b.Entity<StudentGuardian>().HasIndex(e => new { e.StudentId, e.GuardianId }).IsUnique();
        b.Entity<StudentSibling>().HasIndex(e => new { e.StudentId, e.SiblingId }).IsUnique();
        b.Entity<StudentSibling>().HasOne(e => e.Student).WithMany(s => s.Siblings).HasForeignKey(e => e.StudentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<StudentSibling>().HasOne(e => e.Sibling).WithMany().HasForeignKey(e => e.SiblingId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ClassSubject>().HasIndex(e => new { e.ClassRoomId, e.SubjectId }).IsUnique();
        b.Entity<ExamMark>().HasIndex(e => new { e.ExamId, e.StudentId }).IsUnique();
        b.Entity<AssignmentResult>().HasIndex(e => new { e.AssignmentId, e.StudentId }).IsUnique();
        b.Entity<Attendance>().HasIndex(e => new { e.StudentId, e.Day }).IsUnique();
        b.Entity<SalaryPayment>().HasIndex(e => new { e.TeacherId, e.Year, e.Month }).IsUnique();
        b.Entity<SalaryPayment>().Ignore(e => e.Net);
        // A person is told once about a thing; a meeting's reminder is another kind.
        b.Entity<Notification>().HasIndex(e => new { e.UserId, e.Kind, e.SourceId }).IsUnique();
        b.Entity<Notification>().HasOne<AppUser>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<StudentInstallment>().HasIndex(e => new { e.StudentId, e.DueOn });
        b.Entity<StudentPayment>().HasIndex(e => new { e.StudentId, e.PaidOn });
        b.Entity<StudentPayment>().HasOne(e => e.Installment).WithMany(i => i.Payments).HasForeignKey(e => e.InstallmentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Student>().HasOne(s => s.BusZone).WithMany().HasForeignKey(s => s.BusZoneId).OnDelete(DeleteBehavior.Restrict);
        // A class has one lesson in a period.
        b.Entity<TimetableSlot>().HasIndex(e => new { e.ClassRoomId, e.Day, e.Period }).IsUnique();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardSchools();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GuardSchools();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>New rows get the user's school; nobody can write into another school.</summary>
    private void GuardSchools()
    {
        foreach (var entry in ChangeTracker.Entries<ISchoolOwned>())
        {
            if (entry.State is EntityState.Unchanged or EntityState.Detached) continue;
            if (entry.State == EntityState.Added && entry.Entity.SchoolId == Guid.Empty && CurrentSchoolId is { } mine)
                entry.Entity.SchoolId = mine;
            if (entry.Entity.SchoolId == Guid.Empty)
                throw new InvalidOperationException($"{entry.Metadata.ClrType.Name} has no school.");
            if (!SeesAllSchools && entry.Entity.SchoolId != CurrentSchoolId)
                throw new InvalidOperationException("A row of another school cannot be written.");
            if (entry.State == EntityState.Modified && entry.Property(nameof(ISchoolOwned.SchoolId)).IsModified)
                throw new InvalidOperationException("A row cannot be moved to another school.");
        }
    }
}
