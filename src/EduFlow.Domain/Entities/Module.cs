using EduFlow.Domain.Exceptions;

namespace EduFlow.Domain.Entities;

public class Module
{
    private readonly List<Lesson> _lessons = new();

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid CourseId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public int OrderIndex { get; private set; }
    public IReadOnlyList<Lesson> Lessons => _lessons.AsReadOnly();

    private Module() { }

    public Module(Guid courseId, string title, int orderIndex)
    {
        if (courseId == Guid.Empty)
            throw new DomainException("Identificador do curso é obrigatório.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Título do módulo é obrigatório.");
        if (title.Trim().Length > 200)
            throw new DomainException("Título do módulo deve ter no máximo 200 caracteres.");
        if (orderIndex < 0)
            throw new DomainException("O índice de ordenação do módulo não pode ser negativo.");

        CourseId = courseId;
        Title = title.Trim();
        OrderIndex = orderIndex;
    }

    public Lesson AddLesson(string title, string contentMarkdown, int orderIndex, int durationMinutes, string? videoUrl = null)
    {
        var lesson = new Lesson(Id, title, contentMarkdown, orderIndex, durationMinutes, videoUrl);
        _lessons.Add(lesson);
        return lesson;
    }
}
