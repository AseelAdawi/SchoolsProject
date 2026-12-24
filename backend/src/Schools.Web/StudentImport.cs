using System.Globalization;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Schools.Domain;
using Schools.Infrastructure;

namespace Schools.Web;

public static class StudentImportEndpoints
{
    private const long MaxFileSize = 10 * 1024 * 1024;
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static void MapStudentImport(this WebApplication app)
    {
        app.MapGet("/students/import-template.xlsx", () =>
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Students");
            for (var i = 0; i < SupportedHeaders.Length; i++) sheet.Cell(1, i + 1).Value = SupportedHeaders[i];
            sheet.Row(1).Style.Font.Bold = true;
            sheet.Row(1).Style.Fill.BackgroundColor = XLColor.LightBlue;
            sheet.SheetView.FreezeRows(1);
            sheet.Range(1, 1, 1, SupportedHeaders.Length).SetAutoFilter();
            sheet.Columns().AdjustToContents();
            using var output = new MemoryStream();
            workbook.SaveAs(output);
            return Results.File(output.ToArray(), ExcelContentType, "students-import-template.xlsx");
        }).RequireAuthorization(new AuthorizeAttribute { Roles = Roles.SchoolAdmin });

        app.MapPost("/students/import-file", async (HttpContext http, SchoolsDbContext db, IAntiforgery antiforgery) =>
        {
            await antiforgery.ValidateRequestAsync(http);
            var form = await http.Request.ReadFormAsync();
            var file = form.Files.GetFile("File");
            if (file is null || file.Length == 0) return Error("اختر ملف Excel أولاً.");
            if (file.Length > MaxFileSize) return Error("حجم الملف أكبر من 10 ميغابايت.");
            if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) return Error("يجب أن يكون الملف بصيغة .xlsx.");

            var scope = form["Scope"].ToString().Trim().ToLowerInvariant();
            if (scope is not ("school" or "grade" or "class")) scope = "school";
            Guid? selectedGradeId = Guid.TryParse(form["GradeLevelId"], out var parsedGrade) ? parsedGrade : null;
            Guid? selectedRoomId = Guid.TryParse(form["ClassRoomId"], out var parsedRoom) ? parsedRoom : null;

            var rooms = await db.ClassRooms.Include(c => c.GradeLevel).Where(c => c.AcademicYear!.IsCurrent).ToListAsync();
            var room = selectedRoomId is { } roomId ? rooms.SingleOrDefault(r => r.Id == roomId) : null;
            var grade = selectedGradeId is { } gradeId ? await db.GradeLevels.SingleOrDefaultAsync(g => g.Id == gradeId) : null;
            if (scope == "class" && room is null) return Error("اختر الصف والشعبة المستهدفة.");
            if (scope == "grade" && grade is null) return Error("اختر الصف المستهدف.");
            if (scope == "class" && room is not null) grade = room.GradeLevel;

            try
            {
                await using var stream = file.OpenReadStream();
                using var workbook = new XLWorkbook(stream);
                var sheet = workbook.Worksheets.FirstOrDefault();
                if (sheet is null) return Error("ملف Excel لا يحتوي على ورقة عمل.");
                var firstRow = sheet.FirstRowUsed();
                var lastRow = sheet.LastRowUsed();
                if (firstRow is null || lastRow is null) return Error("ملف Excel فارغ.");

                IXLRow? headerRow = null;
                for (var rowNumber = firstRow.RowNumber(); rowNumber <= Math.Min(lastRow.RowNumber(), firstRow.RowNumber() + 9); rowNumber++)
                {
                    if (ReadColumns(sheet.Row(rowNumber)).ContainsKey("name")) { headerRow = sheet.Row(rowNumber); break; }
                }
                if (headerRow is null) return Error("يجب أن يحتوي الملف على عمود اسم الطالب أو الاسم الكامل أو Name.");
                var columns = ReadColumns(headerRow);
                if (scope != "class" && !columns.ContainsKey("grade")) return Error("أضف عمود الصف لأن نطاق الاستيراد يتضمن أكثر من شعبة.");
                if (scope != "class" && !columns.ContainsKey("section")) return Error("أضف عمود الشعبة لأن النظام يحتاج لمعرفة شعبة كل طالب.");

                var usedNumbers = (await db.Students.Where(s => s.StudentNumber != null).Select(s => s.StudentNumber!).ToListAsync())
                    .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var usedNationalIds = (await db.Students.Where(s => s.NationalId != null).Select(s => s.NationalId!).ToListAsync())
                    .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var guardians = await db.Guardians.ToListAsync();
                var imported = 0;
                var skipped = new List<string>();

                await using var transaction = await db.Database.BeginTransactionAsync();
                for (var rowNumber = headerRow.RowNumber() + 1; rowNumber <= lastRow.RowNumber(); rowNumber++)
                {
                    var row = sheet.Row(rowNumber);
                    var name = Cell(row, columns, "name");
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        if (RowHasData(row, columns)) skipped.Add($"السطر {rowNumber}: اسم الطالب فارغ");
                        continue;
                    }

                    var targetRoom = room;
                    if (targetRoom is null)
                    {
                        var rowGrade = scope == "grade" ? grade!.Name : Cell(row, columns, "grade");
                        var rowSection = Cell(row, columns, "section");
                        targetRoom = rooms.FirstOrDefault(r => SameGrade(r.GradeLevel!.Name, rowGrade) && SameSection(r.Name, rowSection));
                    }
                    if (targetRoom is null) { skipped.Add($"السطر {rowNumber}: الصف أو الشعبة غير موجودين في السنة الحالية"); continue; }

                    var studentNumber = NullIfEmpty(Cell(row, columns, "number"));
                    var nationalId = NullIfEmpty(Cell(row, columns, "nationalid"));
                    if (studentNumber is not null && !usedNumbers.Add(studentNumber)) { skipped.Add($"السطر {rowNumber}: رقم الطالب مستخدم أو مكرر"); continue; }
                    if (nationalId is not null && !usedNationalIds.Add(nationalId))
                    {
                        if (studentNumber is not null) usedNumbers.Remove(studentNumber);
                        skipped.Add($"السطر {rowNumber}: الرقم الوطني مستخدم أو مكرر");
                        continue;
                    }

                    var student = new Student
                    {
                        FullName = name,
                        StudentNumber = studentNumber,
                        NationalId = nationalId,
                        Phone = NullIfEmpty(Cell(row, columns, "phone")),
                        Address = NullIfEmpty(Cell(row, columns, "address")),
                        BornOn = ParseDate(Cell(row, columns, "born")),
                        Gender = ParseGender(Cell(row, columns, "gender")),
                        BusSubscribed = ParseBool(Cell(row, columns, "bus")),
                        BusFee = ParseMoney(Cell(row, columns, "busfee"))
                    };
                    var busZoneName = Cell(row, columns, "zone");
                    if (!string.IsNullOrWhiteSpace(busZoneName))
                    {
                        var busZone = await db.BusZones.SingleOrDefaultAsync(z => z.IsActive && z.Name == busZoneName);
                        if (busZone is null) { UndoKeys(); skipped.Add($"السطر {rowNumber}: منطقة الباص غير موجودة"); continue; }
                        student.BusZoneId = busZone.Id;
                        student.BusSubscribed = true;
                        student.BusFee ??= busZone.Fare;
                    }
                    if (student.BusSubscribed && student.BusFee is null) { UndoKeys(); skipped.Add($"السطر {rowNumber}: اشترك الطالب بالباص دون أجرة أو منطقة"); continue; }

                    student.Enrollments.Add(new Enrollment { ClassRoomId = targetRoom.Id });
                    db.Students.Add(student);
                    AddGuardian(row, columns, student, guardians, db);
                    imported++;

                    void UndoKeys()
                    {
                        if (studentNumber is not null) usedNumbers.Remove(studentNumber);
                        if (nationalId is not null) usedNationalIds.Remove(nationalId);
                    }
                }

                if (imported == 0) return Error(skipped.Count == 0 ? "لم يتم العثور على طلاب في الملف." : string.Join("؛ ", skipped.Take(8)));
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                var destination = scope == "class" ? $"{room!.GradeLevel!.Name} - {room.Name}" : scope == "grade" ? $"صف {grade!.Name}" : "المدرسة كاملة";
                var message = $"تم استيراد {imported} طالب إلى {destination}";
                if (skipped.Count > 0) message += $"، وتم تجاوز {skipped.Count} صف: {string.Join("؛ ", skipped.Take(5))}";
                return Results.Redirect("/students/import?success=" + Uri.EscapeDataString(message));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return Error("تعذر قراءة ملف Excel: " + ex.Message);
            }

