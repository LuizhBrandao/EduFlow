using System.Security.Claims;
using EduFlow.Application.Interfaces;
using EduFlow.Application.Plugins;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduFlow.Api.Controllers;

[ApiController]
[Authorize]
public sealed class ReportsAndAdminController(
    IEduFlowRepository repo,
    IDataMasker masker,
    ICsvExporter csvExporter,
    ILogicalBackupService backupService,
    PluginDispatcher plugins) : ControllerBase
{
    [HttpGet("api/reports/overview")]
    [Authorize(Roles = "Admin,Instructor")]
    public async Task<IActionResult> Overview(CancellationToken ct)
    {
        var users = await repo.GetAllUsersAsync(ct);
        var enrollments = await repo.GetAllEnrollmentsAsync(ct);
        var attempts = await repo.GetAllQuizAttemptsAsync(ct);
        var courses = await repo.GetCoursesAsync(onlyPublished: false, ct);

        var totalEnrollments = enrollments.Count;
        var completedEnrollments = enrollments.Count(e => e.Status == EnrollmentStatus.Completed);
        var completionRate = totalEnrollments > 0 ? Math.Round((decimal)completedEnrollments / totalEnrollments * 100m, 2) : 0m;
        var avgQuizScore = attempts.Count > 0 ? Math.Round(attempts.Average(a => a.Score), 2) : 0m;

        return Ok(new
        {
            ActiveStudents = users.Count(u => u.Role == UserRole.Student && u.IsActive),
            TotalCourses = courses.Count,
            TotalEnrollments = totalEnrollments,
            CompletedEnrollments = completedEnrollments,
            CompletionRatePercent = completionRate,
            AverageQuizScore = avgQuizScore,
            TotalQuizAttempts = attempts.Count
        });
    }

    [HttpGet("api/reports/courses/{courseId:guid}/export-csv")]
    [Authorize(Roles = "Admin,Instructor")]
    public async Task<IActionResult> ExportCourseCsv(Guid courseId, CancellationToken ct)
    {
        var enrollments = await repo.GetEnrollmentsByCourseAsync(courseId, ct);
        var users = (await repo.GetAllUsersAsync(ct)).ToDictionary(u => u.Id);

        var rows = enrollments.Select(e =>
        {
            var u = users.GetValueOrDefault(e.StudentId);
            return (
                StudentName: u?.FullName ?? "Desconhecido",
                EmailMasked: masker.MaskEmail(u?.Email ?? ""),
                Status: e.Status.ToString(),
                ProgressPercent: e.ProgressPercent,
                CertificateCode: e.CertificateCode
            );
        });

        var bytes = csvExporter.ExportCourseReportCsv(rows);
        return File(bytes, "text/csv; charset=utf-8", $"relatorio-curso-{courseId:N}.csv");
    }

    [HttpGet("api/lgpd/my-data/export")]
    public async Task<IActionResult> ExportMyData(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await repo.GetUserByIdAsync(userId, ct);
        if (user is null) return NotFound();

        var enrollments = await repo.GetEnrollmentsByStudentAsync(userId, ct);
        var attempts = await repo.GetQuizAttemptsByStudentAsync(userId, ct);

        return Ok(new
        {
            LgpdNotice = "Exportação de dados pessoais conforme Art. 18 da LGPD (Portabilidade).",
            ExportedAtUtc = DateTime.UtcNow,
            Profile = new { user.Id, user.FullName, user.Email, Role = user.Role.ToString(), user.Points, user.Badges, user.CreatedAt },
            Enrollments = enrollments,
            QuizAttempts = attempts
        });
    }

    [HttpPost("api/lgpd/my-data/anonymize")]
    public async Task<IActionResult> AnonymizeMyData(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await repo.GetUserByIdAsync(userId, ct);
        if (user is null) return NotFound();

        user.Anonymize();
        await repo.AddAuditLogAsync(new AuditLog(
            user.Id, "LGPD_ANONYMIZE", "User", user.Id.ToString(),
            "{\"reason\":\"Solicitação do titular (Direito ao Esquecimento)\"}",
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1"), ct);
        await repo.SaveChangesAsync(ct);

        return Ok(new { message = "Dados pessoais anonimizados com sucesso conforme LGPD." });
    }

    [HttpGet("api/lgpd/audit-logs")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AuditLogs(CancellationToken ct)
    {
        var logs = await repo.GetAuditLogsAsync(50, ct);
        return Ok(logs);
    }

    [HttpGet("api/admin/backup/export-json")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> BackupJson(CancellationToken ct)
    {
        var json = await backupService.ExportDatabaseAsJsonAsync(ct);
        var bytes = System.Text.Encoding.UTF8.GetBytes(json);
        return File(bytes, "application/json", $"eduflow-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
    }

    [HttpGet("api/admin/plugins")]
    [AllowAnonymous]
    public IActionResult ListPlugins() => Ok(plugins.ListLoadedPlugins());
}
