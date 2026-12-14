using EduFlow.Application.DTOs;
using EduFlow.Application.Interfaces;
using EduFlow.Application.Plugins;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using EduFlow.Domain.Exceptions;
using EduFlow.Domain.Plugins;
using Microsoft.Extensions.Logging;

namespace EduFlow.Application.UseCases;

public sealed class EnrollmentUseCases(
    IEnrollmentRepository enrollmentRepository,
    ICourseRepository courseRepository,
    IUnitOfWork unitOfWork,
    PluginDispatcher pluginDispatcher,
    ILogger<EnrollmentUseCases> logger)
{
    public async Task<(EnrollmentDto Enrollment, bool NewlyCreated)> EnrollAsync(
        Guid studentId,
        Guid courseId,
        bool isAdmin,
        bool isInstructor,
        CancellationToken ct = default)
    {
        var existing = await enrollmentRepository.GetEnrollmentAsync(studentId, courseId, ct);
        if (existing is not null)
            return (MapToDto(existing), false);

        var course = await courseRepository.GetCourseWithDetailsReadOnlyAsync(courseId, ct)
            ?? throw new ResourceNotFoundException("Curso não encontrado.");

        bool isOwner = isInstructor && course.InstructorId == studentId;
        if (!course.IsPublished && !isAdmin && !isOwner)
            throw new ResourceNotFoundException("Curso não encontrado ou indisponível para matrícula.");

        var enrollment = new Enrollment(courseId, studentId);
        await enrollmentRepository.AddEnrollmentAsync(enrollment, ct);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation("Matrícula {EnrollmentId} criada para o aluno {StudentId} no curso {CourseId}", enrollment.Id, studentId, courseId);
        return (MapToDto(enrollment), true);
    }

    public async Task<IReadOnlyList<EnrollmentDto>> GetMyEnrollmentsAsync(Guid studentId, CancellationToken ct = default)
    {
        var enrollments = await enrollmentRepository.GetEnrollmentsByStudentAsync(studentId, ct);
        return enrollments.Select(MapToDto).ToList();
    }

    public async Task<CompleteLessonResponseDto> CompleteLessonAsync(
        Guid studentId,
        Guid enrollmentId,
        Guid lessonId,
        CancellationToken ct = default)
    {
        var enrollment = await enrollmentRepository.GetEnrollmentByIdAsync(enrollmentId, ct);
        if (enrollment is null || enrollment.StudentId != studentId)
            throw new ResourceNotFoundException("Matrícula não encontrada.");

        var course = await courseRepository.GetCourseWithDetailsReadOnlyAsync(enrollment.CourseId, ct)
            ?? throw new ResourceNotFoundException("Curso não encontrado.");

        var validLessonIds = course.GetValidLessonIds();
        if (!validLessonIds.Contains(lessonId))
            throw new ResourceNotFoundException("A aula informada não pertence a este curso.");

        bool alreadyCompleted = enrollment.CompletedLessonIds.Contains(lessonId);
        bool newlyCompletedCourse = enrollment.CompleteLesson(lessonId, course.TotalLessons, validLessonIds);

        var pluginResults = new List<PluginExecutionResult>();
        if (!alreadyCompleted)
        {
            var lessonPlugins = await pluginDispatcher.DispatchAsync(
                new AvaPluginContext(AvaEventType.LessonCompleted, studentId, enrollment.CourseId, lessonId),
                ct,
                autoSave: false);
            pluginResults.AddRange(lessonPlugins);
        }

        if (newlyCompletedCourse)
        {
            var completionPlugins = await pluginDispatcher.DispatchAsync(
                new AvaPluginContext(AvaEventType.CourseCompleted, studentId, enrollment.CourseId),
                ct,
                autoSave: false);
            pluginResults.AddRange(completionPlugins);
        }

        // Commit único e atômico (Unit of Work): matrícula + pontos/badges + certificado digital
        await unitOfWork.SaveChangesAsync(ct);

        return new CompleteLessonResponseDto(
            enrollment.Id,
            enrollment.ProgressPercent,
            enrollment.Status.ToString(),
            enrollment.CompletedLessonIds,
            enrollment.CertificateCode,
            pluginResults);
    }

    private static EnrollmentDto MapToDto(Enrollment e) => new(
        e.Id,
        e.CourseId,
        e.StudentId,
        e.Status.ToString(),
        e.ProgressPercent,
        e.CompletedLessonIds,
        e.CertificateCode,
        e.EnrolledAt,
        e.CompletedAt);
}
