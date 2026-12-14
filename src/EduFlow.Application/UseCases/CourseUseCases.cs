using System.Text.Json;
using EduFlow.Application.Common;
using EduFlow.Application.DTOs;
using EduFlow.Application.Interfaces;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Exceptions;
using EduFlow.Domain.ValueObjects;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace EduFlow.Application.UseCases;

public sealed class CourseUseCases(
    ICourseRepository courseRepository,
    IEnrollmentRepository enrollmentRepository,
    IAuditLogRepository auditLogRepository,
    IUnitOfWork unitOfWork,
    IMemoryCache cache,
    ILogger<CourseUseCases> logger)
{
    private static readonly MemoryCacheEntryOptions HotCacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
        SlidingExpiration = TimeSpan.FromMinutes(2)
    };

    public async Task<IReadOnlyList<CourseSummaryDto>> ListCoursesAsync(
        Guid? currentUserId,
        bool isAdmin,
        bool isInstructor,
        CancellationToken ct = default)
    {
        if (isAdmin)
        {
            return await cache.GetOrCreateAsync(CacheKeys.AllCatalog, async entry =>
            {
                entry.SetOptions(HotCacheOptions);
                return await courseRepository.GetCourseSummariesAsync(onlyPublished: false, instructorIdFilter: null, ct);
            }) ?? [];
        }

        if (isInstructor && currentUserId.HasValue)
        {
            var key = CacheKeys.InstructorCatalog(currentUserId.Value);
            return await cache.GetOrCreateAsync(key, async entry =>
            {
                entry.SetOptions(HotCacheOptions);
                return await courseRepository.GetCourseSummariesAsync(onlyPublished: false, instructorIdFilter: currentUserId.Value, ct);
            }) ?? [];
        }

        return await cache.GetOrCreateAsync(CacheKeys.PublishedCatalog, async entry =>
        {
            entry.SetOptions(HotCacheOptions);
            return await courseRepository.GetCourseSummariesAsync(onlyPublished: true, instructorIdFilter: null, ct);
        }) ?? [];
    }

    public async Task<CourseDetailDto> GetCourseByIdAsync(
        Guid courseId,
        Guid? currentUserId,
        bool isAdmin,
        bool isInstructor,
        CancellationToken ct = default)
    {
        var course = await courseRepository.GetCourseWithDetailsReadOnlyAsync(courseId, ct)
            ?? throw new ResourceNotFoundException("Curso não encontrado.");

        bool isCourseOwner = isInstructor && currentUserId.HasValue && course.InstructorId == currentUserId.Value;

        if (!course.IsPublished && !isAdmin && !isCourseOwner)
            throw new ResourceNotFoundException("Curso não encontrado.");

        bool isEnrolled = false;
        if (currentUserId.HasValue)
        {
            var enrollment = await enrollmentRepository.GetEnrollmentAsync(currentUserId.Value, courseId, ct);
            isEnrolled = enrollment is not null;
        }

        bool hasFullAccess = isAdmin || isCourseOwner || isEnrolled;

        var modules = course.Modules
            .OrderBy(m => m.OrderIndex)
            .Select(m => new ModuleDto(
                m.Id,
                m.Title,
                m.OrderIndex,
                m.Lessons
                    .OrderBy(l => l.OrderIndex)
                    .Select(l => new LessonDto(
                        l.Id,
                        l.Title,
                        hasFullAccess ? l.ContentMarkdown : null,
                        hasFullAccess ? l.VideoUrl : null,
                        l.OrderIndex,
                        l.DurationMinutes))
                    .ToList()))
            .ToList();

        var quizzes = course.Quizzes
            .Select(q => new QuizPublicDto(
                q.Id,
                q.Title,
                q.PassingScore,
                hasFullAccess
                    ? q.Questions.Select(qq => new QuizQuestionPublicDto(qq.Id, qq.Statement, qq.Options)).ToList()
                    : []))
            .ToList();

        return new CourseDetailDto(
            course.Id,
            course.Title,
            course.Description,
            course.Category,
            course.InstructorId,
            course.WorkloadHours,
            course.IsPublished,
            hasFullAccess,
            modules,
            quizzes);
    }

    public async Task<CourseSummaryDto> CreateCourseAsync(
        CreateCourseRequest request,
        Guid instructorId,
        string ipAddress,
        CancellationToken ct = default)
    {
        var course = new Course(
            request.Title,
            request.Description,
            request.Category,
            instructorId,
            request.WorkloadHours,
            request.IsPublished);

        await courseRepository.AddCourseAsync(course, ct);
        await auditLogRepository.AddAuditLogAsync(new AuditLog(
            instructorId,
            AuditActions.CourseCreated,
            nameof(Course),
            course.Id.ToString(),
            JsonSerializer.Serialize(new { course.Title, course.Category, course.IsPublished }),
            ipAddress), ct);

        await unitOfWork.SaveChangesAsync(ct);
        InvalidateCourseCaches(course.Id, course.InstructorId);

        logger.LogInformation("Curso {CourseId} criado por {InstructorId}", course.Id, instructorId);

        return new CourseSummaryDto(
            course.Id,
            course.Title,
            course.Description,
            course.Category,
            course.InstructorId,
            course.WorkloadHours,
            course.IsPublished,
            0,
            0,
            0);
    }

    public async Task<CourseSummaryDto> UpdateCourseAsync(
        Guid courseId,
        CreateCourseRequest request,
        Guid currentUserId,
        bool isAdmin,
        string ipAddress,
        CancellationToken ct = default)
    {
        var course = await courseRepository.GetCourseWithDetailsAsync(courseId, ct)
            ?? throw new ResourceNotFoundException("Curso não encontrado.");

        EnsureCourseOwnership(course, currentUserId, isAdmin);

        course.Update(request.Title, request.Description, request.Category, request.WorkloadHours, request.IsPublished);
        await auditLogRepository.AddAuditLogAsync(new AuditLog(
            currentUserId,
            AuditActions.CourseUpdated,
            nameof(Course),
            course.Id.ToString(),
            JsonSerializer.Serialize(new { course.Title, course.Category, course.WorkloadHours, course.IsPublished }),
            ipAddress), ct);

        await unitOfWork.SaveChangesAsync(ct);
        InvalidateCourseCaches(course.Id, course.InstructorId);

        return new CourseSummaryDto(
            course.Id,
            course.Title,
            course.Description,
            course.Category,
            course.InstructorId,
            course.WorkloadHours,
            course.IsPublished,
            course.Modules.Count,
            course.TotalLessons,
            course.Quizzes.Count);
    }

    public async Task DeleteCourseAsync(
        Guid courseId,
        Guid currentUserId,
        bool isAdmin,
        string ipAddress,
        CancellationToken ct = default)
    {
        var course = await courseRepository.GetCourseWithDetailsAsync(courseId, ct)
            ?? throw new ResourceNotFoundException("Curso não encontrado.");

        EnsureCourseOwnership(course, currentUserId, isAdmin);

        courseRepository.DeleteCourse(course);
        await auditLogRepository.AddAuditLogAsync(new AuditLog(
            currentUserId,
            AuditActions.CourseDeleted,
            nameof(Course),
            course.Id.ToString(),
            JsonSerializer.Serialize(new { course.Title }),
            ipAddress), ct);

        await unitOfWork.SaveChangesAsync(ct);
        InvalidateCourseCaches(course.Id, course.InstructorId);

        logger.LogInformation("Curso {CourseId} removido por {UserId}", courseId, currentUserId);
    }

    public async Task<ModuleDto> AddModuleAsync(
        Guid courseId,
        CreateModuleRequest request,
        Guid currentUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        var course = await courseRepository.GetCourseWithDetailsAsync(courseId, ct)
            ?? throw new ResourceNotFoundException("Curso não encontrado.");

        EnsureCourseOwnership(course, currentUserId, isAdmin);

        var module = new Module(course.Id, request.Title, request.OrderIndex);
        await courseRepository.AddModuleAsync(module, ct);
        await unitOfWork.SaveChangesAsync(ct);
        InvalidateCourseCaches(course.Id, course.InstructorId);

        return new ModuleDto(module.Id, module.Title, module.OrderIndex, []);
    }

    public async Task<(Guid CourseId, LessonDto Lesson)> AddLessonAsync(
        Guid moduleId,
        CreateLessonRequest request,
        Guid currentUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        var module = await courseRepository.GetModuleByIdAsync(moduleId, ct)
            ?? throw new ResourceNotFoundException("Módulo não encontrado.");

        var course = await courseRepository.GetCourseWithDetailsAsync(module.CourseId, ct)
            ?? throw new ResourceNotFoundException("Curso associado ao módulo não encontrado.");

        EnsureCourseOwnership(course, currentUserId, isAdmin);

        var lesson = new Lesson(module.Id, request.Title, request.ContentMarkdown, request.OrderIndex, request.DurationMinutes, request.VideoUrl);
        await courseRepository.AddLessonAsync(lesson, ct);
        await unitOfWork.SaveChangesAsync(ct);
        InvalidateCourseCaches(course.Id, course.InstructorId);

        return (course.Id, new LessonDto(lesson.Id, lesson.Title, lesson.ContentMarkdown, lesson.VideoUrl, lesson.OrderIndex, lesson.DurationMinutes));
    }

    public void InvalidateCourseCaches(Guid courseId, Guid instructorId)
    {
        cache.Remove(CacheKeys.PublishedCatalog);
        cache.Remove(CacheKeys.AllCatalog);
        cache.Remove(CacheKeys.InstructorCatalog(instructorId));
        cache.Remove(CacheKeys.CourseDetailPublic(courseId));
        cache.Remove(CacheKeys.CourseDetailFull(courseId));
    }

    private static void EnsureCourseOwnership(Course course, Guid currentUserId, bool isAdmin)
    {
        if (!isAdmin && course.InstructorId != currentUserId)
            throw new ForbiddenAccessException("Você não possui permissão para alterar um curso pertencente a outro instrutor.");
    }
}
