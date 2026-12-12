namespace EduFlow.Domain.Entities;

public class Course
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Category { get; private set; } = "Tecnologia";
    public Guid InstructorId { get; private set; }
    public bool IsPublished { get; private set; }
    public int WorkloadHours { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    public List<Module> Modules { get; private set; } = new();
    public List<Quiz> Quizzes { get; private set; } = new();

    private Course() { }

    public Course(string title, string description, string category, Guid instructorId, int workloadHours, bool isPublished = true)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Título do curso é obrigatório.");
        Title = title.Trim();
        Description = description.Trim();
        Category = string.IsNullOrWhiteSpace(category) ? "Geral" : category.Trim();
        InstructorId = instructorId;
        WorkloadHours = Math.Max(1, workloadHours);
        IsPublished = isPublished;
    }

    public void Update(string title, string description, string category, int workloadHours, bool isPublished)
    {
        if (!string.IsNullOrWhiteSpace(title)) Title = title.Trim();
        if (!string.IsNullOrWhiteSpace(description)) Description = description.Trim();
        if (!string.IsNullOrWhiteSpace(category)) Category = category.Trim();
        if (workloadHours > 0) WorkloadHours = workloadHours;
        IsPublished = isPublished;
    }

    public int TotalLessons => Modules.Sum(m => m.Lessons.Count);
}

public class Module
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid CourseId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public int OrderIndex { get; private set; }
    public List<Lesson> Lessons { get; private set; } = new();

    private Module() { }

    public Module(Guid courseId, string title, int orderIndex)
    {
        CourseId = courseId;
        Title = title.Trim();
        OrderIndex = orderIndex;
    }
}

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
        ModuleId = moduleId;
        Title = title.Trim();
        ContentMarkdown = contentMarkdown;
        OrderIndex = orderIndex;
        DurationMinutes = Math.Max(1, durationMinutes);
        VideoUrl = videoUrl;
    }
}
