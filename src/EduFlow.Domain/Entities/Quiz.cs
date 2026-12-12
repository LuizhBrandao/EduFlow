namespace EduFlow.Domain.Entities;

public class Quiz
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid CourseId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public decimal PassingScore { get; private set; } = 70m;
    public List<QuizQuestion> Questions { get; private set; } = new();

    private Quiz() { }

    public Quiz(Guid courseId, string title, decimal passingScore = 70m)
    {
        CourseId = courseId;
        Title = title.Trim();
        PassingScore = Math.Clamp(passingScore, 1m, 100m);
    }

    public (decimal Score, bool Passed, int CorrectCount) Evaluate(IReadOnlyList<int> selectedOptionIndices)
    {
        if (Questions.Count == 0) return (0m, false, 0);

        int correctCount = 0;
        decimal totalWeight = Questions.Sum(q => q.Weight);
        decimal earnedWeight = 0m;

        for (int i = 0; i < Questions.Count; i++)
        {
            if (i < selectedOptionIndices.Count && selectedOptionIndices[i] == Questions[i].CorrectOptionIndex)
            {
                correctCount++;
                earnedWeight += Questions[i].Weight;
            }
        }

        var score = totalWeight > 0 ? Math.Round((earnedWeight / totalWeight) * 100m, 2) : 0m;
        return (score, score >= PassingScore, correctCount);
    }
}

public class QuizQuestion
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid QuizId { get; private set; }
    public string Statement { get; private set; } = string.Empty;
    public List<string> Options { get; private set; } = new();
    public int CorrectOptionIndex { get; private set; }
    public decimal Weight { get; private set; } = 1m;

    private QuizQuestion() { }

    public QuizQuestion(Guid quizId, string statement, List<string> options, int correctOptionIndex, decimal weight = 1m)
    {
        QuizId = quizId;
        Statement = statement.Trim();
        Options = options;
        CorrectOptionIndex = correctOptionIndex;
        Weight = Math.Max(0.1m, weight);
    }
}

public class QuizAttempt
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid QuizId { get; private set; }
    public Guid StudentId { get; private set; }
    public decimal Score { get; private set; }
    public bool Passed { get; private set; }
    public DateTime SubmittedAt { get; private set; } = DateTime.UtcNow;

    private QuizAttempt() { }

    public QuizAttempt(Guid quizId, Guid studentId, decimal score, bool passed)
    {
        QuizId = quizId;
        StudentId = studentId;
        Score = score;
        Passed = passed;
    }
}
