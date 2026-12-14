using EduFlow.Domain.Enums;
using EduFlow.Domain.Exceptions;

namespace EduFlow.Domain.Entities;

public class Enrollment
{
    private List<Guid> _completedLessonIds = new();

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid CourseId { get; private set; }
    public Guid StudentId { get; private set; }
    public EnrollmentStatus Status { get; private set; } = EnrollmentStatus.Active;
    public decimal ProgressPercent { get; private set; }
    public IReadOnlyList<Guid> CompletedLessonIds => _completedLessonIds.AsReadOnly();
    public string? CertificateCode { get; private set; }
    public DateTime EnrolledAt { get; private set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; private set; }

    private Enrollment() { }

    public Enrollment(Guid courseId, Guid studentId)
    {
        if (courseId == Guid.Empty)
            throw new DomainException("Identificador do curso é obrigatório.");
        if (studentId == Guid.Empty)
            throw new DomainException("Identificador do aluno é obrigatório.");

        CourseId = courseId;
        StudentId = studentId;
    }

    public bool CompleteLesson(Guid lessonId, int totalCourseLessons, IReadOnlySet<Guid>? validCourseLessonIds = null)
    {
        if (Status == EnrollmentStatus.Cancelled)
            throw new DomainException("Não é permitido concluir aulas em uma matrícula cancelada.");
        if (lessonId == Guid.Empty)
            throw new DomainException("Identificador da aula inválido.");
        if (validCourseLessonIds is not null && !validCourseLessonIds.Contains(lessonId))
            throw new DomainException("A aula informada não pertence ao curso desta matrícula.");

        if (totalCourseLessons <= 0)
            return false;

        if (!_completedLessonIds.Contains(lessonId))
        {
            _completedLessonIds.Add(lessonId);
        }

        int validCompletedCount = validCourseLessonIds is not null
            ? _completedLessonIds.Count(validCourseLessonIds.Contains)
            : _completedLessonIds.Count;

        ProgressPercent = Math.Min(100m, Math.Round((decimal)validCompletedCount / totalCourseLessons * 100m, 2));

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
        if (Status != EnrollmentStatus.Completed)
            throw new DomainException("O certificado digital só pode ser emitido para matrículas 100% concluídas.");
        if (string.IsNullOrWhiteSpace(certificateCode))
            throw new DomainException("O código do certificado digital é obrigatório.");

        if (string.IsNullOrWhiteSpace(CertificateCode))
        {
            CertificateCode = certificateCode.Trim();
        }
    }

    public void Cancel()
    {
        if (Status == EnrollmentStatus.Completed)
            throw new DomainException("Não é possível cancelar uma matrícula já concluída e certificada.");

        Status = EnrollmentStatus.Cancelled;
    }
}
