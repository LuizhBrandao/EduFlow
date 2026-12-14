using EduFlow.Application.DTOs;
using EduFlow.Domain.Entities;

namespace EduFlow.Application.Interfaces;

public interface IUserRepository
{
    Task<User?> GetUserByIdAsync(Guid id, CancellationToken ct = default);
    Task<User?> GetUserByEmailAsync(string email, CancellationToken ct = default);
    Task<List<User>> GetAllUsersAsync(CancellationToken ct = default);
    Task<int> CountActiveAdminsAsync(CancellationToken ct = default);
    Task AddUserAsync(User user, CancellationToken ct = default);
}

public interface ICourseRepository
{
    Task<List<Course>> GetCoursesAsync(bool onlyPublished, CancellationToken ct = default);
    Task<List<CourseSummaryDto>> GetCourseSummariesAsync(bool onlyPublished, Guid? instructorIdFilter = null, CancellationToken ct = default);
    Task<Course?> GetCourseWithDetailsAsync(Guid courseId, CancellationToken ct = default);
    Task<Course?> GetCourseWithDetailsReadOnlyAsync(Guid courseId, CancellationToken ct = default);
    Task<Module?> GetModuleByIdAsync(Guid moduleId, CancellationToken ct = default);
    Task AddCourseAsync(Course course, CancellationToken ct = default);
    void DeleteCourse(Course course);
    Task AddModuleAsync(Module module, CancellationToken ct = default);
    Task AddLessonAsync(Lesson lesson, CancellationToken ct = default);
}

public interface IEnrollmentRepository
{
    Task<Enrollment?> GetEnrollmentAsync(Guid studentId, Guid courseId, CancellationToken ct = default);
    Task<Enrollment?> GetEnrollmentByIdAsync(Guid enrollmentId, CancellationToken ct = default);
    Task<List<Enrollment>> GetEnrollmentsByStudentAsync(Guid studentId, CancellationToken ct = default);
    Task<List<Enrollment>> GetEnrollmentsByCourseAsync(Guid courseId, CancellationToken ct = default);
    Task<List<Enrollment>> GetAllEnrollmentsAsync(CancellationToken ct = default);
    Task AddEnrollmentAsync(Enrollment enrollment, CancellationToken ct = default);
}

public interface IQuizRepository
{
    Task<Quiz?> GetQuizWithQuestionsAsync(Guid quizId, CancellationToken ct = default);
    Task<List<Quiz>> GetQuizzesByCourseAsync(Guid courseId, CancellationToken ct = default);
    Task AddQuizAsync(Quiz quiz, CancellationToken ct = default);
    Task AddQuizAttemptAsync(QuizAttempt attempt, CancellationToken ct = default);
    Task<bool> HasPassedQuizAttemptAsync(Guid studentId, Guid quizId, CancellationToken ct = default);
    Task<List<QuizAttempt>> GetQuizAttemptsByStudentAsync(Guid studentId, CancellationToken ct = default);
    Task<List<QuizAttempt>> GetAllQuizAttemptsAsync(CancellationToken ct = default);
}

public interface IAuditLogRepository
{
    Task AddAuditLogAsync(AuditLog log, CancellationToken ct = default);
    Task<List<AuditLog>> GetAuditLogsAsync(int take = 100, CancellationToken ct = default);
}

public interface IAnalyticsReadGateway
{
    Task<ReportOverviewDto> GetReportOverviewAsync(CancellationToken ct = default);
    Task<List<(string StudentName, string Email, string Status, decimal ProgressPercent, string? CertificateCode)>> GetCourseReportRowsAsync(Guid courseId, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>
/// Fachada agregada preservando compatibilidade retroativa enquanto segrega os contratos ISP por Agregado.
/// </summary>
public interface IEduFlowRepository :
    IUserRepository,
    ICourseRepository,
    IEnrollmentRepository,
    IQuizRepository,
    IAuditLogRepository,
    IAnalyticsReadGateway,
    IUnitOfWork;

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
    Task<string> ExportDatabaseAsJsonAsync(bool anonymizePii = false, CancellationToken ct = default);
}
