using System.ComponentModel.DataAnnotations;
using EduFlow.Domain.Enums;

namespace EduFlow.Application.DTOs;

public sealed record RegisterRequest(
    [param: Required(ErrorMessage = "O nome completo é obrigatório.")]
    [param: StringLength(160, MinimumLength = 2, ErrorMessage = "O nome completo deve ter entre 2 e 160 caracteres.")]
    string FullName,

    [param: Required(ErrorMessage = "O e-mail é obrigatório.")]
    [param: EmailAddress(ErrorMessage = "Informe um endereço de e-mail válido.")]
    [param: StringLength(160, ErrorMessage = "O e-mail deve ter no máximo 160 caracteres.")]
    string Email,

    [param: Required(ErrorMessage = "A senha é obrigatória.")]
    [param: StringLength(128, MinimumLength = 8, ErrorMessage = "A senha deve ter entre 8 e 128 caracteres.")]
    string Password,

    UserRole Role = UserRole.Student
) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(Password))
        {
            bool hasUpper = Password.Any(char.IsUpper);
            bool hasLower = Password.Any(char.IsLower);
            bool hasDigit = Password.Any(char.IsDigit);

            if (!hasUpper || !hasLower || !hasDigit)
            {
                yield return new ValidationResult(
                    "A senha deve conter pelo menos uma letra maiúscula, uma minúscula e um número.",
                    [nameof(Password)]);
            }
        }
    }
}

public sealed record LoginRequest(
    [param: Required(ErrorMessage = "O e-mail é obrigatório.")]
    [param: EmailAddress(ErrorMessage = "Informe um endereço de e-mail válido.")]
    string Email,

    [param: Required(ErrorMessage = "A senha é obrigatória.")]
    string Password
);

public sealed record AuthResponse(
    string Token,
    Guid UserId,
    string FullName,
    string Email,
    string Role,
    int Points,
    IReadOnlyList<string> Badges
);

public sealed record UserProfileResponse(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    int Points,
    IReadOnlyList<string> Badges,
    DateTime CreatedAt,
    DateTime PrivacyPolicyAcceptedAt
);

public sealed record UpdateMyDataRequest(
    [param: Required(ErrorMessage = "O nome completo é obrigatório.")]
    [param: StringLength(160, MinimumLength = 2, ErrorMessage = "O nome completo deve ter entre 2 e 160 caracteres.")]
    string FullName,

    [param: Required(ErrorMessage = "O e-mail é obrigatório.")]
    [param: EmailAddress(ErrorMessage = "Informe um endereço de e-mail válido.")]
    [param: StringLength(160, ErrorMessage = "O e-mail deve ter no máximo 160 caracteres.")]
    string Email,

    string? CurrentPassword = null,
    string? NewPassword = null
) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(NewPassword))
        {
            if (string.IsNullOrWhiteSpace(CurrentPassword))
            {
                yield return new ValidationResult(
                    "Informe a senha atual para definir uma nova senha.",
                    [nameof(CurrentPassword)]);
            }

            if (NewPassword.Length is < 8 or > 128 ||
                !NewPassword.Any(char.IsUpper) ||
                !NewPassword.Any(char.IsLower) ||
                !NewPassword.Any(char.IsDigit))
            {
                yield return new ValidationResult(
                    "A nova senha deve ter entre 8 e 128 caracteres, incluindo letra maiúscula, minúscula e número.",
                    [nameof(NewPassword)]);
            }
        }
    }
}

