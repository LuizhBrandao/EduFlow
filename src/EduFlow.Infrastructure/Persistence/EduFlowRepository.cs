using EduFlow.Application.DTOs;
using EduFlow.Application.Interfaces;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EduFlow.Infrastructure.Persistence;

public sealed class EduFlowRepository(EduFlowDbContext db) : IEduFlowRepository
{
    public Task<User?> GetUserByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> GetUserByEmailAsync(string email, CancellationToken ct = default)
    {
        var normalized = (email ?? string.Empty).Trim().ToLowerInvariant();
        return db.Users.FirstOrDefaultAsync(u => u.Email == normalized, ct);
    }

    public Task<List<User>> GetAllUsersAsync(CancellationToken ct = default) =>
        db.Users.AsNoTracking().OrderBy(u => u.FullName).ToListAsync(ct);

    public Task<int> CountActiveAdminsAsync(CancellationToken ct = default) =>
        db.Users.AsNoTracking().CountAsync(u => u.Role == UserRole.Admin && u.IsActive, ct);

    public async Task AddUserAsync(User user, CancellationToken ct = default) =>
        await db.Users.AddAsync(user, ct);

    public Task<List<Course>> GetCoursesAsync(bool onlyPublished, CancellationToken ct = default) =>
        db.Courses
            .AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Modules).ThenInclude(m => m.Lessons)
            .Include(c => c.Quizzes).ThenInclude(q => q.Questions)
            .Where(c => !onlyPublished || c.IsPublished)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync(ct);

    public Task<List<CourseSummaryDto>> GetCourseSummariesAsync(
        bool onlyPublished,
        Guid? instructorIdFilter = null,
        CancellationToken ct = default) =>
        db.Courses
            .AsNoTracking()
            .Where(c => (!onlyPublished || c.IsPublished) || (instructorIdFilter.HasValue && c.InstructorId == instructorIdFilter.Value))
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new CourseSummaryDto(
                c.Id,
                c.Title,
                c.Description,
                c.Category,
                c.InstructorId,
                c.WorkloadHours,
                c.IsPublished,
                c.Modules.Count,
                c.Modules.SelectMany(m => m.Lessons).Count(),
                c.Quizzes.Count))
            .ToListAsync(ct);

    public Task<Course?> GetCourseWithDetailsAsync(Guid courseId, CancellationToken ct = default) =>
        db.Courses
            .AsSplitQuery()
            .Include(c => c.Modules).ThenInclude(m => m.Lessons)
            .Include(c => c.Quizzes).ThenInclude(q => q.Questions)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct);

    public Task<Course?> GetCourseWithDetailsReadOnlyAsync(Guid courseId, CancellationToken ct = default) =>
        db.Courses
            .AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Modules).ThenInclude(m => m.Lessons)
            .Include(c => c.Quizzes).ThenInclude(q => q.Questions)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct);

    public Task<Module?> GetModuleByIdAsync(Guid moduleId, CancellationToken ct = default) =>
        db.Modules.FirstOrDefaultAsync(m => m.Id == moduleId, ct);

    public async Task AddCourseAsync(Course course, CancellationToken ct = default) =>
        await db.Courses.AddAsync(course, ct);

    public void DeleteCourse(Course course) =>
        db.Courses.Remove(course);

    public async Task AddModuleAsync(Module module, CancellationToken ct = default) =>
        await db.Modules.AddAsync(module, ct);

    public async Task AddLessonAsync(Lesson lesson, CancellationToken ct = default) =>
        await db.Lessons.AddAsync(lesson, ct);

    public Task<Enrollment?> GetEnrollmentAsync(Guid studentId, Guid courseId, CancellationToken ct = default) =>
        db.Enrollments.FirstOrDefaultAsync(e => e.StudentId == studentId && e.CourseId == courseId, ct);

    public Task<Enrollment?> GetEnrollmentByIdAsync(Guid enrollmentId, CancellationToken ct = default) =>
        db.Enrollments.FirstOrDefaultAsync(e => e.Id == enrollmentId, ct);

    public Task<List<Enrollment>> GetEnrollmentsByStudentAsync(Guid studentId, CancellationToken ct = default) =>
        db.Enrollments
            .AsNoTracking()
            .Where(e => e.StudentId == studentId)
            .OrderByDescending(e => e.EnrolledAt)
            .ToListAsync(ct);

    public Task<List<Enrollment>> GetEnrollmentsByCourseAsync(Guid courseId, CancellationToken ct = default) =>
        db.Enrollments
            .AsNoTracking()
            .Where(e => e.CourseId == courseId)
            .ToListAsync(ct);

    public Task<List<Enrollment>> GetAllEnrollmentsAsync(CancellationToken ct = default) =>
        db.Enrollments.AsNoTracking().ToListAsync(ct);

    public async Task AddEnrollmentAsync(Enrollment enrollment, CancellationToken ct = default) =>
        await db.Enrollments.AddAsync(enrollment, ct);

    public Task<Quiz?> GetQuizWithQuestionsAsync(Guid quizId, CancellationToken ct = default) =>
        db.Quizzes
            .AsNoTracking()
            .Include(q => q.Questions)
            .FirstOrDefaultAsync(q => q.Id == quizId, ct);

    public Task<List<Quiz>> GetQuizzesByCourseAsync(Guid courseId, CancellationToken ct = default) =>
        db.Quizzes
            .AsNoTracking()
            .Include(q => q.Questions)
            .Where(q => q.CourseId == courseId)
            .ToListAsync(ct);

    public async Task AddQuizAsync(Quiz quiz, CancellationToken ct = default) =>
        await db.Quizzes.AddAsync(quiz, ct);

    public async Task AddQuizAttemptAsync(QuizAttempt attempt, CancellationToken ct = default) =>
        await db.QuizAttempts.AddAsync(attempt, ct);

    public Task<bool> HasPassedQuizAttemptAsync(Guid studentId, Guid quizId, CancellationToken ct = default) =>
        db.QuizAttempts.AsNoTracking().AnyAsync(a => a.StudentId == studentId && a.QuizId == quizId && a.Passed, ct);

    public Task<List<QuizAttempt>> GetQuizAttemptsByStudentAsync(Guid studentId, CancellationToken ct = default) =>
        db.QuizAttempts
            .AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.SubmittedAt)
            .ToListAsync(ct);

    public Task<List<QuizAttempt>> GetAllQuizAttemptsAsync(CancellationToken ct = default) =>
        db.QuizAttempts.AsNoTracking().ToListAsync(ct);

    public async Task AddAuditLogAsync(AuditLog log, CancellationToken ct = default) =>
        await db.AuditLogs.AddAsync(log, ct);

    public Task<List<AuditLog>> GetAuditLogsAsync(int take = 100, CancellationToken ct = default) =>
        db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(l => l.OccurredAt)
            .Take(take)
            .ToListAsync(ct);

    public async Task<ReportOverviewDto> GetReportOverviewAsync(CancellationToken ct = default)
    {
        var activeStudents = await db.Users.AsNoTracking().CountAsync(u => u.Role == UserRole.Student && u.IsActive, ct);
        var totalCourses = await db.Courses.AsNoTracking().CountAsync(ct);
        var totalEnrollments = await db.Enrollments.AsNoTracking().CountAsync(ct);
        var completedEnrollments = await db.Enrollments.AsNoTracking().CountAsync(e => e.Status == EnrollmentStatus.Completed, ct);
        var totalQuizAttempts = await db.QuizAttempts.AsNoTracking().CountAsync(ct);

        decimal avgQuizScore = 0m;
        if (totalQuizAttempts > 0)
        {
            var rawAvg = await db.QuizAttempts.AsNoTracking().AverageAsync(a => (double)a.Score, ct);
            avgQuizScore = Math.Round((decimal)rawAvg, 2);
        }

        var completionRate = totalEnrollments > 0
            ? Math.Round((decimal)completedEnrollments / totalEnrollments * 100m, 2)
            : 0m;

        return new ReportOverviewDto(
            activeStudents,
            totalCourses,
            totalEnrollments,
            completedEnrollments,
            completionRate,
            avgQuizScore,
            totalQuizAttempts);
    }

    public async Task<List<(string StudentName, string Email, string Status, decimal ProgressPercent, string? CertificateCode)>> GetCourseReportRowsAsync(
        Guid courseId,
        CancellationToken ct = default)
    {
        var joined = await (
            from e in db.Enrollments.AsNoTracking()
            where e.CourseId == courseId
            join u in db.Users.AsNoTracking() on e.StudentId equals u.Id into usersGroup
            from u in usersGroup.DefaultIfEmpty()
            orderby e.EnrolledAt descending
            select new
            {
                StudentName = u != null ? u.FullName : "Desconhecido",
                Email = u != null ? u.Email : string.Empty,
                Status = e.Status.ToString(),
                e.ProgressPercent,
                e.CertificateCode
            }).ToListAsync(ct);

        return joined
            .Select(r => (r.StudentName, r.Email, r.Status, r.ProgressPercent, (string?)r.CertificateCode))
            .ToList();
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);
}
