using EduFlow.Application.DTOs;
using EduFlow.Application.Interfaces;
using EduFlow.Domain.Enums;
using EduFlow.Domain.Plugins;

namespace EduFlow.Application.Plugins;

public sealed class GamificationPlugin(IUserRepository userRepository) : IAvaPlugin
{
    public string Name => "GamificationPlugin";
    public string Version => "1.0.0";
    public string Description => "Concede pontos e badges de engajamento ao concluir aulas, quizzes e cursos.";

    public bool CanHandle(AvaEventType eventType) =>
        eventType is AvaEventType.LessonCompleted or AvaEventType.QuizPassed or AvaEventType.CourseCompleted;

    public async Task<PluginExecutionResult> ExecuteAsync(AvaPluginContext context, CancellationToken ct = default)
    {
        var user = await userRepository.GetUserByIdAsync(context.StudentId, ct);
        if (user is null || !user.IsActive)
            return new PluginExecutionResult(Name, false, "Usuário não encontrado ou inativo.");

        int pointsAdded = 0;
        string? badgeAwarded = null;

        switch (context.EventType)
        {
            case AvaEventType.LessonCompleted:
                pointsAdded = 10;
                user.AddPoints(pointsAdded);
                break;

            case AvaEventType.QuizPassed:
                pointsAdded = 50;
                user.AddPoints(pointsAdded);
                if (context.QuizScore >= 90m)
                {
                    badgeAwarded = "Quiz Master";
                    user.AwardBadge(badgeAwarded);
                }
                break;

            case AvaEventType.CourseCompleted:
                pointsAdded = 100;
                badgeAwarded = "Concluinte EaD";
                user.AddPoints(pointsAdded);
                user.AwardBadge(badgeAwarded);
                break;
        }

        var metadata = new Dictionary<string, object>
        {
            ["pointsAdded"] = pointsAdded,
            ["totalPoints"] = user.Points,
            ["badgeAwarded"] = badgeAwarded ?? "Nenhum"
        };

        return new PluginExecutionResult(
            Name,
            true,
            $"+{pointsAdded} pontos atribuídos" + (badgeAwarded is not null ? $" e badge '{badgeAwarded}' desbloqueada!" : "."),
            metadata);
    }
}

public sealed class CertificatePlugin(IEnrollmentRepository enrollmentRepository) : IAvaPlugin
{
    public string Name => "CertificatePlugin";
    public string Version => "1.0.0";
    public string Description => "Emite código de certificado digital verificável ao concluir 100% de um curso.";

    public bool CanHandle(AvaEventType eventType) => eventType == AvaEventType.CourseCompleted;

    public async Task<PluginExecutionResult> ExecuteAsync(AvaPluginContext context, CancellationToken ct = default)
    {
        var enrollment = await enrollmentRepository.GetEnrollmentAsync(context.StudentId, context.CourseId, ct);
        if (enrollment is null)
            return new PluginExecutionResult(Name, false, "Matrícula não encontrada.");

        if (enrollment.Status != EnrollmentStatus.Completed)
            return new PluginExecutionResult(Name, false, "A matrícula ainda não atingiu 100% de conclusão.");

        var code = enrollment.CertificateCode
                   ?? $"EDF-{DateTime.UtcNow:yyyy}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        enrollment.IssueCertificate(code);

        return new PluginExecutionResult(
            Name,
            true,
            $"Certificado digital emitido: {code}",
            new Dictionary<string, object> { ["certificateCode"] = code });
    }
}

public sealed class PluginDispatcher(IEnumerable<IAvaPlugin> plugins, IUnitOfWork? unitOfWork = null)
{
    public IReadOnlyList<PluginDescriptorDto> ListLoadedPlugins() =>
        plugins.Select(p => new PluginDescriptorDto(p.Name, p.Version, p.Description)).ToList();

    public async Task<List<PluginExecutionResult>> DispatchAsync(
        AvaPluginContext context,
        CancellationToken ct = default,
        bool autoSave = true)
    {
        var results = new List<PluginExecutionResult>();
        foreach (var plugin in plugins.Where(p => p.CanHandle(context.EventType)))
        {
            var result = await plugin.ExecuteAsync(context, ct);
            results.Add(result);
        }

        if (autoSave && unitOfWork is not null && results.Any(r => r.Executed))
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        return results;
    }
}
