using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Schools.Domain;
using Schools.Infrastructure;

namespace Schools.Web;

/// <summary>Makes a whole school to try the platform with: three grades of two
/// classes, a hundred students, five teachers with a full weekly timetable,
/// and accounts for the headmistress, the teachers and two parents.
/// Run on a developer's machine with <c>--seed-demo</c>.</summary>
public static class DemoSeed
{
    public const string SchoolName = "مدرسة الغراس الأساسية";
    public const string Password = "ghiras2026";

    private static readonly string[] Girls = ["ليان", "جنى", "سلمى", "تالا", "ميرا", "لين", "رهف", "سارة", "مريم", "نور", "هبة", "دانة", "ريما", "جود", "ملك", "شهد", "رغد", "لمى", "حلا", "آية", "زينة", "تسنيم", "بيسان", "ياسمين", "رزان"];
    private static readonly string[] Boys = ["كريم", "يوسف", "عمر", "أحمد", "محمد", "آدم", "زيد", "ريان", "حمزة", "علي", "خالد", "مالك", "أنس", "يزن", "قصي", "ليث", "تيم", "جاد", "سيف", "باسل", "رامي", "نادر", "وسيم", "أمير", "معتز"];
    private static readonly string[] Fathers = ["أحمد", "محمود", "خالد", "سامي", "ناصر", "عماد", "فادي", "ماهر", "وليد", "إياد", "جمال", "رائد", "هاني", "طارق", "نبيل", "باسم", "زياد", "مازن", "عادل", "حسام"];
    private static readonly string[] Families = ["المصري", "الخطيب", "النجار", "حداد", "عيسى", "صالح", "العمري", "شاهين", "قاسم", "منصور", "الأحمد", "درويش", "سلامة", "عودة", "بركات", "الشريف", "حمدان", "زيدان", "نصار", "الحلبي", "جابر", "عطية", "الزعبي", "كنعان", "مراد"];

    // What each class studies in a week: 17 lessons.
    private static readonly (string Name, int PerWeek)[] Subjects =
        [("اللغة العربية", 5), ("الرياضيات", 4), ("اللغة الإنجليزية", 3), ("العلوم", 3), ("التربية الإسلامية", 2)];

    private static readonly (string Name, string Specialty, string Email, decimal Salary)[] Teachers =
    [
        ("سلمى الخطيب", "لغة عربية", "salma@ghiras.demo", 3200),
        ("هبة النجار", "رياضيات", "hiba@ghiras.demo", 3200),
        ("ريم حداد", "معلمة صف", "reem@ghiras.demo", 3000),
        ("دانا عيسى", "لغة إنجليزية", "dana@ghiras.demo", 3100),
        ("آمنة صالح", "علوم", "amna@ghiras.demo", 3100),
    ];

    /// <summary>Who teaches a subject to a class. Classes are numbered 0 to 5: 1A, 1B, 2A, 2B, 3A, 3B.
    /// It gives the teachers 20, 21, 21, 20 and 20 lessons a week.</summary>
    public static int TeacherOf(int subject, int room) => subject switch
    {
        0 => room <= 3 ? 0 : room == 4 ? 1 : 2,     // Arabic: Salma in grades 1 and 2, Hiba in 3A, Reem in 3B
        1 => room <= 3 ? 1 : 2,                     // Maths: Hiba in grades 1 and 2, Reem in grade 3
        2 => 3,                                     // English: Dana everywhere
        3 => 4,                                     // Science: Amna everywhere
        _ => room <= 3 ? 2 : room == 4 ? 3 : 4,     // Islamic education: Reem in grades 1 and 2, Dana in 3A, Amna in 3B
    };

    private const int Days = 5, Periods = 5;        // Sunday to Thursday, five lessons a day

