using EduFlow.Domain.Exceptions;

namespace EduFlow.Domain.Entities;

public class Quiz
{
    private readonly List<QuizQuestion> _questions = new();

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid CourseId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public decimal PassingScore { get; private set; } = 70m;
    public IReadOnlyList<QuizQuestion> Questions => _questions.AsReadOnly();

    private Quiz() { }

    public Quiz(Guid courseId, string title, decimal passingScore = 70m)
    {
        if (courseId == Guid.Empty)
            throw new DomainException("Identificador do curso é obrigatório.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Título da avaliação é obrigatório.");
        if (title.Trim().Length > 200)
            throw new DomainException("Título da avaliação deve ter no máximo 200 caracteres.");

        CourseId = courseId;
        Title = title.Trim();
        PassingScore = Math.Clamp(passingScore, 1m, 100m);
    }

    public QuizQuestion AddQuestion(string statement, IEnumerable<string> options, int correctOptionIndex, decimal weight = 1m)
    {
        var question = new QuizQuestion(Id, statement, options.ToList(), correctOptionIndex, weight);
        _questions.Add(question);
        return question;
    }

    public (decimal Score, bool Passed, int CorrectCount) Evaluate(IReadOnlyList<int> selectedOptionIndices)
    {
        if (selectedOptionIndices is null)
            throw new DomainException("As respostas selecionadas são obrigatórias.");
        if (_questions.Count == 0)
            return (0m, false, 0);

        int correctCount = 0;
        decimal totalWeight = _questions.Sum(q => q.Weight);
        decimal earnedWeight = 0m;

        for (int i = 0; i < _questions.Count; i++)
        {
            if (i < selectedOptionIndices.Count && selectedOptionIndices[i] == _questions[i].CorrectOptionIndex)
            {
                correctCount++;
                earnedWeight += _questions[i].Weight;
            }
        }

        var score = totalWeight > 0 ? Math.Round((earnedWeight / totalWeight) * 100m, 2) : 0m;
        return (score, score >= PassingScore, correctCount);
    }
}
