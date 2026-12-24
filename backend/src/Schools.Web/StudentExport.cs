using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Schools.Domain;
using Schools.Infrastructure;

namespace Schools.Web;

public static class StudentExportEndpoints
{
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static void MapStudentExport(this WebApplication app)
    {
        app.MapGet("/students/export.xlsx", async (string? scope, Guid? gradeId, Guid? classRoomId, SchoolsDbContext db) =>
        {
            scope = (scope ?? "school").Trim().ToLowerInvariant();
            if (scope is not ("school" or "grade" or "class")) scope = "school";
            if (scope == "grade" && gradeId is null) return Results.BadRequest("اختر الصف.");
            if (scope == "class" && classRoomId is null) return Results.BadRequest("اختر الصف والشعبة.");

            var query = db.Students.Where(s => s.IsActive && s.Enrollments.Any(e => e.ClassRoom!.AcademicYear!.IsCurrent));
            if (scope == "grade") query = query.Where(s => s.Enrollments.Any(e => e.ClassRoom!.AcademicYear!.IsCurrent && e.ClassRoom.GradeLevelId == gradeId));
            if (scope == "class") query = query.Where(s => s.Enrollments.Any(e => e.ClassRoom!.AcademicYear!.IsCurrent && e.ClassRoomId == classRoomId));

            var students = await query
                .Include(s => s.Enrollments).ThenInclude(e => e.ClassRoom!).ThenInclude(c => c.GradeLevel)
                .Include(s => s.Guardians).ThenInclude(g => g.Guardian)
                .Include(s => s.BusZone)
                .OrderBy(s => s.FullName)
                .ToListAsync();

            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Students");
            var headers = new[] { "اسم الطالب", "الرقم الوطني", "رقم الطالب", "الصف", "الشعبة", "الجنس", "تاريخ الميلاد", "هاتف الطالب", "اسم ولي الأمر", "هاتف ولي الأمر", "صلة القرابة", "العنوان", "مشترك بالباص", "منطقة الباص", "أجرة الباص" };
            for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
            sheet.Row(1).Style.Font.Bold = true;
            sheet.Row(1).Style.Font.FontColor = XLColor.White;
            sheet.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#176b87");

            for (var index = 0; index < students.Count; index++)
            {
                var student = students[index];
                var enrollment = student.Enrollments.FirstOrDefault(e => e.ClassRoom?.AcademicYear?.IsCurrent == true);
                var guardian = student.Guardians.FirstOrDefault();
                var row = index + 2;
                var values = new object?[]
                {
                    student.FullName, student.NationalId, student.StudentNumber, enrollment?.ClassRoom?.GradeLevel?.Name,
                    enrollment?.ClassRoom?.Name, GenderText(student.Gender), student.BornOn?.ToString("yyyy-MM-dd"), student.Phone,
                    guardian?.Guardian?.FullName, guardian?.Guardian?.Phone, guardian?.Relation, student.Address,
                    student.BusSubscribed ? "نعم" : "لا", student.BusZone?.Name, student.BusFee
                };
                for (var column = 0; column < values.Length; column++) sheet.Cell(row, column + 1).Value = XLCellValue.FromObject(values[column]);
            }
            sheet.SheetView.FreezeRows(1);
            sheet.Range(1, 1, Math.Max(1, students.Count + 1), headers.Length).SetAutoFilter();
            sheet.Columns().AdjustToContents();
            sheet.Column(1).Width = Math.Min(34, Math.Max(14, sheet.Column(1).Width));
            sheet.Column(12).Width = Math.Min(34, Math.Max(14, sheet.Column(12).Width));

            using var output = new MemoryStream();
            workbook.SaveAs(output);
            var fileName = scope switch
            {
                "grade" => "students-grade.xlsx",
                "class" => "students-section.xlsx",
                _ => "students-school.xlsx"
            };
            return Results.File(output.ToArray(), ExcelContentType, fileName);
        }).RequireAuthorization(new AuthorizeAttribute { Roles = Roles.SchoolAdmin });
    }

    private static string? GenderText(Gender? gender) => gender switch
    {
        Gender.Male => "ذكر",
        Gender.Female => "أنثى",
        _ => null
    };
}
