using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Schools.Domain;
using Schools.Infrastructure;

namespace Schools.Web;

/// <summary>What the mobile app asks for: the teacher's work, the administration's
/// view of it, and a guardian's view of their own children.</summary>
public static partial class Api
{
    public record NewAssignment(Guid ClassSubjectId, int Kind, string? Title, string? Details, DateOnly? DueOn);
    public record NewExam(Guid ClassSubjectId, string? Title, DateOnly? HeldOn, decimal? MaxMark);
    public record MarkInput(Guid StudentId, decimal? Mark, string? Note);
    public record NewEvaluation(Guid StudentId, Guid ClassSubjectId, int Rating, string? Comment);
    public record NewMeeting(Guid? TeacherId, DateOnly? Day, TimeOnly? At, string? Topic, string? Notes);
    public record NewRadio(DateOnly? Day, bool WholeWeek, string? Title, string? Details, Guid? ClassRoomId, Guid? TeacherId);

    /// <summary>A bare 403. Results.Forbid() would answer the way the dashboard does, with a redirect.</summary>
    private static IResult Forbidden => Results.StatusCode(StatusCodes.Status403Forbidden);

    private static Guid UserId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>The Saturday that starts the school week the day is in.</summary>
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 1) % 7));

    /// <summary>How a week went, in one word, from the teachers' ratings (1 to 5).</summary>
    public static string WeekWord(double? rating) => rating switch
    {
        null => "لم يُقيَّم بعد",
        >= 4.5 => "ممتاز",
        >= 3.5 => "متميز",
        >= 2.5 => "جيد",
        >= 1.5 => "مقبول",
        _ => "متعثر",
    };

    /// <summary>A teacher's lessons of the week, each with its class, subject and the subject's colour.</summary>
    private static async Task<IEnumerable<object>> LessonsOfAsync(SchoolsDbContext db, Guid teacherId, DayOfWeek[]? workingDays = null, int? periodsPerDay = null) =>
        (await db.TimetableSlots.Where(s => s.ClassSubject!.TeacherId == teacherId && s.ClassRoom!.AcademicYear!.IsCurrent)
            .OrderBy(s => s.Period)
            .Select(s => new
            {
                s.Day, s.Period, Class = s.ClassRoom!.GradeLevel!.Name + " - " + s.ClassRoom.Name,
                Subject = s.ClassSubject!.Subject!.Name, s.ClassSubject.SubjectId, s.ClassSubject.Subject.ColorIndex,
            }).ToListAsync())
        .Where(l => (workingDays is null || workingDays.Contains(l.Day)) && (periodsPerDay is null || l.Period <= periodsPerDay))
        .Select(l => (object)new { day = (int)l.Day, period = l.Period, @class = l.Class, subject = l.Subject, color = Ui.SubjectColor(l.SubjectId, l.ColorIndex) });

    private static Task<Guid?> TeacherIdAsync(ClaimsPrincipal user, SchoolsDbContext db)
    {
        var userId = UserId(user);
        return db.Teachers.Where(t => t.UserId == userId && t.IsActive).Select(t => (Guid?)t.Id).SingleOrDefaultAsync();
    }

    /// <summary>This year's classes of the guardian's children; of one child when given.</summary>
    private static Task<List<Guid>> ChildrenClassesAsync(ClaimsPrincipal user, SchoolsDbContext db, Guid? studentId = null)
    {
        var userId = UserId(user);
        return db.Enrollments
            .Where(e => e.ClassRoom!.AcademicYear!.IsCurrent && (studentId == null || e.StudentId == studentId)
                && e.Student!.Guardians.Any(link => link.Guardian!.UserId == userId))
            .Select(e => e.ClassRoomId).Distinct().ToListAsync();
    }

    private static void MapAppApi(RouteGroupBuilder api)
    {
        MapTeacher(api.MapGroup("/teacher").RequireAuthorization(Bearer(Roles.Teacher)));
        MapStaff(api);
        MapAdmin(api.MapGroup("/admin").RequireAuthorization(Bearer(Roles.SchoolAdmin)));
        MapGuardian(api.MapGroup("/guardian/children/{studentId:guid}").RequireAuthorization(Bearer(Roles.Guardian)));
        MapShared(api);
    }

    private static void MapTeacher(RouteGroupBuilder teacher)
    {
        // The teacher's own lessons through the week.
        teacher.MapGet("/timetable", async (ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            var schoolId = Guid.Parse(user.FindFirstValue(AppClaims.School)!);
            var settings = await db.Schools.Where(s => s.Id == schoolId)
                .Select(s => new { s.WorkingDays, s.PeriodsPerDay }).SingleAsync();
            return Results.Ok(await LessonsOfAsync(db, me, Ui.WorkingDays(settings.WorkingDays), settings.PeriodsPerDay));
        });

        // What the teacher teaches, and to whom: the choices for a task, an exam or an evaluation.
        teacher.MapGet("/subjects", async (ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            return Results.Ok(await db.ClassSubjects
                .Where(l => l.TeacherId == me && l.ClassRoom!.AcademicYear!.IsCurrent)
                .OrderBy(l => l.ClassRoom!.GradeLevel!.Order).ThenBy(l => l.ClassRoom!.Name).ThenBy(l => l.Subject!.Name)
                .Select(l => new
                {
                    id = l.Id, classId = l.ClassRoomId,
                    @class = l.ClassRoom!.GradeLevel!.Name + " - " + l.ClassRoom.Name,
                    subject = l.Subject!.Name,
                    students = l.ClassRoom.Enrollments.Where(e => e.Student!.IsActive).OrderBy(e => e.Student!.FullName)
                        .Select(e => new { id = e.StudentId, name = e.Student!.FullName }),
                }).ToListAsync());
        });

        teacher.MapGet("/assignments", async (ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            return Results.Ok(await db.Assignments.Where(a => a.ClassSubject!.TeacherId == me && a.ClassSubject.ClassRoom!.AcademicYear!.IsCurrent)
                .OrderByDescending(a => a.DueOn).ThenByDescending(a => a.CreatedAt).Take(100)
                .Select(a => new
                {
                    id = a.Id, kind = (int)a.Kind, title = a.Title, details = a.Details, assignedOn = a.AssignedOn, dueOn = a.DueOn,
                    @class = a.ClassSubject!.ClassRoom!.GradeLevel!.Name + " - " + a.ClassSubject.ClassRoom.Name,
                    subject = a.ClassSubject.Subject!.Name,
                }).ToListAsync());
        });

        teacher.MapPost("/assignments", async (NewAssignment input, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            var today = Ui.Today;
            if (string.IsNullOrWhiteSpace(input.Title) || input.DueOn is not { } dueOn || dueOn < today || input.Kind is < 0 or > 1)
                return Results.BadRequest(new { error = "اكتب عنوان المهمة واختر موعد تسليم من اليوم فصاعداً." });
            // A teacher gives tasks only in what they teach.
            if (!await db.ClassSubjects.AnyAsync(l => l.Id == input.ClassSubjectId && l.TeacherId == me))
                return Results.BadRequest(new { error = "اختر المادة والشعبة." });
            var assignment = new Assignment
            {
                ClassSubjectId = input.ClassSubjectId, Kind = (AssignmentKind)input.Kind, Title = input.Title.Trim(),
                Details = string.IsNullOrWhiteSpace(input.Details) ? null : input.Details.Trim(), AssignedOn = today, DueOn = dueOn,
            };
            db.Assignments.Add(assignment);
            await db.SaveChangesAsync();
            return Results.Ok(new { id = assignment.Id });
        });

        teacher.MapDelete("/assignments/{id:guid}", async (Guid id, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            var assignment = await db.Assignments.SingleOrDefaultAsync(a => a.Id == id && a.ClassSubject!.TeacherId == me);
            if (assignment is null) return Results.NotFound();
            db.Assignments.Remove(assignment);
            return await db.TrySaveAsync() ? Results.NoContent() : Results.Conflict(new { error = "للمهمة نتائج مسجلة فلا تُحذف." });
        });

        teacher.MapGet("/exams", async (ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            return Results.Ok(await db.Exams.Where(x => x.ClassSubject!.TeacherId == me && x.ClassSubject.ClassRoom!.AcademicYear!.IsCurrent)
                .OrderByDescending(x => x.HeldOn).ThenByDescending(x => x.CreatedAt)
                .Select(x => new
                {
                    id = x.Id, title = x.Title, heldOn = x.HeldOn, maxMark = x.MaxMark,
                    @class = x.ClassSubject!.ClassRoom!.GradeLevel!.Name + " - " + x.ClassSubject.ClassRoom.Name,
                    subject = x.ClassSubject.Subject!.Name,
                    students = x.ClassSubject.ClassRoom.Enrollments.Count(e => e.Student!.IsActive),
                    marked = x.Marks.Count(m => m.Mark != null),
                }).ToListAsync());
        });

        teacher.MapPost("/exams", async (NewExam input, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            if (string.IsNullOrWhiteSpace(input.Title) || input.HeldOn is not { } heldOn || input.MaxMark is not (> 0 and <= 1000))
                return Results.BadRequest(new { error = "اكتب اسم الامتحان وتاريخه والعلامة الكاملة." });
            if (!await db.ClassSubjects.AnyAsync(l => l.Id == input.ClassSubjectId && l.TeacherId == me))
                return Results.BadRequest(new { error = "اختر المادة والشعبة." });
            var exam = new Exam { ClassSubjectId = input.ClassSubjectId, Title = input.Title.Trim(), HeldOn = heldOn, MaxMark = input.MaxMark.Value };
            db.Exams.Add(exam);
            await db.SaveChangesAsync();
            return Results.Ok(new { id = exam.Id });
        });

        // An exam with every student of its class and the mark each has so far.
        teacher.MapGet("/exams/{id:guid}", async (Guid id, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            var exam = await db.Exams.Where(x => x.Id == id && x.ClassSubject!.TeacherId == me)
                .Select(x => new
                {
                    x.Id, x.Title, x.HeldOn, x.MaxMark, ClassId = x.ClassSubject!.ClassRoomId,
                    Class = x.ClassSubject.ClassRoom!.GradeLevel!.Name + " - " + x.ClassSubject.ClassRoom.Name,
                    Subject = x.ClassSubject.Subject!.Name,
                }).SingleOrDefaultAsync();
            if (exam is null) return Results.NotFound();
            var marks = await db.ExamMarks.Where(m => m.ExamId == id).ToDictionaryAsync(m => m.StudentId);
            var students = await db.Enrollments.Where(e => e.ClassRoomId == exam.ClassId && e.Student!.IsActive)
                .OrderBy(e => e.Student!.FullName).Select(e => new { e.StudentId, e.Student!.FullName }).ToListAsync();
            return Results.Ok(new
            {
                id = exam.Id, title = exam.Title, heldOn = exam.HeldOn, maxMark = exam.MaxMark, @class = exam.Class, subject = exam.Subject,
                students = students.Select(s => new
                {
                    id = s.StudentId, name = s.FullName,
                    mark = marks.GetValueOrDefault(s.StudentId)?.Mark, note = marks.GetValueOrDefault(s.StudentId)?.TeacherNote,
                }),
            });
        });

        // Saves the marks sent; a student left without a mark stays unmarked.
        teacher.MapPut("/exams/{id:guid}/marks", async (Guid id, List<MarkInput> input, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            var exam = await db.Exams.Include(x => x.Marks).SingleOrDefaultAsync(x => x.Id == id && x.ClassSubject!.TeacherId == me);
            if (exam is null) return Results.NotFound();
            var classId = await db.ClassSubjects.Where(l => l.Id == exam.ClassSubjectId).Select(l => l.ClassRoomId).SingleAsync();
            var enrolled = await db.Enrollments.Where(e => e.ClassRoomId == classId).Select(e => e.StudentId).ToListAsync();
            foreach (var line in input)
            {
                if (!enrolled.Contains(line.StudentId))
                    return Results.BadRequest(new { error = "أحد الطلاب ليس في هذه الشعبة." });
                if (line.Mark is < 0 || line.Mark > exam.MaxMark)
                    return Results.BadRequest(new { error = $"العلامة تكون بين 0 و{exam.MaxMark.Money()}." });
                var mark = exam.Marks.FirstOrDefault(m => m.StudentId == line.StudentId);
                // Added through the set: a row found only through the exam would be taken for an existing one.
                if (mark is null) db.ExamMarks.Add(mark = new ExamMark { ExamId = exam.Id, StudentId = line.StudentId });
                mark.Mark = line.Mark;
                mark.TeacherNote = string.IsNullOrWhiteSpace(line.Note) ? null : line.Note.Trim();
            }
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        teacher.MapDelete("/exams/{id:guid}", async (Guid id, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            var exam = await db.Exams.Include(x => x.Marks).SingleOrDefaultAsync(x => x.Id == id && x.ClassSubject!.TeacherId == me);
            if (exam is null) return Results.NotFound();
            db.ExamMarks.RemoveRange(exam.Marks);
            db.Exams.Remove(exam);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // This week's evaluation of each student in one of the teacher's subjects.
        teacher.MapGet("/evaluations", async (Guid classSubjectId, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            var week = WeekStart(Ui.Today);
            return Results.Ok(await db.StudentEvaluations
                .Where(e => e.ClassSubjectId == classSubjectId && e.ClassSubject!.TeacherId == me && e.WrittenOn >= week)
                .Select(e => new { studentId = e.StudentId, rating = e.Rating, comment = e.Comment }).ToListAsync());
        });

        // One evaluation of a student in a subject per week: sending it again changes it.
        teacher.MapPost("/evaluations", async (NewEvaluation input, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
            if (input.Rating is < 1 or > 5) return Results.BadRequest(new { error = "اختر تقييماً من 1 إلى 5." });
            var classId = await db.ClassSubjects.Where(l => l.Id == input.ClassSubjectId && l.TeacherId == me)
                .Select(l => (Guid?)l.ClassRoomId).SingleOrDefaultAsync();
            if (classId is null || !await db.Enrollments.AnyAsync(e => e.ClassRoomId == classId && e.StudentId == input.StudentId))
                return Results.BadRequest(new { error = "هذا الطالب ليس في شعبتك." });
            var today = Ui.Today;
            var week = WeekStart(today);
            var evaluation = await db.StudentEvaluations.FirstOrDefaultAsync(e =>
                e.StudentId == input.StudentId && e.ClassSubjectId == input.ClassSubjectId && e.WrittenOn >= week);
            if (evaluation is null)
                db.StudentEvaluations.Add(evaluation = new StudentEvaluation { StudentId = input.StudentId, ClassSubjectId = input.ClassSubjectId, Comment = "" });
            (evaluation.WrittenOn, evaluation.Rating, evaluation.Comment) = (today, input.Rating, input.Comment?.Trim() ?? "");
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }

    /// <summary>What teachers and the administration share: the school radio and their meetings.</summary>
    private static void MapStaff(RouteGroupBuilder api)
    {
        var staff = Bearer(Roles.Teacher, Roles.SchoolAdmin);
        var admin = Bearer(Roles.SchoolAdmin);

        // This week's radio topics and what comes after.
        api.MapGet("/radio", async (SchoolsDbContext db) =>
        {
            var week = WeekStart(Ui.Today);
            return await db.RadioTopics.Where(r => r.Day >= week).OrderBy(r => r.Day).ThenByDescending(r => r.WholeWeek).Take(60)
                .Select(r => new
                {
                    id = r.Id, day = r.Day, wholeWeek = r.WholeWeek, title = r.Title, details = r.Details,
                    @class = r.ClassRoom == null ? null : r.ClassRoom.GradeLevel!.Name + " - " + r.ClassRoom.Name,
                    teacher = r.Teacher == null ? null : r.Teacher.FullName,
                }).ToListAsync();
        }).RequireAuthorization(staff);

        api.MapPost("/radio", async (NewRadio input, SchoolsDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(input.Title) || input.Day is not { } day)
                return Results.BadRequest(new { error = "اكتب موضوع الإذاعة واختر اليوم." });
            // The ids come from the app: accept them only if they are this school's.
            if ((input.ClassRoomId is { } room && !await db.ClassRooms.AnyAsync(c => c.Id == room))
                || (input.TeacherId is { } teacher && !await db.Teachers.AnyAsync(t => t.Id == teacher)))
                return Results.BadRequest(new { error = "اختر الشعبة والمعلم من القائمة." });
            var topic = new RadioTopic
            {
                Day = input.WholeWeek ? WeekStart(day) : day, WholeWeek = input.WholeWeek, Title = input.Title.Trim(),
                Details = string.IsNullOrWhiteSpace(input.Details) ? null : input.Details.Trim(),
                ClassRoomId = input.ClassRoomId, TeacherId = input.TeacherId,
            };
            db.RadioTopics.Add(topic);
            await db.SaveChangesAsync();
            return Results.Ok(new { id = topic.Id });
        }).RequireAuthorization(admin);

        api.MapDelete("/radio/{id:guid}", async (Guid id, SchoolsDbContext db) =>
        {
            db.RadioTopics.RemoveRange(await db.RadioTopics.Where(r => r.Id == id).ToListAsync());
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(admin);

        // A teacher sees their own meetings and those for all teachers; the administration sees all.
        api.MapGet("/meetings", async (ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            var me = user.IsInRole(Roles.SchoolAdmin) ? null : await TeacherIdAsync(user, db);
            if (me is null && !user.IsInRole(Roles.SchoolAdmin)) return Forbidden;
            var since = Ui.Today.AddDays(-30);
            return Results.Ok(await db.StaffMeetings
                .Where(m => m.Day >= since && (me == null || m.TeacherId == null || m.TeacherId == me))
                .OrderByDescending(m => m.Day).ThenBy(m => m.At)
                .Select(m => new
                {
                    id = m.Id, day = m.Day, at = m.At, topic = m.Topic, notes = m.Notes,
                    teacher = m.Teacher == null ? null : m.Teacher.FullName,
                    requestedByTeacher = m.RequestedByTeacher, confirmed = m.Confirmed,
                }).ToListAsync());
        }).RequireAuthorization(staff);

        // The administration sets a meeting; a teacher asks for one, to be confirmed.
        api.MapPost("/meetings", async (NewMeeting input, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(input.Topic) || input.Day is not { } day || day < Ui.Today)
                return Results.BadRequest(new { error = "اكتب موضوع الاجتماع واختر يوماً من اليوم فصاعداً." });
            var meeting = new StaffMeeting
            {
                Day = day, At = input.At, Topic = input.Topic.Trim(),
                Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(),
            };
            if (user.IsInRole(Roles.SchoolAdmin))
            {
                if (input.TeacherId is { } teacher && !await db.Teachers.AnyAsync(t => t.Id == teacher))
                    return Results.BadRequest(new { error = "اختر المعلم من القائمة." });
                meeting.TeacherId = input.TeacherId;
            }
            else
            {
                if (await TeacherIdAsync(user, db) is not { } me) return Forbidden;
                (meeting.TeacherId, meeting.RequestedByTeacher, meeting.Confirmed) = (me, true, false);
            }
            db.StaffMeetings.Add(meeting);
            await Notifications.MeetingAsync(db, Guid.Parse(user.FindFirstValue(AppClaims.School)!), meeting);
            await db.SaveChangesAsync();
            return Results.Ok(new { id = meeting.Id });
        }).RequireAuthorization(staff);

        api.MapPost("/meetings/{id:guid}/confirm", async (Guid id, SchoolsDbContext db) =>
        {
            var meeting = await db.StaffMeetings.SingleOrDefaultAsync(m => m.Id == id);
            if (meeting is null) return Results.NotFound();
            meeting.Confirmed = true;
            await Notifications.MeetingAsync(db, meeting.SchoolId, meeting);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(admin);

        // The administration removes any meeting; a teacher only their own request not yet confirmed.
        api.MapDelete("/meetings/{id:guid}", async (Guid id, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            var meeting = await db.StaffMeetings.SingleOrDefaultAsync(m => m.Id == id);
            if (meeting is null) return Results.NotFound();
            if (!user.IsInRole(Roles.SchoolAdmin))
            {
                var me = await TeacherIdAsync(user, db);
                if (me is null || meeting.TeacherId != me || !meeting.RequestedByTeacher || meeting.Confirmed) return Forbidden;
            }
            db.Notifications.RemoveRange(await db.Notifications.Where(n => n.SourceId == meeting.Id).ToListAsync());
            db.StaffMeetings.Remove(meeting);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(staff);
    }

    private static void MapAdmin(RouteGroupBuilder admin)
    {
        admin.MapGet("/summary", async (SchoolsDbContext db) =>
        {
            var today = Ui.Today;
            var week = WeekStart(today);
            return new
            {
                students = await db.Students.CountAsync(s => s.IsActive),
                teachers = await db.Teachers.CountAsync(t => t.IsActive),
                classes = await db.ClassRooms.CountAsync(c => c.AcademicYear!.IsCurrent),
                tasksThisWeek = await db.Assignments.CountAsync(a => a.AssignedOn >= week),
                openComplaints = await db.StudentComplaints.CountAsync(c => c.ResolvedOn == null),
                meetingsToConfirm = await db.StaffMeetings.CountAsync(m => !m.Confirmed && m.Day >= today),
            };
        });

        // Every teacher with how their work is going this week.
        admin.MapGet("/teachers", async (SchoolsDbContext db) =>
        {
            var today = Ui.Today;
            var week = WeekStart(today);
            return await db.Teachers.Where(t => t.IsActive).OrderBy(t => t.FullName)
                .Select(t => new
                {
                    id = t.Id, name = t.FullName, specialty = t.Specialty, hasAccount = t.UserId != null,
                    subjects = db.ClassSubjects.Count(l => l.TeacherId == t.Id && l.ClassRoom!.AcademicYear!.IsCurrent),
                    periods = db.TimetableSlots.Count(s => s.ClassSubject!.TeacherId == t.Id && s.ClassRoom!.AcademicYear!.IsCurrent),
                    tasksThisWeek = db.Assignments.Count(a => a.ClassSubject!.TeacherId == t.Id && a.AssignedOn >= week),
                    evaluationsThisWeek = db.StudentEvaluations.Count(e => e.ClassSubject!.TeacherId == t.Id && e.WrittenOn >= week),
                    exams = db.Exams.Count(x => x.ClassSubject!.TeacherId == t.Id && x.ClassSubject.ClassRoom!.AcademicYear!.IsCurrent),
                    examsWaitingMarks = db.Exams.Count(x => x.ClassSubject!.TeacherId == t.Id && x.HeldOn <= today && !x.Marks.Any(m => m.Mark != null)),
                }).ToListAsync();
        });

        admin.MapGet("/teachers/{id:guid}", async (Guid id, SchoolsDbContext db) =>
        {
            var teacher = await db.Teachers.Where(t => t.Id == id).Select(t => new { t.FullName, t.Specialty }).SingleOrDefaultAsync();
            if (teacher is null) return Results.NotFound();
            return Results.Ok(new
            {
                name = teacher.FullName, specialty = teacher.Specialty,
                subjects = await db.ClassSubjects.Where(l => l.TeacherId == id && l.ClassRoom!.AcademicYear!.IsCurrent)
                    .OrderBy(l => l.ClassRoom!.GradeLevel!.Order).ThenBy(l => l.ClassRoom!.Name)
                    .Select(l => new { @class = l.ClassRoom!.GradeLevel!.Name + " - " + l.ClassRoom.Name, subject = l.Subject!.Name }).ToListAsync(),
                timetable = await LessonsOfAsync(db, id),
                assignments = await db.Assignments.Where(a => a.ClassSubject!.TeacherId == id)
                    .OrderByDescending(a => a.AssignedOn).ThenByDescending(a => a.CreatedAt).Take(15)
                    .Select(a => new
                    {
                        kind = (int)a.Kind, title = a.Title, assignedOn = a.AssignedOn, dueOn = a.DueOn,
                        @class = a.ClassSubject!.ClassRoom!.GradeLevel!.Name + " - " + a.ClassSubject.ClassRoom.Name,
                        subject = a.ClassSubject.Subject!.Name,
                    }).ToListAsync(),
                exams = await db.Exams.Where(x => x.ClassSubject!.TeacherId == id)
                    .OrderByDescending(x => x.HeldOn).Take(15)
                    .Select(x => new
                    {
                        title = x.Title, heldOn = x.HeldOn,
                        @class = x.ClassSubject!.ClassRoom!.GradeLevel!.Name + " - " + x.ClassSubject.ClassRoom.Name,
                        subject = x.ClassSubject.Subject!.Name,
                        students = x.ClassSubject.ClassRoom.Enrollments.Count(e => e.Student!.IsActive),
                        marked = x.Marks.Count(m => m.Mark != null),
                    }).ToListAsync(),
            });
        });

        // The choices the administration needs when it sets a meeting or a radio topic.
        admin.MapGet("/choices", async (SchoolsDbContext db) => new
        {
            teachers = await db.Teachers.Where(t => t.IsActive).OrderBy(t => t.FullName).Select(t => new { id = t.Id, name = t.FullName }).ToListAsync(),
            classes = (await db.CurrentClassesAsync()).Select(c => new { id = c.Id, name = c.Label }),
        });
    }

    /// <summary>One child of the signed-in guardian; anybody else's child is "not found".</summary>
    private static void MapGuardian(RouteGroupBuilder child)
    {
        // How the child's week went: one word, what the teachers wrote, and the week's tasks.
        child.MapGet("/week", async (Guid studentId, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            var classes = await ChildrenClassesAsync(user, db, studentId);
            var userId = UserId(user);
            if (!await db.StudentGuardians.AnyAsync(link => link.StudentId == studentId && link.Guardian!.UserId == userId))
                return Results.NotFound();
            var week = WeekStart(Ui.Today);
            var weekEnd = week.AddDays(6);
            var evaluations = await db.StudentEvaluations.Where(e => e.StudentId == studentId && e.WrittenOn >= week)
                .OrderByDescending(e => e.WrittenOn)
                .Select(e => new
                {
                    subject = e.ClassSubject == null ? null : e.ClassSubject.Subject!.Name,
                    rating = e.Rating, comment = e.Comment, day = e.WrittenOn,
                }).ToListAsync();
            var rated = evaluations.Where(e => e.rating != null).Select(e => (double)e.rating!.Value).ToList();
            double? rating = rated.Count == 0 ? null : Math.Round(rated.Average(), 1);
            return Results.Ok(new
            {
                weekStart = week, weekEnd, word = WeekWord(rating), rating, evaluations,
                tasks = await db.Assignments
                    .Where(a => classes.Contains(a.ClassSubject!.ClassRoomId) && a.DueOn >= week && a.AssignedOn <= weekEnd)
                    .OrderBy(a => a.DueOn)
                    .Select(a => new
                    {
                        kind = (int)a.Kind, title = a.Title, details = a.Details, dueOn = a.DueOn,
                        subject = a.ClassSubject!.Subject!.Name, teacher = a.ClassSubject.Teacher == null ? null : a.ClassSubject.Teacher.FullName,
                    }).ToListAsync(),
                complaints = await db.StudentComplaints.Where(c => c.StudentId == studentId && c.Day >= week)
                    .Select(c => new { title = c.Title, day = c.Day, resolved = c.ResolvedOn != null }).ToListAsync(),
            });
        });

        // The child's exams this year with the mark in each.
        child.MapGet("/marks", async (Guid studentId, ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            var classes = await ChildrenClassesAsync(user, db, studentId);
            var userId = UserId(user);
            if (!await db.StudentGuardians.AnyAsync(link => link.StudentId == studentId && link.Guardian!.UserId == userId))
                return Results.NotFound();
            var exams = await db.Exams.Where(x => classes.Contains(x.ClassSubject!.ClassRoomId))
                .OrderByDescending(x => x.HeldOn)
                .Select(x => new
                {
                    title = x.Title, subject = x.ClassSubject!.Subject!.Name, heldOn = x.HeldOn, maxMark = x.MaxMark,
                    mark = x.Marks.Where(m => m.StudentId == studentId).Select(m => m.Mark).FirstOrDefault(),
                    note = x.Marks.Where(m => m.StudentId == studentId).Select(m => m.TeacherNote).FirstOrDefault(),
                }).ToListAsync();
            var marked = exams.Where(x => x.mark != null && x.maxMark > 0).ToList();
            return Results.Ok(new
            {
                average = marked.Count == 0 ? (decimal?)null : Math.Round(marked.Average(x => x.mark!.Value / x.maxMark * 100), 1),
                exams,
            });
        });
    }

    /// <summary>Events and announcements, each person seeing what is meant for them.</summary>
    private static void MapShared(RouteGroupBuilder api)
    {
        // What the signed-in person was told, newest first, and how much of it they have not seen.
        api.MapGet("/notifications", async (ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            var me = UserId(user);
            return new
            {
                unread = await db.Notifications.CountAsync(n => n.UserId == me && n.ReadAt == null),
                items = await db.Notifications.Where(n => n.UserId == me).OrderByDescending(n => n.CreatedAt).Take(50)
                    .Select(n => new { id = n.Id, kind = (int)n.Kind, sourceId = n.SourceId, title = n.Title, body = n.Body, createdAt = n.CreatedAt, read = n.ReadAt != null })
                    .ToListAsync(),
            };
        }).RequireAuthorization(Bearer());

        api.MapPost("/notifications/read", async (ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            var me = UserId(user);
            await db.Notifications.Where(n => n.UserId == me && n.ReadAt == null).ExecuteUpdateAsync(set => set.SetProperty(n => n.ReadAt, DateTime.UtcNow));
            return Results.NoContent();
        }).RequireAuthorization(Bearer());

        api.MapGet("/events", async (ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            var guardian = user.IsInRole(Roles.Guardian);
            var classes = guardian ? await ChildrenClassesAsync(user, db) : [];
            var since = Ui.Today.AddDays(-14);
            return await db.SchoolEvents
                .Where(e => (e.EndsOn ?? e.StartsOn) >= since && (!guardian || e.ClassRoomId == null || classes.Contains(e.ClassRoomId.Value)))
                .OrderBy(e => e.StartsOn).Take(100)
                .Select(e => new
                {
                    id = e.Id, kind = (int)e.Kind, title = e.Title, details = e.Details, location = e.Location,
                    startsOn = e.StartsOn, endsOn = e.EndsOn, at = e.At,
                    @class = e.ClassRoom == null ? null : e.ClassRoom.GradeLevel!.Name + " - " + e.ClassRoom.Name,
                }).ToListAsync();
        }).RequireAuthorization(Bearer());

        api.MapGet("/announcements", async (ClaimsPrincipal user, SchoolsDbContext db) =>
        {
            var guardian = user.IsInRole(Roles.Guardian);
            var teacher = user.IsInRole(Roles.Teacher);
            var classes = guardian ? await ChildrenClassesAsync(user, db) : [];
            return await db.Announcements
                .Where(a => (!guardian || ((a.Audience != Audience.Teachers) && (a.ClassRoomId == null || classes.Contains(a.ClassRoomId.Value))))
                    && (!teacher || a.Audience == Audience.Everyone || a.Audience == Audience.Teachers))
                .OrderByDescending(a => a.PublishedOn).ThenByDescending(a => a.CreatedAt).Take(50)
                .Select(a => new
                {
                    id = a.Id, title = a.Title, body = a.Body, audience = (int)a.Audience, publishedOn = a.PublishedOn,
                    @class = a.ClassRoom == null ? null : a.ClassRoom.GradeLevel!.Name + " - " + a.ClassRoom.Name,
                }).ToListAsync();
        }).RequireAuthorization(Bearer());
    }
}
