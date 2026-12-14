using System.Security.Claims;
using EduFlow.Application.DTOs;
using EduFlow.Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduFlow.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = "Admin,Instructor")]
public sealed class ReportsController(GovernanceAndLgpdUseCases governanceUseCases) : ControllerBase
{
    [HttpGet("overview")]
    [ProducesResponseType(typeof(ReportOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview(CancellationToken ct)
    {
        var overview = await governanceUseCases.GetReportOverviewAsync(ct);
        return Ok(overview);
    }

    [HttpGet("courses/{courseId:guid}/export-csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportCourseCsv(Guid courseId, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

        var (bytes, fileName) = await governanceUseCases.ExportCourseReportCsvAsync(
            courseId,
            userId,
            isAdmin: User.IsInRole("Admin"),
            ipAddress,
            ct);

        return File(bytes, "text/csv; charset=utf-8", fileName);
    }
}

[ApiController]
[Route("api/lgpd")]
[Authorize]
public sealed class LgpdPrivacyController(GovernanceAndLgpdUseCases governanceUseCases) : ControllerBase
{
    [HttpGet("my-data/export")]
    [ProducesResponseType(typeof(LgpdPersonalDataExportDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportMyData(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

        var export = await governanceUseCases.ExportMyDataAsync(userId, ipAddress, ct);
        return Ok(export);
    }

    [HttpPut("my-data")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RectifyMyData([FromBody] UpdateMyDataRequest request, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

        var updatedProfile = await governanceUseCases.RectifyMyDataAsync(userId, request, ipAddress, ct);
        return Ok(updatedProfile);
    }

    [HttpPost("my-data/anonymize")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AnonymizeMyData(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

        await governanceUseCases.AnonymizeMyDataAsync(userId, ipAddress, ct);
        return Ok(new { message = "Dados pessoais anonimizados com sucesso conforme Art. 18 da LGPD." });
    }

    [HttpGet("audit-logs")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AuditLogs([FromQuery] int take = 50, CancellationToken ct = default)
    {
        var logs = await governanceUseCases.GetAuditLogsAsync(take, ct);
        return Ok(logs);
    }
}

[ApiController]
public sealed class AdminOperationsController(GovernanceAndLgpdUseCases governanceUseCases) : ControllerBase
{
    [HttpGet("api/admin/backup/export-json")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> BackupJson([FromQuery] bool anonymizePii = false, CancellationToken ct = default)
    {
        var adminUserId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

        var (bytes, fileName) = await governanceUseCases.ExportBackupJsonAsync(adminUserId, anonymizePii, ipAddress, ct);
        return File(bytes, "application/json; charset=utf-8", fileName);
    }

    [HttpGet("api/plugins")]
    [HttpGet("api/admin/plugins")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<PluginDescriptorDto>), StatusCodes.Status200OK)]
    public IActionResult ListPlugins() => Ok(governanceUseCases.ListPlugins());
}