    public static async Task RunAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        // Everything is written as the platform does, each row with its school set by hand.
        await using var db = new SchoolsDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<SchoolsDbContext>>(), FixedTenant.Platform);
        if (await db.Schools.AnyAsync(s => s.Name == SchoolName))
        {
            Console.WriteLine($"«{SchoolName}» is already there; nothing was added.");
            return;
        }

        var school = new School { Name = SchoolName, City = "رام الله" };
        db.Schools.Add(school);
        await db.SaveChangesAsync();
        T Own<T>(T row) where T : SchoolEntity
        {
            row.SchoolId = school.Id;
            return row;
        }
        async Task<Guid> AccountAsync(string email, string name, string role)
        {
            var user = new AppUser { UserName = email, Email = email, FullName = name, SchoolId = school.Id };
            var created = await users.CreateAsync(user, Password);
            if (!created.Succeeded) throw new InvalidOperationException($"Cannot create {email}: " + string.Join("; ", created.Errors.Select(e => e.Description)));
            await users.AddToRoleAsync(user, role);
            return user.Id;
        }

        await AccountAsync("modira@ghiras.demo", "المديرة نوال العمري", Roles.SchoolAdmin);

        var year = Own(new AcademicYear { Name = "2026/2027", StartsOn = new(2026, 9, 1), EndsOn = new(2027, 6, 30), IsCurrent = true });
        var rooms = new List<ClassRoom>();
        foreach (var (grade, order) in new[] { ("الصف الأول", 1), ("الصف الثاني", 2), ("الصف الثالث", 3) })
        {
            var level = Own(new GradeLevel { Name = grade, Order = order });
            foreach (var section in new[] { "أ", "ب" })
                rooms.Add(Own(new ClassRoom { AcademicYear = year, GradeLevel = level, Name = section }));
        }

        var teachers = new List<Teacher>();
        foreach (var (name, specialty, email, salary) in Teachers)
            teachers.Add(Own(new Teacher
            {
                FullName = name, Specialty = specialty, BaseSalary = salary, HiredOn = new(2024, 9, 1),
                UserId = await AccountAsync(email, name, Roles.Teacher),
            }));
        for (var room = 0; room < rooms.Count; room++)
            rooms[room].HomeroomTeacher = teachers[TeacherOf(0, room)];

        var subjects = Subjects.Select((s, i) => Own(new Subject { Name = s.Name, ColorIndex = i })).ToList();
        var links = new ClassSubject[rooms.Count, subjects.Count];
        for (var room = 0; room < rooms.Count; room++)
            for (var subject = 0; subject < subjects.Count; subject++)
                links[room, subject] = Own(new ClassSubject { ClassRoom = rooms[room], Subject = subjects[subject], Teacher = teachers[TeacherOf(subject, room)] });
        db.AddRange(links.Cast<ClassSubject>());

        foreach (var (room, subject, day, period) in Timetable(rooms.Count))
            db.Add(Own(new TimetableSlot { ClassRoom = rooms[room], ClassSubject = links[room, subject], Day = (DayOfWeek)day, Period = period }));

        // A hundred students: 17 in each class of the first two grades, 16 in each of the third.
        var random = new Random(2026);
        var names = new HashSet<string>();
        var students = new List<(Student Student, int Room)>();
        var number = 1001;
        for (var room = 0; room < rooms.Count; room++)
            for (var i = 0; i < (room < 4 ? 17 : 16); i++)
            {
                string name;
                var girl = random.Next(2) == 0;
                do
                {
                    name = $"{(girl ? Girls : Boys)[random.Next(25)]} {Fathers[random.Next(Fathers.Length)]} {Families[random.Next(Families.Length)]}";
                } while (!names.Add(name));
                var born = new DateOnly(2020 - room / 2, 1, 1).AddDays(random.Next(365));
                var student = Own(new Student { FullName = name, StudentNumber = (number++).ToString(), BornOn = born, Gender = girl ? Gender.Female : Gender.Male });
                student.Enrollments.Add(Own(new Enrollment { ClassRoom = rooms[room] }));
                students.Add((student, room));
                db.Add(student);
            }

        // A father with a child in 1A and another in 3B, and a mother with a child in 2A.
        var elder = students.First(s => s.Room == 5).Student;
        var younger = students.First(s => s.Room == 0).Student;
        (elder.FullName, younger.FullName) = ("يوسف خالد المصري", "ليان خالد المصري");
        (elder.Gender, younger.Gender) = (Gender.Male, Gender.Female);
        var father = Own(new Guardian { FullName = "خالد المصري", Phone = "0599100200", UserId = await AccountAsync("khaled@ghiras.demo", "خالد المصري", Roles.Guardian) });
        db.Add(Own(new StudentGuardian { Student = elder, Guardian = father, Relation = "الأب" }));
        db.Add(Own(new StudentGuardian { Student = younger, Guardian = father, Relation = "الأب" }));
        var only = students.First(s => s.Room == 2).Student;
        (only.FullName, only.Gender) = ("كريم ماهر شاهين", Gender.Male);
        var mother = Own(new Guardian { FullName = "منال شاهين", Phone = "0599300400", UserId = await AccountAsync("manal@ghiras.demo", "منال شاهين", Roles.Guardian) });
        db.Add(Own(new StudentGuardian { Student = only, Guardian = mother, Relation = "الأم" }));

        await db.SaveChangesAsync();

        Console.WriteLine($"Added «{SchoolName}»: {rooms.Count} classes, {students.Count} students, {teachers.Count} teachers.");
        for (var teacher = 0; teacher < teachers.Count; teacher++)
            Console.WriteLine($"  {Teachers[teacher].Email}: {await db.TimetableSlots.CountAsync(s => s.ClassSubject!.TeacherId == teachers[teacher].Id)} lessons a week");
        Console.WriteLine($"All accounts use the password {Password}: modira@ghiras.demo, the teachers above, khaled@ghiras.demo, manal@ghiras.demo.");
    }

    /// <summary>Puts every lesson of the week in a day and a period so that no
    /// class and no teacher is in two places at once, a class has a subject at
    /// most once a day, and lessons come as early in the day as they can.</summary>
    public static List<(int Room, int Subject, int Day, int Period)> Timetable(int rooms)
    {
        var lessons = new List<(int Room, int Subject)>();
        for (var room = 0; room < rooms; room++)
            for (var subject = 0; subject < Subjects.Length; subject++)
                lessons.AddRange(Enumerable.Repeat((room, subject), Subjects[subject].PerWeek));

        for (var seed = 1; seed <= 5000; seed++)
        {
            var random = new Random(seed);
            var roomBusy = new bool[rooms, Days, Periods + 1];
            var teacherBusy = new bool[Teachers.Length, Days, Periods + 1];
            var taughtThatDay = new bool[rooms, Subjects.Length, Days];
            var result = new List<(int, int, int, int)>();
            var stuck = false;
            // The teachers with the fullest weeks are placed first, while there is still room.
            foreach (var (room, subject) in lessons.OrderBy(_ => random.Next()))
            {
                var teacher = TeacherOf(subject, room);
                var best = (Day: -1, Period: 0, Cost: int.MaxValue);
                for (var day = 0; day < Days; day++)
                    for (var period = 1; period <= Periods; period++)
                    {
                        if (roomBusy[room, day, period] || teacherBusy[teacher, day, period] || taughtThatDay[room, subject, day]) continue;
                        var cost = period * 10 + random.Next(10);
                        if (cost < best.Cost) best = (day, period, cost);
                    }
                if (best.Day < 0)
                {
                    stuck = true;
                    break;
                }
                roomBusy[room, best.Day, best.Period] = teacherBusy[teacher, best.Day, best.Period] = taughtThatDay[room, subject, best.Day] = true;
                result.Add((room, subject, best.Day, best.Period));
            }
            if (!stuck) return result;
        }
        throw new InvalidOperationException("No timetable was found.");
    }
}
