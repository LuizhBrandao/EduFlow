using System.Net;
using System.Net.Http.Json;
using System.Text;
using EduFlow.Application.DTOs;
using EduFlow.Domain.ValueObjects;
using EduFlow.Tests.Integration.Fixtures;

namespace EduFlow.Tests.Bdd;

public sealed class CriticalJourneysBddAcceptanceTests
{
    [Fact(DisplayName = "BDD Cenário 1: Dado aluna recém-cadastrada, quando concluir 100% das aulas e gabaritar avaliação, então recebe certificado digital EDF-, 170 pontos e 2 badges")]
    public async Task BddJourney1_StudentFullCertificationAndGamificationFlow_ShouldSucceedEndToEnd()
    {
        // Dado (Arrange)
        await using var factory = new EduFlowWebApplicationFactory();
        var (studentClient, auth) = await factory.RegisterAndCreateStudentClientAsync("Mariana Costa", "mariana.costa@eduflow.edu.br", "Sesi@2026");
        Assert.Equal(0, auth.Points);

        var catalog = (await studentClient.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses"))!;
        var course = catalog.First(c => c.Title.Contains("Desenvolvimento Web Responsivo")); // 2 aulas, 1 quiz com 2 questões [0, 1]

        // Quando (Act) — Matrícula + Conclusão das 2 aulas + Repetição idempotente + Submissão 100% do Quiz
        var enrollRes = await studentClient.PostAsJsonAsync("/api/enrollments", new EnrollRequest(course.Id));
        Assert.Equal(HttpStatusCode.Created, enrollRes.StatusCode);
        var enrollment = (await enrollRes.Content.ReadFromJsonAsync<EnrollmentDto>())!;

        var detail = (await studentClient.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{course.Id}"))!;
        var lessons = detail.Modules.SelectMany(m => m.Lessons).ToList();
        Assert.Equal(2, lessons.Count);

        var step1 = await (await studentClient.PostAsync($"/api/enrollments/{enrollment.Id}/lessons/{lessons[0].Id}/complete", null))
            .Content.ReadFromJsonAsync<CompleteLessonResponseDto>();
        Assert.NotNull(step1);
        Assert.Equal(50m, step1.ProgressPercent);
        Assert.Equal("Active", step1.Status);
        Assert.Null(step1.CertificateCode);

        // Repetir a aula 1 não deve duplicar pontos
        var repeatStep1 = await (await studentClient.PostAsync($"/api/enrollments/{enrollment.Id}/lessons/{lessons[0].Id}/complete", null))
            .Content.ReadFromJsonAsync<CompleteLessonResponseDto>();
        Assert.Empty(repeatStep1!.PluginExecutions);

        var step2 = await (await studentClient.PostAsync($"/api/enrollments/{enrollment.Id}/lessons/{lessons[1].Id}/complete", null))
            .Content.ReadFromJsonAsync<CompleteLessonResponseDto>();

        var quiz = detail.Quizzes.Single();
        var quizAttempt = await (await studentClient.PostAsJsonAsync($"/api/quizzes/{quiz.Id}/attempts", new SubmitQuizRequest([0, 1])))
            .Content.ReadFromJsonAsync<QuizAttemptResultDto>();

        // Então (Assert)
        Assert.NotNull(step2);
        Assert.Equal(100m, step2.ProgressPercent);
        Assert.Equal("Completed", step2.Status);
        Assert.NotNull(step2.CertificateCode);
        Assert.StartsWith("EDF-", step2.CertificateCode);

        Assert.NotNull(quizAttempt);
        Assert.Equal(100m, quizAttempt.Score);
        Assert.True(quizAttempt.Passed);

        var profile = (await studentClient.GetFromJsonAsync<UserProfileResponse>("/api/auth/me"))!;
        Assert.Equal(170, profile.Points); // 10 (aula 1) + 10 (aula 2) + 100 (conclusão curso) + 50 (quiz aprovado)
        Assert.Contains("Concluinte EaD", profile.Badges);
        Assert.Contains("Quiz Master", profile.Badges);

        // Valida reflexo nos relatórios, CSV com e-mail mascarado e Backup JSON do Admin
        var (adminClient, _) = await factory.CreateAuthenticatedClientAsync("admin@eduflow.edu.br", "Sesi@2026");
        var overview = (await adminClient.GetFromJsonAsync<ReportOverviewDto>("/api/reports/overview"))!;
        Assert.True(overview.CompletedEnrollments >= 1);
        Assert.Equal(100m, overview.AverageQuizScore);

        var csvRes = await adminClient.GetAsync($"/api/reports/courses/{course.Id}/export-csv");
        Assert.Equal(HttpStatusCode.OK, csvRes.StatusCode);
        var csvContent = Encoding.UTF8.GetString(await csvRes.Content.ReadAsByteArrayAsync());
        Assert.Contains("Mariana Costa", csvContent);
        Assert.Contains("ma***@eduflow.edu.br", csvContent);
        Assert.DoesNotContain("mariana.costa@eduflow.edu.br", csvContent);
        Assert.Contains(step2.CertificateCode, csvContent);

        var backupRes = await adminClient.GetAsync("/api/admin/backup/export-json?anonymizePii=true");
        Assert.Equal(HttpStatusCode.OK, backupRes.StatusCode);
        var backupText = await backupRes.Content.ReadAsStringAsync();
        Assert.DoesNotContain("mariana.costa@eduflow.edu.br", backupText);
        Assert.DoesNotContain("PasswordHash", backupText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact(DisplayName = "BDD Cenário 2: Dado titular autenticado, quando retificar dados, exportar portabilidade e anonimizar conta, então revoga JWT imediatamente, grava trilha LGPD e protege último Admin")]
    public async Task BddJourney2_LgpdRectificationPortabilityImmediateJwtRevocationAndLastAdminLockoutProtection()
    {
        // Dado (Arrange)
        await using var factory = new EduFlowWebApplicationFactory();
        var (studentClient, _) = await factory.RegisterAndCreateStudentClientAsync("Rafael Souza", "rafael.souza@eduflow.edu.br", "Sesi@2026");
        var (adminClient, _) = await factory.CreateAuthenticatedClientAsync("admin@eduflow.edu.br", "Sesi@2026");

        var catalog = (await studentClient.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses"))!;
        await studentClient.PostAsJsonAsync("/api/enrollments", new EnrollRequest(catalog[0].Id));

        // Quando 1: Retificação cadastral (Art. 18, III LGPD)
        var rectifyRes = await studentClient.PutAsJsonAsync("/api/lgpd/my-data",
            new UpdateMyDataRequest("Rafael Souza Neto", "rafael.neto@eduflow.edu.br"));
        Assert.Equal(HttpStatusCode.OK, rectifyRes.StatusCode);

        // Quando 2: Portabilidade de dados pessoais (Art. 18, II e V LGPD)
        var exportData = (await studentClient.GetFromJsonAsync<LgpdPersonalDataExportDto>("/api/lgpd/my-data/export"))!;
        Assert.Equal("Rafael Souza Neto", exportData.Profile.FullName);
        Assert.Equal("rafael.neto@eduflow.edu.br", exportData.Profile.Email);
        Assert.Contains("dpo@eduflow.edu.br", exportData.DpoContact);
        Assert.Single(exportData.Enrollments);
        Assert.False(string.IsNullOrWhiteSpace(exportData.Enrollments[0].CourseTitle));

        // Quando 3: Anonimização definitiva (Art. 18, VI LGPD)
        var anonRes = await studentClient.PostAsync("/api/lgpd/my-data/anonymize", null);
        Assert.Equal(HttpStatusCode.OK, anonRes.StatusCode);

        // Então 1: O MESMO token JWT ainda dentro do prazo de expiração é IMEDIATAMENTE rejeitado (401 Unauthorized)!
        var meAfterAnonymize = await studentClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfterAnonymize.StatusCode);

        var enrollAfterAnonymize = await studentClient.PostAsJsonAsync("/api/enrollments", new EnrollRequest(catalog[1].Id));
        Assert.Equal(HttpStatusCode.Unauthorized, enrollAfterAnonymize.StatusCode);

        // Novo login com e-mail antigo também é bloqueado com 401
        using var anonHttp = factory.CreateAnonymousClient();
        var reloginRes = await anonHttp.PostAsJsonAsync("/api/auth/login", new LoginRequest("rafael.neto@eduflow.edu.br", "Sesi@2026"));
        Assert.Equal(HttpStatusCode.Unauthorized, reloginRes.StatusCode);

        // Então 2: Proteção anti-lockout impede que o único Admin ativo anonimize a própria conta (409 Conflict)
        var lastAdminAnonRes = await adminClient.PostAsync("/api/lgpd/my-data/anonymize", null);
        Assert.Equal(HttpStatusCode.Conflict, lastAdminAnonRes.StatusCode);

        // Então 3: Auditoria LGPD registrou todas as operações sensíveis sem expor senhas ou e-mails completos
        var logs = (await adminClient.GetFromJsonAsync<List<AuditLogDto>>("/api/lgpd/audit-logs?take=50"))!;
        Assert.Contains(logs, l => l.Action == AuditActions.LgpdDataRectification);
        Assert.Contains(logs, l => l.Action == AuditActions.LgpdDataExport);
        Assert.Contains(logs, l => l.Action == AuditActions.LgpdAnonymize);
        Assert.All(logs, l => Assert.DoesNotContain("Sesi@2026", l.MaskedPayload));
        Assert.All(logs, l => Assert.DoesNotContain("rafael.neto@eduflow.edu.br", l.MaskedPayload));
    }
}
