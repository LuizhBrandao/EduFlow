using System.Security.Claims;
using EduFlow.Application.DTOs;
using EduFlow.Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduFlow.Api.Controllers;

[ApiController]
[Route("api/enrollments")]
[Authorize]
public sealed class EnrollmentsController(EnrollmentUseCases enrollmentUseCases) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(EnrollmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(EnrollmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Enroll([FromBody] EnrollRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var (enrollment, newlyCreated) = await enrollmentUseCases.EnrollAsync(
            studentId,
            request.CourseId,
            isAdmin: User.IsInRole("Admin"),
            isInstructor: User.IsInRole("Instructor"),
            ct);

        return newlyCreated
            ? CreatedAtAction(nameof(MyEnrollments), null, enrollment)
            : Ok(enrollment);
    }

    [HttpGet("my")]
    [ProducesResponseType(typeof(IReadOnlyList<EnrollmentDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MyEnrollments(CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var enrollments = await enrollmentUseCases.GetMyEnrollmentsAsync(studentId, ct);
        return Ok(enrollments);
    }

    [HttpPost("{enrollmentId:guid}/lessons/{lessonId:guid}/complete")]
    [ProducesResponseType(typeof(CompleteLessonResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CompleteLesson(Guid enrollmentId, Guid lessonId, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var response = await enrollmentUseCases.CompleteLessonAsync(studentId, enrollmentId, lessonId, ct);
        return Ok(response);
    }
}
