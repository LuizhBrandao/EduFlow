using EduFlow.Domain.Exceptions;

namespace EduFlow.Domain.Entities;

public class Lesson
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid ModuleId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string ContentMarkdown { get; private set; } = string.Empty;
    public string? VideoUrl { get; private set; }
    public int OrderIndex { get; private set; }
    public int DurationMinutes { get; private set; }

    private Lesson() { }

    public Lesson(Guid moduleId, string title, string contentMarkdown, int orderIndex, int durationMinutes, string? videoUrl = null)
    {
        if (moduleId == Guid.Empty)
            throw new DomainException("Identificador do módulo é obrigatório.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Título da aula é obrigatório.");
        if (title.Trim().Length > 200)
            throw new DomainException("Título da aula deve ter no máximo 200 caracteres.");
        if (string.IsNullOrWhiteSpace(contentMarkdown))
            throw new DomainException("Conteúdo pedagógico da aula é obrigatório.");
        if (orderIndex < 0)
            throw new DomainException("O índice de ordenação da aula não pode ser negativo.");

        string? sanitizedVideoUrl = null;
        if (!string.IsNullOrWhiteSpace(videoUrl))
        {
            var candidate = videoUrl.Trim();
            if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new DomainException("A URL do vídeo deve ser um endereço HTTPS válido.");
            sanitizedVideoUrl = uri.ToString();
        }

        ModuleId = moduleId;
        Title = title.Trim();
        ContentMarkdown = contentMarkdown.Trim();
        OrderIndex = orderIndex;
        DurationMinutes = Math.Max(1, durationMinutes);
        VideoUrl = sanitizedVideoUrl;
    }
}
