using EduFlow.Application.Interfaces;
using EduFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduFlow.Infrastructure.Persistence;

public sealed class EduFlowRepository(EduFlowDbContext db) : IEduFlowRepository
{
    public Task<User?> GetUserByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> GetUserByEmailAsync(string email, CancellationToken ct = default) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == email.Trim().ToLowerInvariant(), ct);

    public Task<List<User>> GetAllUsersAsync(CancellationToken ct = default) =>
        db.Users.OrderBy(u => u.FullName).ToListAsync(ct);

    public async Task AddUserAsync(User user, CancellationToken ct = default) =>
        await db.Users.AddAsync(user, ct);

    public Task<List<Course>> GetCoursesAsync(bool onlyPublished, CancellationToken ct = default) =>
        db.Courses
            .Include(c => c.Modules).ThenInclude(m => m.Lessons)
            .Include(c => c.Quizzes).ThenInclude(q => q.Questions)
            .Where(c => !onlyPublished || c.IsPublished)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync(ct);

    public Task<Course?> GetCourseWithDetailsAsync(Guid courseId, CancellationToken ct = default) =>
        db.Courses
            .Include(c => c.Modules.OrderBy(m => m.OrderIndex)).ThenInclude(m => m.Lessons.OrderBy(l => l.OrderIndex))
            .Include(c => c.Quizzes).ThenInclude(q => q.Questions)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct);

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
        db.Enrollments.Where(e => e.StudentId == studentId).OrderByDescending(e => e.EnrolledAt).ToListAsync(ct);

    public Task<List<Enrollment>> GetEnrollmentsByCourseAsync(Guid courseId, CancellationToken ct = default) =>
        db.Enrollments.Where(e => e.CourseId == courseId).ToListAsync(ct);

    public Task<List<Enrollment>> GetAllEnrollmentsAsync(CancellationToken ct = default) =>
        db.Enrollments.ToListAsync(ct);

    public async Task AddEnrollmentAsync(Enrollment enrollment, CancellationToken ct = default) =>
        await db.Enrollments.AddAsync(enrollment, ct);

    public Task<Quiz?> GetQuizWithQuestionsAsync(Guid quizId, CancellationToken ct = default) =>
        db.Quizzes.Include(q => q.Questions).FirstOrDefaultAsync(q => q.Id == quizId, ct);

    public Task<List<Quiz>> GetQuizzesByCourseAsync(Guid courseId, CancellationToken ct = default) =>
        db.Quizzes.Include(q => q.Questions).Where(q => q.CourseId == courseId).ToListAsync(ct);

    public async Task AddQuizAsync(Quiz quiz, CancellationToken ct = default) =>
        await db.Quizzes.AddAsync(quiz, ct);

    public async Task AddQuizAttemptAsync(QuizAttempt attempt, CancellationToken ct = default) =>
        await db.QuizAttempts.AddAsync(attempt, ct);

    public Task<List<QuizAttempt>> GetQuizAttemptsByStudentAsync(Guid studentId, CancellationToken ct = default) =>
        db.QuizAttempts.Where(a => a.StudentId == studentId).OrderByDescending(a => a.SubmittedAt).ToListAsync(ct);

    public Task<List<QuizAttempt>> GetAllQuizAttemptsAsync(CancellationToken ct = default) =>
        db.QuizAttempts.ToListAsync(ct);

    public async Task AddAuditLogAsync(AuditLog log, CancellationToken ct = default) =>
        await db.AuditLogs.AddAsync(log, ct);

    public Task<List<AuditLog>> GetAuditLogsAsync(int take = 100, CancellationToken ct = default) =>
        db.AuditLogs.OrderByDescending(l => l.OccurredAt).Take(take).ToListAsync(ct);

    public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);
}
