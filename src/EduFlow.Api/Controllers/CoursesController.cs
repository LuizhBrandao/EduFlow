using System.Security.Claims;
using EduFlow.Application.DTOs;
using EduFlow.Application.Interfaces;
using EduFlow.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduFlow.Api.Controllers;

[ApiController]
[Route("api/courses")]
public sealed class CoursesController(IEduFlowRepository repo) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var isPrivileged = User.IsInRole("Admin") || User.IsInRole("Instructor");
        var courses = await repo.GetCoursesAsync(onlyPublished: !isPrivileged, ct);

        return Ok(courses.Select(c => new
        {
            c.Id,
            c.Title,
            c.Description,
            c.Category,
            c.WorkloadHours,
            c.IsPublished,
            ModulesCount = c.Modules.Count,
            LessonsCount = c.TotalLessons,
            QuizzesCount = c.Quizzes.Count
        }));
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var course = await repo.GetCourseWithDetailsAsync(id, ct);
        if (course is null) return NotFound(new { error = "Curso não encontrado." });

        return Ok(new
        {
            course.Id,
            course.Title,
            course.Description,
            course.Category,
            course.WorkloadHours,
            course.IsPublished,
            Modules = course.Modules.OrderBy(m => m.OrderIndex).Select(m => new
            {
                m.Id,
                m.Title,
                m.OrderIndex,
                Lessons = m.Lessons.OrderBy(l => l.OrderIndex).Select(l => new
                {
                    l.Id,
                    l.Title,
                    l.ContentMarkdown,
                    l.VideoUrl,
                    l.OrderIndex,
                    l.DurationMinutes
                })
            }),
            Quizzes = course.Quizzes.Select(q => new
            {
                q.Id,
                q.Title,
                q.PassingScore,
                Questions = q.Questions.Select(qq => new
                {
                    qq.Id,
                    qq.Statement,
                    qq.Options
                })
            })
        });
    }

    [HttpPost]
    [Authorize(Roles = "Admin,Instructor")]
    public async Task<IActionResult> Create([FromBody] CreateCourseRequest request, CancellationToken ct)
    {
        var instructorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var course = new Course(request.Title, request.Description, request.Category, instructorId, request.WorkloadHours, request.IsPublished);

        await repo.AddCourseAsync(course, ct);
        await repo.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = course.Id }, new { course.Id, course.Title });
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin,Instructor")]
    public async Task<IActionResult> Update(Guid id, [FromBody] CreateCourseRequest request, CancellationToken ct)
    {
        var course = await repo.GetCourseWithDetailsAsync(id, ct);
        if (course is null) return NotFound(new { error = "Curso não encontrado." });

        course.Update(request.Title, request.Description, request.Category, request.WorkloadHours, request.IsPublished);
        await repo.SaveChangesAsync(ct);

        return Ok(new { course.Id, course.Title, course.Description, course.Category, course.WorkloadHours, course.IsPublished });
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin,Instructor")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var course = await repo.GetCourseWithDetailsAsync(id, ct);
        if (course is null) return NotFound(new { error = "Curso não encontrado." });

        repo.DeleteCourse(course);
        await repo.SaveChangesAsync(ct);

        return NoContent();
    }

    [HttpPost("{courseId:guid}/modules")]
    [Authorize(Roles = "Admin,Instructor")]
    public async Task<IActionResult> AddModule(Guid courseId, [FromBody] CreateModuleRequest request, CancellationToken ct)
    {
        var module = new Module(courseId, request.Title, request.OrderIndex);
        await repo.AddModuleAsync(module, ct);
        await repo.SaveChangesAsync(ct);
        return Created("", new { module.Id, module.Title, module.OrderIndex });
    }

    [HttpPost("/api/modules/{moduleId:guid}/lessons")]
    [Authorize(Roles = "Admin,Instructor")]
    public async Task<IActionResult> AddLesson(Guid moduleId, [FromBody] CreateLessonRequest request, CancellationToken ct)
    {
        var lesson = new Lesson(moduleId, request.Title, request.ContentMarkdown, request.OrderIndex, request.DurationMinutes, request.VideoUrl);
        await repo.AddLessonAsync(lesson, ct);
        await repo.SaveChangesAsync(ct);
        return Created("", new { lesson.Id, lesson.Title, lesson.DurationMinutes });
    }
}
