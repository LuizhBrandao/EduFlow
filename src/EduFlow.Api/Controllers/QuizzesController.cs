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
[Authorize]
public sealed class QuizzesController(IEduFlowRepository repo, PluginDispatcher plugins) : ControllerBase
{
    [HttpGet("api/courses/{courseId:guid}/quizzes")]
    public async Task<IActionResult> GetByCourse(Guid courseId, CancellationToken ct)
    {
        var quizzes = await repo.GetQuizzesByCourseAsync(courseId, ct);
        return Ok(quizzes.Select(q => new
        {
            q.Id,
            q.Title,
            q.PassingScore,
            Questions = q.Questions.Select(qq => new { qq.Id, qq.Statement, qq.Options })
        }));
    }

    [HttpPost("api/courses/{courseId:guid}/quizzes")]
    [Authorize(Roles = "Admin,Instructor")]
    public async Task<IActionResult> Create(Guid courseId, [FromBody] CreateQuizRequest request, CancellationToken ct)
    {
        var quiz = new Quiz(courseId, request.Title, request.PassingScore);
        foreach (var q in request.Questions)
        {
            quiz.Questions.Add(new QuizQuestion(quiz.Id, q.Statement, q.Options, q.CorrectOptionIndex, q.Weight));
        }

        await repo.AddQuizAsync(quiz, ct);
        await repo.SaveChangesAsync(ct);

        return Created("", new { quiz.Id, quiz.Title, QuestionsCount = quiz.Questions.Count });
    }

    [HttpPost("api/quizzes/{quizId:guid}/attempts")]
    public async Task<IActionResult> SubmitAttempt(Guid quizId, [FromBody] SubmitQuizRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var quiz = await repo.GetQuizWithQuestionsAsync(quizId, ct);
        if (quiz is null) return NotFound(new { error = "Quiz não encontrado." });

        var (score, passed, correctCount) = quiz.Evaluate(request.SelectedOptionIndices);
        var attempt = new QuizAttempt(quizId, studentId, score, passed);

        await repo.AddQuizAttemptAsync(attempt, ct);
        await repo.SaveChangesAsync(ct);

        var pluginResults = new List<PluginExecutionResult>();
        if (passed)
        {
            pluginResults = await plugins.DispatchAsync(
                new AvaPluginContext(AvaEventType.QuizPassed, studentId, quiz.CourseId, QuizScore: score), ct);
        }

        return Ok(new
        {
            attempt.Id,
            Score = score,
            Passed = passed,
            CorrectCount = correctCount,
            TotalQuestions = quiz.Questions.Count,
            PluginExecutions = pluginResults
        });
    }
}
