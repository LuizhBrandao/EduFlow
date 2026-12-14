using EduFlow.Domain.Exceptions;

namespace EduFlow.Domain.Entities;

public class QuizQuestion
{
    private List<string> _options = new();

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid QuizId { get; private set; }
    public string Statement { get; private set; } = string.Empty;
    public IReadOnlyList<string> Options => _options.AsReadOnly();
    public int CorrectOptionIndex { get; private set; }
    public decimal Weight { get; private set; } = 1m;

    private QuizQuestion() { }

    public QuizQuestion(Guid quizId, string statement, List<string> options, int correctOptionIndex, decimal weight = 1m)
    {
        if (quizId == Guid.Empty)
            throw new DomainException("Identificador da avaliação é obrigatório.");
        if (string.IsNullOrWhiteSpace(statement))
            throw new DomainException("O enunciado da questão é obrigatório.");
        if (options is null || options.Count < 2)
            throw new DomainException("A questão deve possuir no mínimo 2 alternativas.");
        if (options.Any(string.IsNullOrWhiteSpace))
            throw new DomainException("As alternativas da questão não podem ser vazias.");
        if (correctOptionIndex < 0 || correctOptionIndex >= options.Count)
            throw new DomainException("O índice da alternativa correta está fora do intervalo válido.");

        QuizId = quizId;
        Statement = statement.Trim();
        _options = options.Select(o => o.Trim()).ToList();
        CorrectOptionIndex = correctOptionIndex;
        Weight = Math.Max(0.1m, weight);
    }
}
