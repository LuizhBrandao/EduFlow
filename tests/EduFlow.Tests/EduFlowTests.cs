using EduFlow.Application.Plugins;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using EduFlow.Domain.Plugins;
using EduFlow.Infrastructure.Persistence;
using EduFlow.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace EduFlow.Tests;

public class EduFlowTests
{
    private static EduFlowDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<EduFlowDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new EduFlowDbContext(options);
    }

    [Fact]
    public void Quiz_Evaluate_ShouldCalculateScoreAndPass()
    {
        var quiz = new Quiz(Guid.NewGuid(), "Quiz Teste", 70m);
        quiz.Questions.Add(new QuizQuestion(quiz.Id, "Q1", ["A", "B"], 0));
        quiz.Questions.Add(new QuizQuestion(quiz.Id, "Q2", ["A", "B"], 1));

        var (score, passed, correct) = quiz.Evaluate([0, 1]);

        Assert.Equal(100m, score);
        Assert.True(passed);
        Assert.Equal(2, correct);
    }

    [Fact]
    public void Enrollment_CompleteAllLessons_ShouldMarkCompleted()
    {
        var enrollment = new Enrollment(Guid.NewGuid(), Guid.NewGuid());
        var l1 = Guid.NewGuid();
        var l2 = Guid.NewGuid();

        Assert.False(enrollment.CompleteLesson(l1, 2));
        Assert.Equal(50m, enrollment.ProgressPercent);
        Assert.Equal(EnrollmentStatus.Active, enrollment.Status);

        Assert.True(enrollment.CompleteLesson(l2, 2));
        Assert.Equal(100m, enrollment.ProgressPercent);
        Assert.Equal(EnrollmentStatus.Completed, enrollment.Status);
    }

    [Fact]
    public void User_Anonymize_And_DataMasker_ShouldProtectPersonalDataLgpd()
    {
        var user = new User("Maria Silva", "maria@sesisp.org.br", "hash123", UserRole.Student);
        user.Anonymize();

        Assert.False(user.IsActive);
        Assert.NotNull(user.AnonymizedAt);
        Assert.DoesNotContain("Maria", user.FullName);
        Assert.EndsWith("@anonymized.eduflow.local", user.Email);

        var masker = new SensitiveDataMasker();
        Assert.Equal("ma***@sesisp.org.br", masker.MaskEmail("maria@sesisp.org.br"));
        var maskedJson = masker.MaskPayload("{\"password\":\"Sesi@2026\",\"ok\":true}");
        Assert.DoesNotContain("Sesi@2026", maskedJson);
    }

    [Fact]
    public async Task Plugins_GamificationAndCertificate_ShouldExecuteOnCourseCompletion()
    {
        await using var db = CreateInMemoryDb();
        var repo = new EduFlowRepository(db);

        var user = new User("Aluno Teste", "aluno@test.com", "hash", UserRole.Student);
        var courseId = Guid.NewGuid();
        var enrollment = new Enrollment(courseId, user.Id);

        await repo.AddUserAsync(user);
        await repo.AddEnrollmentAsync(enrollment);
        await repo.SaveChangesAsync();

        var dispatcher = new PluginDispatcher([
            new GamificationPlugin(repo),
            new CertificatePlugin(repo)
        ]);

        var results = await dispatcher.DispatchAsync(
            new AvaPluginContext(AvaEventType.CourseCompleted, user.Id, courseId));

        Assert.Equal(2, results.Count);
        Assert.All(results, r => Assert.True(r.Executed));
        Assert.Equal(100, user.Points);
        Assert.Contains("Concluinte EaD", user.Badges);
        Assert.NotNull(enrollment.CertificateCode);
        Assert.StartsWith("EDF-", enrollment.CertificateCode);
    }
}
