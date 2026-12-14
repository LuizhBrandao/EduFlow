using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using EduFlow.Domain.Exceptions;

namespace EduFlow.Tests.Unit.Domain;

public sealed class CourseEnrollmentQuizDomainTests
{
    [Fact(DisplayName = "Dado curso com módulos, aulas e avaliações, quando gerenciar pela Raiz de Agregado, então mantém invariantes e calcula TotalLessons")]
    public void Course_AggregateRoot_ShouldManageModulesLessonsAndQuizzes()
    {
        // Arrange
        var instructorId = Guid.NewGuid();
        var course = new Course("  Arquitetura .NET  ", "  Curso completo ", "", instructorId, workloadHours: 0);

        // Act
        var mod1 = course.AddModule("  Módulo 1 ", 1);
        var l1 = mod1.AddLesson("  Aula 1 ", "## Conteúdo 1", 1, durationMinutes: -5, videoUrl: "https://videos.eduflow.edu.br/aula1");
        var l2 = mod1.AddLesson("  Aula 2 ", "## Conteúdo 2", 2, durationMinutes: 25);
        var quiz = course.AddQuiz("Avaliação Final", 80m);
        quiz.AddQuestion("Pergunta 1?", ["Opção A", "Opção B"], 1, 2m);

        course.Update("Arquitetura .NET 10", "Descrição atualizada", "Engenharia", 40, isPublished: false);

        // Assert
        Assert.Equal("Arquitetura .NET 10", course.Title);
        Assert.Equal("Engenharia", course.Category);
        Assert.Equal(40, course.WorkloadHours);
        Assert.False(course.IsPublished);
        Assert.Equal(2, course.TotalLessons);
        Assert.Equal(1, l1.DurationMinutes);
        Assert.Equal("https://videos.eduflow.edu.br/aula1", l1.VideoUrl);
        Assert.True(course.ContainsLesson(l1.Id));
        Assert.True(course.ContainsLesson(l2.Id));
        Assert.False(course.ContainsLesson(Guid.NewGuid()));
        Assert.Single(course.Quizzes);
    }

    [Fact(DisplayName = "Dado entradas inválidas em Course, Module, Lesson e AuditLog, quando construir ou atualizar, então lança DomainException")]
    public void CourseModuleLessonAuditLog_InvalidInvariants_ShouldThrowDomainException()
    {
        var validId = Guid.NewGuid();
        var course = new Course("Curso Base", "Desc", "Cat", validId, 10);

        Assert.Throws<DomainException>(() => new Course("", "Desc", "Cat", validId, 10));
        Assert.Throws<DomainException>(() => new Course(new string('X', 201), "Desc", "Cat", validId, 10));
        Assert.Throws<DomainException>(() => new Course("Curso", "Desc", "Cat", Guid.Empty, 10));
        Assert.Throws<DomainException>(() => course.Update("", "Desc", "Cat", 10, true));
        Assert.Throws<DomainException>(() => course.Update("Curso", "Desc", "Cat", 0, true));

        Assert.Throws<DomainException>(() => new Module(Guid.Empty, "Mod", 1));
        Assert.Throws<DomainException>(() => new Module(validId, "   ", 1));
        Assert.Throws<DomainException>(() => new Module(validId, "Mod", -1));

        Assert.Throws<DomainException>(() => new Lesson(Guid.Empty, "Aula", "MD", 1, 10));
        Assert.Throws<DomainException>(() => new Lesson(validId, "", "MD", 1, 10));
        Assert.Throws<DomainException>(() => new Lesson(validId, "Aula", "", 1, 10));
        Assert.Throws<DomainException>(() => new Lesson(validId, "Aula", "MD", -1, 10));
        Assert.Throws<DomainException>(() => new Lesson(validId, "Aula", "MD", 1, 10, "javascript:alert(1)"));
        Assert.Throws<DomainException>(() => new Lesson(validId, "Aula", "MD", 1, 10, "http://insecure.local/v.mp4"));

        Assert.Throws<DomainException>(() => new AuditLog(validId, "", "User", "1", "{}", "127.0.0.1"));
        Assert.Throws<DomainException>(() => new AuditLog(validId, "LOGIN", "", "1", "{}", "127.0.0.1"));
    }