public sealed record CreateCourseRequest(
    [param: Required(ErrorMessage = "O título do curso é obrigatório.")]
    [param: StringLength(200, MinimumLength = 3, ErrorMessage = "O título do curso deve ter entre 3 e 200 caracteres.")]
    string Title,

    [param: Required(ErrorMessage = "A descrição do curso é obrigatória.")]
    [param: StringLength(2000, MinimumLength = 5, ErrorMessage = "A descrição deve ter entre 5 e 2000 caracteres.")]
    string Description,

    [param: Required(ErrorMessage = "A categoria do curso é obrigatória.")]
    [param: StringLength(100, MinimumLength = 2, ErrorMessage = "A categoria deve ter entre 2 e 100 caracteres.")]
    string Category,

    [param: Range(1, 2000, ErrorMessage = "A carga horária deve estar entre 1 e 2000 horas.")]
    int WorkloadHours,

    bool IsPublished = true
);

public sealed record CourseSummaryDto(
    Guid Id,
    string Title,
    string Description,
    string Category,
    Guid InstructorId,
    int WorkloadHours,
    bool IsPublished,
    int ModulesCount,
    int LessonsCount,
    int QuizzesCount
);

public sealed record CourseDetailDto(
    Guid Id,
    string Title,
    string Description,
    string Category,
    Guid InstructorId,
    int WorkloadHours,
    bool IsPublished,
    bool HasFullContentAccess,
    IReadOnlyList<ModuleDto> Modules,
    IReadOnlyList<QuizPublicDto> Quizzes
);

public sealed record ModuleDto(
    Guid Id,
    string Title,
    int OrderIndex,
    IReadOnlyList<LessonDto> Lessons
);

public sealed record LessonDto(
    Guid Id,
    string Title,
    string? ContentMarkdown,
    string? VideoUrl,
    int OrderIndex,
    int DurationMinutes
);

public sealed record QuizPublicDto(
    Guid Id,
    string Title,
    decimal PassingScore,
    IReadOnlyList<QuizQuestionPublicDto> Questions
);

public sealed record QuizQuestionPublicDto(
    Guid Id,
    string Statement,
    IReadOnlyList<string> Options
);

public sealed record CreateModuleRequest(
    [param: Required(ErrorMessage = "O título do módulo é obrigatório.")]
    [param: StringLength(200, MinimumLength = 2, ErrorMessage = "O título do módulo deve ter entre 2 e 200 caracteres.")]
    string Title,

    [param: Range(0, 1000, ErrorMessage = "A ordem do módulo deve estar entre 0 e 1000.")]
    int OrderIndex
);

public sealed record CreateLessonRequest(
    [param: Required(ErrorMessage = "O título da aula é obrigatório.")]
    [param: StringLength(200, MinimumLength = 2, ErrorMessage = "O título da aula deve ter entre 2 e 200 caracteres.")]
    string Title,

    [param: Required(ErrorMessage = "O conteúdo Markdown da aula é obrigatório.")]
    [param: StringLength(50000, MinimumLength = 5, ErrorMessage = "O conteúdo da aula deve ter entre 5 e 50000 caracteres.")]
    string ContentMarkdown,

    [param: Range(0, 1000, ErrorMessage = "A ordem da aula deve estar entre 0 e 1000.")]
    int OrderIndex,

    [param: Range(1, 600, ErrorMessage = "A duração da aula deve estar entre 1 e 600 minutos.")]
    int DurationMinutes,

    string? VideoUrl = null
);

public sealed record EnrollRequest(
    [param: Required] Guid CourseId
);

public sealed record EnrollmentDto(
    Guid Id,
    Guid CourseId,
    Guid StudentId,
    string Status,
    decimal ProgressPercent,
    IReadOnlyList<Guid> CompletedLessonIds,
    string? CertificateCode,
    DateTime EnrolledAt,
    DateTime? CompletedAt
);

public sealed record CompleteLessonResponseDto(
    Guid Id,
    decimal ProgressPercent,
    string Status,
    IReadOnlyList<Guid> CompletedLessonIds,
    string? CertificateCode,
    IReadOnlyList<EduFlow.Domain.Plugins.PluginExecutionResult> PluginExecutions
);

