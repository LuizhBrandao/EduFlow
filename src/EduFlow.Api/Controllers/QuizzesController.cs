using System.Security.Claims;
using EduFlow.Application.DTOs;
using EduFlow.Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduFlow.Api.Controllers;

[ApiController]
[Authorize]
public sealed class QuizzesController(QuizUseCases quizUseCases) : ControllerBase
{
    [HttpGet("api/courses/{courseId:guid}/quizzes")]
    [ProducesResponseType(typeof(IReadOnlyList<QuizPublicDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByCourse(Guid courseId, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var quizzes = await quizUseCases.GetQuizzesByCourseAsync(
            courseId,
            userId,
            isAdmin: User.IsInRole("Admin"),
            isInstructor: User.IsInRole("Instructor"),
            ct);

        return Ok(quizzes);
    }

    [HttpPost("api/courses/{courseId:guid}/quizzes")]
    [Authorize(Roles = "Admin,Instructor")]
    [ProducesResponseType(typeof(QuizPublicDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(Guid courseId, [FromBody] CreateQuizRequest request, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var created = await quizUseCases.CreateQuizAsync(courseId, request, userId, User.IsInRole("Admin"), ct);
        return CreatedAtAction(nameof(GetByCourse), new { courseId }, created);
    }

    [HttpPost("api/quizzes/{quizId:guid}/attempts")]
    [ProducesResponseType(typeof(QuizAttemptResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitAttempt(Guid quizId, [FromBody] SubmitQuizRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await quizUseCases.SubmitAttemptAsync(
            quizId,
            request,
            studentId,
            isAdmin: User.IsInRole("Admin"),
            isInstructor: User.IsInRole("Instructor"),
            ct);

        return Ok(result);
    }
}
