using System.Text.Json;
using EduFlow.Application.Common;
using EduFlow.Application.DTOs;
using EduFlow.Application.Interfaces;
using EduFlow.Application.Plugins;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using EduFlow.Domain.Exceptions;
using EduFlow.Domain.ValueObjects;
using Microsoft.Extensions.Caching.Memory;

namespace EduFlow.Application.UseCases;

public sealed class GovernanceAndLgpdUseCases(
    IUserRepository userRepository,
    ICourseRepository courseRepository,
    IEnrollmentRepository enrollmentRepository,
    IQuizRepository quizRepository,
    IAuditLogRepository auditLogRepository,
    IAnalyticsReadGateway analyticsReadGateway,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IDataMasker dataMasker,
    ICsvExporter csvExporter,
    ILogicalBackupService backupService,
    PluginDispatcher pluginDispatcher,
    IMemoryCache cache)
{
    public Task<ReportOverviewDto> GetReportOverviewAsync(CancellationToken ct = default) =>
        analyticsReadGateway.GetReportOverviewAsync(ct);

    public async Task<(byte[] CsvBytes, string FileName)> ExportCourseReportCsvAsync(
        Guid courseId,
        Guid currentUserId,
        bool isAdmin,
        string ipAddress,
        CancellationToken ct = default)
    {
        var course = await courseRepository.GetCourseWithDetailsReadOnlyAsync(courseId, ct)
            ?? throw new ResourceNotFoundException("Curso não encontrado.");

        if (!isAdmin && course.InstructorId != currentUserId)
            throw new ForbiddenAccessException("Você não possui permissão para exportar relatórios de alunos de outro instrutor.");

        var rawRows = await analyticsReadGateway.GetCourseReportRowsAsync(courseId, ct);
        var maskedRows = rawRows.Select(r => (
            r.StudentName,
            EmailMasked: dataMasker.MaskEmail(r.Email),
            r.Status,
            r.ProgressPercent,
            r.CertificateCode));

        var bytes = csvExporter.ExportCourseReportCsv(maskedRows);

        await auditLogRepository.AddAuditLogAsync(new AuditLog(
            currentUserId,
            AuditActions.ReportCsvExport,
            nameof(Course),
            courseId.ToString(),
            JsonSerializer.Serialize(new { course.Title, exportedRows = rawRows.Count }),
            ipAddress), ct);
        await unitOfWork.SaveChangesAsync(ct);

        return (bytes, $"relatorio-curso-{courseId:N}.csv");
    }

    public async Task<LgpdPersonalDataExportDto> ExportMyDataAsync(
        Guid userId,
        string ipAddress,
        CancellationToken ct = default)
    {
        var user = await userRepository.GetUserByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            throw new ResourceNotFoundException("Titular não encontrado ou conta inativa.");

        var enrollments = await enrollmentRepository.GetEnrollmentsByStudentAsync(userId, ct);
        var attempts = await quizRepository.GetQuizAttemptsByStudentAsync(userId, ct);
        var allCourses = await courseRepository.GetCourseSummariesAsync(onlyPublished: false, instructorIdFilter: null, ct);
        var courseTitleMap = allCourses.ToDictionary(c => c.Id, c => c.Title);

        var quizTitleMap = new Dictionary<Guid, string>();
        foreach (var courseId in enrollments.Select(e => e.CourseId).Distinct())
        {
            var quizzes = await quizRepository.GetQuizzesByCourseAsync(courseId, ct);
            foreach (var q in quizzes)
            {
                quizTitleMap[q.Id] = q.Title;
            }
        }

        await auditLogRepository.AddAuditLogAsync(new AuditLog(
            userId,
            AuditActions.LgpdDataExport,
            nameof(User),
            userId.ToString(),
            JsonSerializer.Serialize(new { emailMasked = dataMasker.MaskEmail(user.Email) }),
            ipAddress), ct);
        await unitOfWork.SaveChangesAsync(ct);

        var profile = new UserProfileResponse(
            user.Id,
            user.FullName,
            user.Email,
            user.Role.ToString(),
            user.Points,
            user.Badges,
            user.CreatedAt,
            user.PrivacyPolicyAcceptedAt);

        var enrollmentDtos = enrollments.Select(e => new LgpdEnrollmentExportItemDto(
            e.Id,
            e.CourseId,
            courseTitleMap.GetValueOrDefault(e.CourseId, "Curso Removido"),
            e.Status.ToString(),
            e.ProgressPercent,
            e.CertificateCode,
            e.EnrolledAt,
            e.CompletedAt)).ToList();

        var attemptDtos = attempts.Select(a => new LgpdQuizAttemptExportItemDto(
            a.Id,
            a.QuizId,
            quizTitleMap.GetValueOrDefault(a.QuizId, "Avaliação"),
            a.Score,
            a.Passed,
            a.SubmittedAt)).ToList();

        return new LgpdPersonalDataExportDto(
            LgpdNotice: "Exportação integral de dados pessoais conforme Art. 18, incisos II e V da LGPD (Confirmação e Portabilidade).",
            LegalBasis: "Art. 7º, V (Execução de contrato educacional e emissão de certificado) e Art. 7º, IX (Legítimo interesse pedagógico/gamificação).",
            DpoContact: "dpo@eduflow.edu.br (Encarregado de Proteção de Dados — Art. 41 LGPD)",
            ExportedAtUtc: DateTime.UtcNow,
            Profile: profile,
            Enrollments: enrollmentDtos,
            QuizAttempts: attemptDtos);
    }

    public async Task<UserProfileResponse> RectifyMyDataAsync(
        Guid userId,
        UpdateMyDataRequest request,
        string ipAddress,
        CancellationToken ct = default)
    {
        var user = await userRepository.GetUserByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            throw new ResourceNotFoundException("Titular não encontrado ou conta inativa.");

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (!string.Equals(user.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))
        {
            var conflict = await userRepository.GetUserByEmailAsync(normalizedEmail, ct);
            if (conflict is not null && conflict.Id != user.Id)
                throw new DomainConflictException("Já existe outra conta utilizando o e-mail informado.");
        }

        string? newPasswordHash = null;
        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            if (string.IsNullOrWhiteSpace(request.CurrentPassword) ||
                !passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
            {
                throw new ForbiddenAccessException("A senha atual informada está incorreta.");
            }
            newPasswordHash = passwordHasher.Hash(request.NewPassword);
        }

        user.UpdatePersonalData(request.FullName, normalizedEmail, newPasswordHash);

        await auditLogRepository.AddAuditLogAsync(new AuditLog(
            user.Id,
            AuditActions.LgpdDataRectification,
            nameof(User),
            user.Id.ToString(),
            dataMasker.MaskPayload(JsonSerializer.Serialize(new
            {
                emailMasked = dataMasker.MaskEmail(user.Email),
                passwordChanged = newPasswordHash is not null
            })),
            ipAddress), ct);

        await unitOfWork.SaveChangesAsync(ct);

        return new UserProfileResponse(
            user.Id,
            user.FullName,
            user.Email,
            user.Role.ToString(),
            user.Points,
            user.Badges,
            user.CreatedAt,
            user.PrivacyPolicyAcceptedAt);
    }

    public async Task AnonymizeMyDataAsync(Guid userId, string ipAddress, CancellationToken ct = default)
    {
        var user = await userRepository.GetUserByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            throw new ResourceNotFoundException("Titular não encontrado ou já anonimizado.");

        if (user.Role == UserRole.Admin)
        {
            var activeAdmins = await userRepository.CountActiveAdminsAsync(ct);
            if (activeAdmins <= 1)
                throw new DomainConflictException("Não é permitido anonimizar o único Administrador ativo da plataforma. Promova outro Administrador antes de prosseguir.");
        }

        user.Anonymize();
        await auditLogRepository.AddAuditLogAsync(new AuditLog(
            user.Id,
            AuditActions.LgpdAnonymize,
            nameof(User),
            user.Id.ToString(),
            "{\"reason\":\"Solicitação expressa do titular (Art. 18, VI LGPD — Direito à Anonimização/Eliminação)\"}",
            ipAddress), ct);

        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetAuditLogsAsync(int take, CancellationToken ct = default)
    {
        int clampedTake = Math.Clamp(take, 1, 200);
        var logs = await auditLogRepository.GetAuditLogsAsync(clampedTake, ct);
        return logs.Select(l => new AuditLogDto(
            l.Id,
            l.UserId,
            l.Action,
            l.EntityName,
            l.EntityId,
            l.MaskedPayload,
            l.IpAddress,
            l.OccurredAt)).ToList();
    }

    public async Task<(byte[] JsonBytes, string FileName)> ExportBackupJsonAsync(
        Guid adminUserId,
        bool anonymizePii,
        string ipAddress,
        CancellationToken ct = default)
    {
        await auditLogRepository.AddAuditLogAsync(new AuditLog(
            adminUserId,
            AuditActions.AdminBackupExport,
            "Database",
            "Snapshot",
            JsonSerializer.Serialize(new { anonymizePii }),
            ipAddress), ct);
        await unitOfWork.SaveChangesAsync(ct);

        var json = await backupService.ExportDatabaseAsJsonAsync(anonymizePii, ct);
        var bytes = System.Text.Encoding.UTF8.GetBytes(json);
        return (bytes, $"eduflow-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
    }

    public IReadOnlyList<PluginDescriptorDto> ListPlugins() =>
        cache.GetOrCreate(CacheKeys.LoadedPlugins, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            return pluginDispatcher.ListLoadedPlugins();
        }) ?? [];
}
