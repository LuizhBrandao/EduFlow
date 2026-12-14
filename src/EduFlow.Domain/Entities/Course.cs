using EduFlow.Domain.Exceptions;

namespace EduFlow.Domain.Entities;

public class Course
{
    private readonly List<Module> _modules = new();
    private readonly List<Quiz> _quizzes = new();

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Category { get; private set; } = "Tecnologia";
    public Guid InstructorId { get; private set; }
    public bool IsPublished { get; private set; }
    public int WorkloadHours { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    public IReadOnlyList<Module> Modules => _modules.AsReadOnly();
    public IReadOnlyList<Quiz> Quizzes => _quizzes.AsReadOnly();

    private Course() { }

    public Course(string title, string description, string category, Guid instructorId, int workloadHours, bool isPublished = true)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Título do curso é obrigatório.");
        if (title.Trim().Length > 200)
            throw new DomainException("Título do curso deve ter no máximo 200 caracteres.");
        if (instructorId == Guid.Empty)
            throw new DomainException("Identificador do instrutor é obrigatório.");

        Title = title.Trim();
        Description = (description ?? string.Empty).Trim();
        Category = string.IsNullOrWhiteSpace(category) ? "Geral" : category.Trim();
        InstructorId = instructorId;
        WorkloadHours = Math.Max(1, workloadHours);
        IsPublished = isPublished;
    }

    public void Update(string title, string description, string category, int workloadHours, bool isPublished)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Título do curso é obrigatório.");
        if (title.Trim().Length > 200)
            throw new DomainException("Título do curso deve ter no máximo 200 caracteres.");
        if (workloadHours <= 0)
            throw new DomainException("A carga horária do curso deve ser maior que zero.");

        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? Description : description.Trim();
        Category = string.IsNullOrWhiteSpace(category) ? Category : category.Trim();
        WorkloadHours = workloadHours;
        IsPublished = isPublished;
    }

    public Module AddModule(string title, int orderIndex)
    {
        var module = new Module(Id, title, orderIndex);
        _modules.Add(module);
        return module;
    }

    public Quiz AddQuiz(string title, decimal passingScore = 70m)
    {
        var quiz = new Quiz(Id, title, passingScore);
        _quizzes.Add(quiz);
        return quiz;
    }

    public bool ContainsLesson(Guid lessonId) =>
        lessonId != Guid.Empty && _modules.SelectMany(m => m.Lessons).Any(l => l.Id == lessonId);

    public IReadOnlySet<Guid> GetValidLessonIds() =>
        _modules.SelectMany(m => m.Lessons).Select(l => l.Id).ToHashSet();

    public int TotalLessons => _modules.Sum(m => m.Lessons.Count);
}
