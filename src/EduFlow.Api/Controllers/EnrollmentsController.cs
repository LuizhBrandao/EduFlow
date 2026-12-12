using System.Security.Claims;
using EduFlow.Application.DTOs;
using EduFlow.Application.Interfaces;
using EduFlow.Application.Plugins;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using EduFlow.Domain.Plugins;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduFlow.Api.Controllers;

[ApiController]
[Route("api/enrollments")]
[Authorize]
public sealed class EnrollmentsController(IEduFlowRepository repo, PluginDispatcher plugins) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Enroll([FromBody] EnrollRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var existing = await repo.GetEnrollmentAsync(studentId, request.CourseId, ct);
        if (existing is not null) return Ok(existing);

        var course = await repo.GetCourseWithDetailsAsync(request.CourseId, ct);
        if (course is null) return NotFound(new { error = "Curso não encontrado." });

        var enrollment = new Enrollment(request.CourseId, studentId);
        await repo.AddEnrollmentAsync(enrollment, ct);
        await repo.SaveChangesAsync(ct);

        return Created("", enrollment);
    }

    [HttpGet("my")]
    public async Task<IActionResult> MyEnrollments(CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var enrollments = await repo.GetEnrollmentsByStudentAsync(studentId, ct);
        return Ok(enrollments);
    }

    [HttpPost("{enrollmentId:guid}/lessons/{lessonId:guid}/complete")]
    public async Task<IActionResult> CompleteLesson(Guid enrollmentId, Guid lessonId, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var enrollment = await repo.GetEnrollmentByIdAsync(enrollmentId, ct);
        if (enrollment is null || enrollment.StudentId != studentId)
            return NotFound(new { error = "Matrícula não encontrada." });

        var course = await repo.GetCourseWithDetailsAsync(enrollment.CourseId, ct);
        if (course is null) return NotFound();

        bool alreadyCompleted = enrollment.CompletedLessonIds.Contains(lessonId);
        bool newlyCompletedCourse = enrollment.CompleteLesson(lessonId, course.TotalLessons);
        await repo.SaveChangesAsync(ct);

        var pluginResults = new List<PluginExecutionResult>();
        if (!alreadyCompleted)
        {
            pluginResults = await plugins.DispatchAsync(
                new AvaPluginContext(AvaEventType.LessonCompleted, studentId, enrollment.CourseId, lessonId), ct);
        }

        if (newlyCompletedCourse)
        {
            var completionPlugins = await plugins.DispatchAsync(
                new AvaPluginContext(AvaEventType.CourseCompleted, studentId, enrollment.CourseId), ct);
            pluginResults.AddRange(completionPlugins);
        }

        return Ok(new
        {
            enrollment.Id,
            enrollment.ProgressPercent,
            Status = enrollment.Status.ToString(),
            enrollment.CompletedLessonIds,
            enrollment.CertificateCode,
            PluginExecutions = pluginResults
        });
    }
}