            IResult Error(string message) => Results.Redirect("/students/import?error=" + Uri.EscapeDataString(message));
        }).RequireAuthorization(new AuthorizeAttribute { Roles = Roles.SchoolAdmin });
    }

    private static void AddGuardian(IXLRow row, IReadOnlyDictionary<string, int> columns, Student student, List<Guardian> guardians, SchoolsDbContext db)
    {
        var name = Cell(row, columns, "guardianname");
        var phone = Cell(row, columns, "guardianphone");
        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(phone)) return;
        var guardian = guardians.FirstOrDefault(g => !string.IsNullOrWhiteSpace(phone) && string.Equals(g.Phone, phone, StringComparison.OrdinalIgnoreCase));
        if (guardian is null)
        {
            guardian = new Guardian { FullName = string.IsNullOrWhiteSpace(name) ? "ولي أمر" : name, Phone = NullIfEmpty(phone) };
            db.Guardians.Add(guardian);
            guardians.Add(guardian);
        }
        db.StudentGuardians.Add(new StudentGuardian { Student = student, Guardian = guardian, Relation = NullIfEmpty(Cell(row, columns, "relation")) });
    }

    private static readonly string[] SupportedHeaders =
    ["اسم الطالب", "الرقم الوطني", "رقم الطالب", "الصف", "الشعبة", "الجنس", "تاريخ الميلاد", "هاتف الطالب", "اسم ولي الأمر", "هاتف ولي الأمر", "صلة القرابة", "العنوان", "مشترك بالباص", "منطقة الباص", "أجرة الباص"];

    private static Dictionary<string, int> ReadColumns(IXLRow row)
    {
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var lastColumn = row.LastCellUsed()?.Address.ColumnNumber ?? 0;
        for (var column = 1; column <= lastColumn; column++)
        {
            var key = Normalize(row.Cell(column).GetString());
            var name = key switch
            {
                "اسم الطالب" or "الاسم الكامل" or "الاسم" or "fullname" or "full name" or "studentname" or "student name" or "name" => "name",
                "الرقم الوطني" or "رقم وطني" or "nationalid" or "national id" or "national number" => "nationalid",
                "رقم الطالب" or "رقم" or "studentnumber" or "student number" or "number" => "number",
                "هاتف الطالب" or "هاتف" or "studentphone" or "student phone" or "phone" => "phone",
                "الصف" or "grade" or "gradelevel" => "grade",
                "الشعبة" or "القسم" or "section" or "class" or "classroom" => "section",
                "تاريخ الميلاد" or "bornon" or "birthdate" or "birth date" => "born",
                "الجنس" or "gender" => "gender",
                "اسم ولي الأمر" or "guardianname" or "guardian name" or "parentname" or "parent name" => "guardianname",
                "هاتف ولي الأمر" or "guardianphone" or "guardian phone" or "parentphone" or "parent phone" => "guardianphone",
                "صلة القرابة" or "relation" => "relation",
                "العنوان" or "address" => "address",
                "مشترك بالباص" or "الباص" or "bus" or "bussubscribed" or "bus subscribed" => "bus",
                "منطقة الباص" or "buszone" or "bus zone" or "zone" => "zone",
                "أجرة الباص" or "اجرة الباص" or "busfee" or "bus fee" or "fare" => "busfee",
                _ => ""
            };
            if (name.Length > 0) columns[name] = column;
        }
        return columns;
    }

    private static bool RowHasData(IXLRow row, IReadOnlyDictionary<string, int> columns) => columns.Values.Any(c => !string.IsNullOrWhiteSpace(row.Cell(c).GetString()));
    private static string Cell(IXLRow row, IReadOnlyDictionary<string, int> columns, string key) => columns.TryGetValue(key, out var column) ? row.Cell(column).GetString().Trim() : "";
    private static bool SameGrade(string left, string right)
    {
        var a = Normalize(left).Replace("الصف ", "").Replace("صف ", "");
        var b = Normalize(right).Replace("الصف ", "").Replace("صف ", "");
        return a == b;
    }
    private static bool SameSection(string left, string right)
    {
        var a = Normalize(left).Replace("الشعبة ", "").Replace("شعبة ", "").Replace("القسم ", "");
        var b = Normalize(right).Replace("الشعبة ", "").Replace("شعبة ", "").Replace("القسم ", "");
        return a == b;
    }
    private static string Normalize(string value)
    {
        var trimmed = value.Trim('\uFEFF', '\u200B', '\u00A0').Trim();
        var cleaned = new string(trimmed.Select(c => char.IsWhiteSpace(c) ? ' ' : c).Where(c => !char.IsPunctuation(c) && !char.IsControl(c)).ToArray());
        return string.Join(" ", cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
    }
    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static DateOnly? ParseDate(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out var date)) return date;
        if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var serial) && serial > 1 && serial < 100000) return DateOnly.FromDateTime(DateTime.FromOADate(serial));
        return null;
    }
    private static Gender? ParseGender(string value)
    {
        var normalized = Normalize(value);
        if (normalized is "1" or "ذكر" or "male") return Gender.Male;
        if (normalized is "2" or "أنثى" or "انثى" or "female") return Gender.Female;
        return null;
    }
    private static bool ParseBool(string value)
    {
        var normalized = Normalize(value);
        return normalized is "1" or "نعم" or "yes" or "true" or "مشترك";
    }
    private static decimal? ParseMoney(string value) => decimal.TryParse(value, NumberStyles.Any, CultureInfo.CurrentCulture, out var amount) && amount >= 0 ? amount : null;
}
