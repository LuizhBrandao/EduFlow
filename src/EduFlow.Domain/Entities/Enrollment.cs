using EduFlow.Domain.Enums;

namespace EduFlow.Domain.Entities;

public class Enrollment
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid CourseId { get; private set; }
    public Guid StudentId { get; private set; }
    public EnrollmentStatus Status { get; private set; } = EnrollmentStatus.Active;
    public decimal ProgressPercent { get; private set; }
    public List<Guid> CompletedLessonIds { get; private set; } = new();
    public string? CertificateCode { get; private set; }
    public DateTime EnrolledAt { get; private set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; private set; }

    private Enrollment() { }

    public Enrollment(Guid courseId, Guid studentId)
    {
        CourseId = courseId;
        StudentId = studentId;
    }

    public bool CompleteLesson(Guid lessonId, int totalCourseLessons)
    {
        if (!CompletedLessonIds.Contains(lessonId))
        {
            CompletedLessonIds.Add(lessonId);
        }

        if (totalCourseLessons > 0)
        {
            ProgressPercent = Math.Min(100m, Math.Round((decimal)CompletedLessonIds.Count / totalCourseLessons * 100m, 2));
        }

        if (ProgressPercent >= 100m && Status != EnrollmentStatus.Completed)
        {
            Status = EnrollmentStatus.Completed;
            CompletedAt = DateTime.UtcNow;
            return true; // Newly completed course
        }

        return false;
    }

    public void IssueCertificate(string certificateCode)
    {
        if (string.IsNullOrWhiteSpace(CertificateCode))
        {
            CertificateCode = certificateCode;
        }
    }
}

public class AuditLog
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid? UserId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string EntityName { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string MaskedPayload { get; private set; } = string.Empty;
    public string IpAddress { get; private set; } = "127.0.0.1";
    public DateTime OccurredAt { get; private set; } = DateTime.UtcNow;

    private AuditLog() { }

    public AuditLog(Guid? userId, string action, string entityName, string entityId, string maskedPayload, string ipAddress)
    {
        UserId = userId;
        Action = action;
        EntityName = entityName;
        EntityId = entityId;
        MaskedPayload = maskedPayload;
        IpAddress = ipAddress;
    }
}