public sealed record CreateQuizRequest(
    [param: Required(ErrorMessage = "O título da avaliação é obrigatório.")]
    [param: StringLength(200, MinimumLength = 3, ErrorMessage = "O título da avaliação deve ter entre 3 e 200 caracteres.")]
    string Title,

    [param: Range(1, 100, ErrorMessage = "A nota mínima de aprovação deve estar entre 1 e 100.")]
    decimal PassingScore,

    [param: Required(ErrorMessage = "A lista de questões é obrigatória.")]
    [param: MinLength(1, ErrorMessage = "A avaliação deve possuir pelo menos 1 questão.")]
    List<CreateQuizQuestionRequest> Questions
);

public sealed record CreateQuizQuestionRequest(
    [param: Required(ErrorMessage = "O enunciado da questão é obrigatório.")]
    [param: StringLength(2000, MinimumLength = 3, ErrorMessage = "O enunciado deve ter entre 3 e 2000 caracteres.")]
    string Statement,

    [param: Required(ErrorMessage = "As alternativas são obrigatórias.")]
    [param: MinLength(2, ErrorMessage = "A questão deve ter pelo menos 2 alternativas.")]
    List<string> Options,

    int CorrectOptionIndex,

    [param: Range(0.1, 100, ErrorMessage = "O peso da questão deve estar entre 0.1 e 100.")]
    decimal Weight = 1m
) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Options is null || Options.Count < 2)
        {
            yield return new ValidationResult("Informe ao menos 2 alternativas.", [nameof(Options)]);
            yield break;
        }

        if (Options.Any(string.IsNullOrWhiteSpace))
        {
            yield return new ValidationResult("Nenhuma alternativa pode ser vazia.", [nameof(Options)]);
        }

        if (CorrectOptionIndex < 0 || CorrectOptionIndex >= Options.Count)
        {
            yield return new ValidationResult(
                "O índice da alternativa correta está fora dos limites das alternativas fornecidas.",
                [nameof(CorrectOptionIndex)]);
        }
    }
}

public sealed record SubmitQuizRequest(
    [param: Required(ErrorMessage = "Informe as alternativas selecionadas.")]
    [param: MinLength(1, ErrorMessage = "Selecione ao menos uma resposta.")]
    List<int> SelectedOptionIndices
);

public sealed record QuizAttemptResultDto(
    Guid Id,
    decimal Score,
    bool Passed,
    int CorrectCount,
    int TotalQuestions,
    IReadOnlyList<EduFlow.Domain.Plugins.PluginExecutionResult> PluginExecutions
);

public sealed record ReportOverviewDto(
    int ActiveStudents,
    int TotalCourses,
    int TotalEnrollments,
    int CompletedEnrollments,
    decimal CompletionRatePercent,
    decimal AverageQuizScore,
    int TotalQuizAttempts
);

public sealed record PluginDescriptorDto(
    string Name,
    string Version,
    string Description
);

public sealed record AuditLogDto(
    Guid Id,
    Guid? UserId,
    string Action,
    string EntityName,
    string EntityId,
    string MaskedPayload,
    string IpAddress,
    DateTime OccurredAt
);

public sealed record LgpdPersonalDataExportDto(
    string LgpdNotice,
    string LegalBasis,
    string DpoContact,
    DateTime ExportedAtUtc,
    UserProfileResponse Profile,
    IReadOnlyList<LgpdEnrollmentExportItemDto> Enrollments,
    IReadOnlyList<LgpdQuizAttemptExportItemDto> QuizAttempts
);

public sealed record LgpdEnrollmentExportItemDto(
    Guid EnrollmentId,
    Guid CourseId,
    string CourseTitle,
    string Status,
    decimal ProgressPercent,
    string? CertificateCode,
    DateTime EnrolledAt,
    DateTime? CompletedAt
);

public sealed record LgpdQuizAttemptExportItemDto(
    Guid AttemptId,
    Guid QuizId,
    string QuizTitle,
    decimal Score,
    bool Passed,
    DateTime SubmittedAt
);
