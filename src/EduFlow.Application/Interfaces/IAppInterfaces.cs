using EduFlow.Domain.Entities;

namespace EduFlow.Application.Interfaces;

public interface IEduFlowRepository
{
    // Users
    Task<User?> GetUserByIdAsync(Guid id, CancellationToken ct = default);
    Task<User?> GetUserByEmailAsync(string email, CancellationToken ct = default);
    Task<List<User>> GetAllUsersAsync(CancellationToken ct = default);
    Task AddUserAsync(User user, CancellationToken ct = default);

    // Courses
    Task<List<Course>> GetCoursesAsync(bool onlyPublished, CancellationToken ct = default);
    Task<Course?> GetCourseWithDetailsAsync(Guid courseId, CancellationToken ct = default);
    Task AddCourseAsync(Course course, CancellationToken ct = default);
    void DeleteCourse(Course course);
    Task AddModuleAsync(Module module, CancellationToken ct = default);
    Task AddLessonAsync(Lesson lesson, CancellationToken ct = default);

    // Enrollments
    Task<Enrollment?> GetEnrollmentAsync(Guid studentId, Guid courseId, CancellationToken ct = default);
    Task<Enrollment?> GetEnrollmentByIdAsync(Guid enrollmentId, CancellationToken ct = default);
    Task<List<Enrollment>> GetEnrollmentsByStudentAsync(Guid studentId, CancellationToken ct = default);
    Task<List<Enrollment>> GetEnrollmentsByCourseAsync(Guid courseId, CancellationToken ct = default);
    Task<List<Enrollment>> GetAllEnrollmentsAsync(CancellationToken ct = default);
    Task AddEnrollmentAsync(Enrollment enrollment, CancellationToken ct = default);

    // Quizzes
    Task<Quiz?> GetQuizWithQuestionsAsync(Guid quizId, CancellationToken ct = default);
    Task<List<Quiz>> GetQuizzesByCourseAsync(Guid courseId, CancellationToken ct = default);
    Task AddQuizAsync(Quiz quiz, CancellationToken ct = default);
    Task AddQuizAttemptAsync(QuizAttempt attempt, CancellationToken ct = default);
    Task<List<QuizAttempt>> GetQuizAttemptsByStudentAsync(Guid studentId, CancellationToken ct = default);
    Task<List<QuizAttempt>> GetAllQuizAttemptsAsync(CancellationToken ct = default);

    // Audit Logs
    Task AddAuditLogAsync(AuditLog log, CancellationToken ct = default);
    Task<List<AuditLog>> GetAuditLogsAsync(int take = 100, CancellationToken ct = default);

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface IJwtTokenService
{
    string GenerateToken(User user);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface IDataMasker
{
    string MaskEmail(string email);
    string MaskPayload(string rawJson);
}

public interface ICsvExporter
{
    byte[] ExportCourseReportCsv(IEnumerable<(string StudentName, string EmailMasked, string Status, decimal ProgressPercent, string? CertificateCode)> rows);
}

public interface ILogicalBackupService
{
    Task<string> ExportDatabaseAsJsonAsync(CancellationToken ct = default);
}
