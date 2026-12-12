using EduFlow.Domain.Enums;

namespace EduFlow.Domain.Plugins;

public sealed record AvaPluginContext(
    AvaEventType EventType,
    Guid StudentId,
    Guid CourseId,
    Guid? LessonId = null,
    decimal? QuizScore = null
);

public sealed record PluginExecutionResult(
    string PluginName,
    bool Executed,
    string Summary,
    IDictionary<string, object>? Metadata = null
);

public interface IAvaPlugin
{
    string Name { get; }
    string Version { get; }
    string Description { get; }
    bool CanHandle(AvaEventType eventType);
    Task<PluginExecutionResult> ExecuteAsync(AvaPluginContext context, CancellationToken ct = default);
}
