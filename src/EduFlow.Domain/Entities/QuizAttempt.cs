using EduFlow.Domain.Exceptions;

namespace EduFlow.Domain.Entities;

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
        if (quizId == Guid.Empty)
            throw new DomainException("Identificador da avaliação é obrigatório.");
        if (studentId == Guid.Empty)
            throw new DomainException("Identificador do aluno é obrigatório.");
        if (score is < 0m or > 100m)
            throw new DomainException("A nota da tentativa deve estar entre 0 e 100.");

        QuizId = quizId;
        StudentId = studentId;
        Score = score;
        Passed = passed;
    }
}