    [Fact(DisplayName = "Dado matrícula ativa, quando concluir aulas válidas, então calcula progresso exato, impede fraude com aula externa e emite certificado apenas após 100%")]
    public void Enrollment_CompleteLessonsAndCertificate_ShouldEnforceAllInvariants()
    {
        // Arrange
        var courseId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var l1 = Guid.NewGuid();
        var l2 = Guid.NewGuid();
        var l3 = Guid.NewGuid();
        var validSet = new HashSet<Guid> { l1, l2, l3 };
        var enrollment = new Enrollment(courseId, studentId);

        // Act & Assert — Não permite emitir certificado antes de concluir
        Assert.Throws<DomainException>(() => enrollment.IssueCertificate("EDF-2026-000001"));
        // Rejeita aula que não pertence ao curso
        Assert.Throws<DomainException>(() => enrollment.CompleteLesson(Guid.NewGuid(), 3, validSet));

        Assert.False(enrollment.CompleteLesson(l1, 3, validSet));
        Assert.Equal(33.33m, enrollment.ProgressPercent);

        // Idempotência ao repetir a mesma aula
        Assert.False(enrollment.CompleteLesson(l1, 3, validSet));
        Assert.Equal(33.33m, enrollment.ProgressPercent);

        Assert.False(enrollment.CompleteLesson(l2, 3, validSet));
        Assert.Equal(66.67m, enrollment.ProgressPercent);

        // Conclusão de 100%
        Assert.True(enrollment.CompleteLesson(l3, 3, validSet));
        Assert.Equal(100m, enrollment.ProgressPercent);
        Assert.Equal(EnrollmentStatus.Completed, enrollment.Status);
        Assert.NotNull(enrollment.CompletedAt);

        // Repetição após concluído retorna false para newlyCompleted
        Assert.False(enrollment.CompleteLesson(l3, 3, validSet));

        // Emissão idempotente de certificado
        Assert.Throws<DomainException>(() => enrollment.IssueCertificate("  "));
        enrollment.IssueCertificate("EDF-2026-ABCDEF");
        enrollment.IssueCertificate("EDF-2026-OUTRO");
        Assert.Equal("EDF-2026-ABCDEF", enrollment.CertificateCode);

        // Matrícula concluída não pode ser cancelada
        Assert.Throws<DomainException>(() => enrollment.Cancel());
    }

    [Fact(DisplayName = "Dado matrícula cancelada ou curso sem aulas, quando concluir aula, então bloqueia cancelada e retorna false para curso vazio")]
    public void Enrollment_CancelledOrZeroLessons_ShouldHandleGracefully()
    {
        Assert.Throws<DomainException>(() => new Enrollment(Guid.Empty, Guid.NewGuid()));
        Assert.Throws<DomainException>(() => new Enrollment(Guid.NewGuid(), Guid.Empty));

        var emptyCourseEnrollment = new Enrollment(Guid.NewGuid(), Guid.NewGuid());
        Assert.False(emptyCourseEnrollment.CompleteLesson(Guid.NewGuid(), 0));

        emptyCourseEnrollment.Cancel();
        Assert.Equal(EnrollmentStatus.Cancelled, emptyCourseEnrollment.Status);
        Assert.Throws<DomainException>(() => emptyCourseEnrollment.CompleteLesson(Guid.NewGuid(), 2));
        Assert.Throws<DomainException>(() => emptyCourseEnrollment.CompleteLesson(Guid.Empty, 2));
    }

    [Fact(DisplayName = "Dado avaliação com questões ponderadas, quando avaliar tentativas, então calcula nota exata e valida invariantes de QuizQuestion e QuizAttempt")]
    public void Quiz_EvaluateWeightedQuestionsAndValidateInvariants_ShouldWorkAccurately()
    {
        // Arrange
        var courseId = Guid.NewGuid();
        var emptyQuiz = new Quiz(courseId, "Quiz Vazio", 150m);
        Assert.Equal(100m, emptyQuiz.PassingScore);
        Assert.Equal((0m, false, 0), emptyQuiz.Evaluate([0]));

        var quiz = new Quiz(courseId, "Avaliação Ponderada", 75m);
        quiz.AddQuestion("Q1 (peso 1)", ["Errada", "Certa"], 1, weight: 1m);
        quiz.AddQuestion("Q2 (peso 3)", ["Certa", "Errada", "Outra"], 0, weight: 3m);

        // Act
        var onlyQ2Right = quiz.Evaluate([0, 0]); // Acertou apenas Q2 (peso 3 de 4 = 75%)
        var onlyQ1Right = quiz.Evaluate([1]);    // Menos respostas enviadas: acertou apenas Q1 (25%)

        // Assert
        Assert.Equal(75m, onlyQ2Right.Score);
        Assert.True(onlyQ2Right.Passed);
        Assert.Equal(1, onlyQ2Right.CorrectCount);

        Assert.Equal(25m, onlyQ1Right.Score);
        Assert.False(onlyQ1Right.Passed);

        // Invariantes negativas
        Assert.Throws<DomainException>(() => new Quiz(Guid.Empty, "Quiz"));
        Assert.Throws<DomainException>(() => new Quiz(courseId, "   "));
        Assert.Throws<DomainException>(() => quiz.Evaluate(null!));
        Assert.Throws<DomainException>(() => new QuizQuestion(Guid.Empty, "Enunciado", ["A", "B"], 0));
        Assert.Throws<DomainException>(() => new QuizQuestion(quiz.Id, "", ["A", "B"], 0));
        Assert.Throws<DomainException>(() => new QuizQuestion(quiz.Id, "Enunciado", ["ApenasUma"], 0));
        Assert.Throws<DomainException>(() => new QuizQuestion(quiz.Id, "Enunciado", ["A", "  "], 0));
        Assert.Throws<DomainException>(() => new QuizQuestion(quiz.Id, "Enunciado", ["A", "B"], 2));
        Assert.Throws<DomainException>(() => new QuizQuestion(quiz.Id, "Enunciado", ["A", "B"], -1));
        Assert.Throws<DomainException>(() => new QuizAttempt(Guid.Empty, Guid.NewGuid(), 80m, true));
        Assert.Throws<DomainException>(() => new QuizAttempt(quiz.Id, Guid.Empty, 80m, true));
        Assert.Throws<DomainException>(() => new QuizAttempt(quiz.Id, Guid.NewGuid(), 105m, true));
    }
}
