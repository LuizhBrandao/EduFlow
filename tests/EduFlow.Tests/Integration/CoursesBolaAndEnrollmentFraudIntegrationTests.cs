using System.Net;
using System.Net.Http.Json;
using EduFlow.Application.DTOs;
using EduFlow.Domain.Enums;
using EduFlow.Tests.Integration.Fixtures;

namespace EduFlow.Tests.Integration;

public sealed class CoursesBolaAndEnrollmentFraudIntegrationTests
{
    [Fact(DisplayName = "Dado Instrutor A e Instrutor B, quando Instrutor B tentar editar, excluir, criar módulo/aula/quiz ou exportar CSV do curso de A, então bloqueia com 403 Forbidden (Anti-BOLA/IDOR)")]
    public async Task Courses_HorizontalIdorBetweenInstructors_ShouldBeBlockedWith403AndDraftHiddenFromPublic()
    {
        // Arrange
        await using var factory = new EduFlowWebApplicationFactory();
        var (admin, _) = await factory.CreateAuthenticatedClientAsync("admin@eduflow.edu.br", "Sesi@2026");
        var (instructorA, _) = await factory.CreateAuthenticatedClientAsync("instrutor@eduflow.edu.br", "Sesi@2026");

        // Cria Instrutor B
        var regB = await admin.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Instrutor Rival B", "instrutor.b@eduflow.edu.br", "Sesi@2026", UserRole.Instructor));
        regB.EnsureSuccessStatusCode();
        var (instructorB, _) = await factory.CreateAuthenticatedClientAsync("instrutor.b@eduflow.edu.br", "Sesi@2026");
        var (student, _) = await factory.CreateAuthenticatedClientAsync("aluno@eduflow.edu.br", "Sesi@2026");
        using var anon = factory.CreateAnonymousClient();

        // Instrutor A cria um curso RASCUNHO (IsPublished = false) com 1 módulo
        var createDraftRes = await instructorA.PostAsJsonAsync("/api/courses",
            new CreateCourseRequest("Curso Secreto em Rascunho", "Conteúdo confidencial em elaboração", "Segurança", 20, IsPublished: false));
        Assert.Equal(HttpStatusCode.Created, createDraftRes.StatusCode);
        var draftCourse = (await createDraftRes.Content.ReadFromJsonAsync<CourseSummaryDto>())!;

        var modRes = await instructorA.PostAsJsonAsync($"/api/courses/{draftCourse.Id}/modules",
            new CreateModuleRequest("Módulo 1", 1));
        Assert.Equal(HttpStatusCode.Created, modRes.StatusCode);
        var mod = (await modRes.Content.ReadFromJsonAsync<ModuleDto>())!;

        // Assert 1: Rascunho NÃO vaza em GET /api/courses/{id} nem permite matrícula para anônimos, alunos ou Instrutor B!
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"/api/courses/{draftCourse.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await student.GetAsync($"/api/courses/{draftCourse.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await instructorB.GetAsync($"/api/courses/{draftCourse.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await student.PostAsJsonAsync("/api/enrollments", new EnrollRequest(draftCourse.Id))).StatusCode);

        // Instrutor A e Admin conseguem acessar o rascunho normalmente
        Assert.Equal(HttpStatusCode.OK, (await instructorA.GetAsync($"/api/courses/{draftCourse.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/courses/{draftCourse.Id}")).StatusCode);

        // Assert 2: Instrutor B tenta alterar, excluir, adicionar módulo/aula/quiz e exportar CSV do curso de A -> 403 Forbidden!
        Assert.Equal(HttpStatusCode.Forbidden, (await instructorB.PutAsJsonAsync($"/api/courses/{draftCourse.Id}",
            new CreateCourseRequest("Sabotado", "Sabotagem", "TI", 10, true))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await instructorB.DeleteAsync($"/api/courses/{draftCourse.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await instructorB.PostAsJsonAsync($"/api/courses/{draftCourse.Id}/modules",
            new CreateModuleRequest("Módulo Invasor", 2))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await instructorB.PostAsJsonAsync($"/api/modules/{mod.Id}/lessons",
            new CreateLessonRequest("Aula Invasora", "Conteúdo invasor", 1, 10))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await instructorB.PostAsJsonAsync($"/api/courses/{draftCourse.Id}/quizzes",
            new CreateQuizRequest("Quiz Invasor", 70m, [new CreateQuizQuestionRequest("Pergunta?", ["A", "B"], 0)]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await instructorB.GetAsync($"/api/reports/courses/{draftCourse.Id}/export-csv")).StatusCode);

        // Assert 3: Sub-recursos em IDs inexistentes retornam 404 NotFound em vez de erro 500 FK
        Assert.Equal(HttpStatusCode.NotFound, (await instructorA.PostAsJsonAsync($"/api/courses/{Guid.NewGuid()}/modules",
            new CreateModuleRequest("Órfão", 1))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await instructorA.PostAsJsonAsync($"/api/modules/{Guid.NewGuid()}/lessons",
            new CreateLessonRequest("Aula Órfã", "Conteúdo válido", 1, 15))).StatusCode);
    }

    [Fact(DisplayName = "Dado curso publicado, quando visitante não matriculado consultar GET /api/courses/{id}, então vê apenas ementa pública sem ContentMarkdown nem questões de Quiz")]
    public async Task Courses_PublicSyllabusProtection_ShouldHideLessonMarkdownAndQuizQuestionsUntilEnrolled()
    {
        // Arrange
        await using var factory = new EduFlowWebApplicationFactory();
        using var anon = factory.CreateAnonymousClient();
        var (freshStudent, _) = await factory.RegisterAndCreateStudentClientAsync("Visitante Novo");

        var catalog = (await anon.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses"))!;
        var targetCourse = catalog.First();

        // Act 1: Consulta anônima e de aluno não matriculado
        var anonDetail = (await anon.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{targetCourse.Id}"))!;
        var unenrolledDetail = (await freshStudent.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{targetCourse.Id}"))!;

        // Assert 1: Ementa visível (títulos), mas conteúdo restrito oculto!
        Assert.False(anonDetail.HasFullContentAccess);
        Assert.All(anonDetail.Modules.SelectMany(m => m.Lessons), l => Assert.Null(l.ContentMarkdown));
        Assert.All(anonDetail.Quizzes, q => Assert.Empty(q.Questions));
        Assert.False(unenrolledDetail.HasFullContentAccess);

        // Aluno não matriculado também não pode listar nem submeter o quiz diretamente -> 403 Forbidden
        var quizId = anonDetail.Quizzes.First().Id;
        Assert.Equal(HttpStatusCode.Forbidden, (await freshStudent.GetAsync($"/api/courses/{targetCourse.Id}/quizzes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await freshStudent.PostAsJsonAsync($"/api/quizzes/{quizId}/attempts",
            new SubmitQuizRequest([0, 1]))).StatusCode);

        // Act 2: Após matricular, conteúdo completo é liberado
        var enrollRes = await freshStudent.PostAsJsonAsync("/api/enrollments", new EnrollRequest(targetCourse.Id));
        Assert.Equal(HttpStatusCode.Created, enrollRes.StatusCode);
        // Matrícula repetida é idempotente (200 OK)
        var repeatEnrollRes = await freshStudent.PostAsJsonAsync("/api/enrollments", new EnrollRequest(targetCourse.Id));
        Assert.Equal(HttpStatusCode.OK, repeatEnrollRes.StatusCode);

        var enrolledDetail = (await freshStudent.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{targetCourse.Id}"))!;
        Assert.True(enrolledDetail.HasFullContentAccess);
        Assert.All(enrolledDetail.Modules.SelectMany(m => m.Lessons), l => Assert.False(string.IsNullOrWhiteSpace(l.ContentMarkdown)));
        Assert.All(enrolledDetail.Quizzes, q => Assert.NotEmpty(q.Questions));
    }

    [Fact(DisplayName = "Dado tentativa de fraude com lessonId aleatório e farm repetido de Quiz, quando aluno tentar burlar gamificação/certificação, então bloqueia lessonId inválido (404) e pontua Quiz apenas na 1ª aprovação")]
    public async Task AntiFraud_FakeLessonIdAndQuizPointFarming_ShouldBeCompletelyBlocked()
    {
        // Arrange
        await using var factory = new EduFlowWebApplicationFactory();
        var (student, _) = await factory.RegisterAndCreateStudentClientAsync("Aluno AntiFraude");

        var courses = (await student.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses"))!;
        var course = courses.First(c => c.Title.Contains("APIs RESTful")); // 2 aulas, 1 quiz (1 pergunta, resposta correta índice 1)

        var enrollRes = await student.PostAsJsonAsync("/api/enrollments", new EnrollRequest(course.Id));
        var enrollment = (await enrollRes.Content.ReadFromJsonAsync<EnrollmentDto>())!;
        var detail = (await student.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{course.Id}"))!;

        // Act 1: Tentativa de concluir aula inventada (Guid.NewGuid()) -> DEVE retornar 404 NotFound!
        var fakeLessonRes = await student.PostAsync($"/api/enrollments/{enrollment.Id}/lessons/{Guid.NewGuid()}/complete", null);
        Assert.Equal(HttpStatusCode.NotFound, fakeLessonRes.StatusCode);

        // Act 2: Tentativa de concluir aula de OUTRO curso -> DEVE retornar 404 NotFound!
        var otherCourse = courses.First(c => c.Id != course.Id);
        await student.PostAsJsonAsync("/api/enrollments", new EnrollRequest(otherCourse.Id));
        var otherDetail = (await student.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{otherCourse.Id}"))!;
        var otherLessonId = otherDetail.Modules.First().Lessons.First().Id;
        var crossLessonRes = await student.PostAsync($"/api/enrollments/{enrollment.Id}/lessons/{otherLessonId}/complete", null);
        Assert.Equal(HttpStatusCode.NotFound, crossLessonRes.StatusCode);

        // Act 3: Submeter o mesmo Quiz aprovado 3 vezes seguidas -> só ganha +50 pts na 1ª aprovação!
        var quizId = detail.Quizzes.First().Id;
        var attempt1 = await (await student.PostAsJsonAsync($"/api/quizzes/{quizId}/attempts", new SubmitQuizRequest([1])))
            .Content.ReadFromJsonAsync<QuizAttemptResultDto>();
        var attempt2 = await (await student.PostAsJsonAsync($"/api/quizzes/{quizId}/attempts", new SubmitQuizRequest([1])))
            .Content.ReadFromJsonAsync<QuizAttemptResultDto>();
        var attempt3 = await (await student.PostAsJsonAsync($"/api/quizzes/{quizId}/attempts", new SubmitQuizRequest([1])))
            .Content.ReadFromJsonAsync<QuizAttemptResultDto>();

        // Assert 3
        Assert.NotNull(attempt1);
        Assert.True(attempt1.Passed);
        Assert.Single(attempt1.PluginExecutions);

        Assert.NotNull(attempt2);
        Assert.True(attempt2.Passed);
        Assert.Empty(attempt2.PluginExecutions); // Zero farm!

        Assert.NotNull(attempt3);
        Assert.Empty(attempt3.PluginExecutions);

        var profile = (await student.GetFromJsonAsync<UserProfileResponse>("/api/auth/me"))!;
        Assert.Equal(50, profile.Points);
    }

    [Fact(DisplayName = "Dado Instrutor dono do curso, quando editar e depois excluir o curso, então persiste alterações, invalida cache e remove em cascata")]
    public async Task Courses_AuthorLifecycle_CreateAddContentUpdateAndDelete_ShouldInvalidateCacheAndCascade()
    {
        // Arrange
        await using var factory = new EduFlowWebApplicationFactory();
        var (instructor, _) = await factory.CreateAuthenticatedClientAsync("instrutor@eduflow.edu.br", "Sesi@2026");

        // Act: Criar -> Adicionar Módulo/Aula/Quiz -> Editar -> Excluir
        var createRes = await instructor.PostAsJsonAsync("/api/courses",
            new CreateCourseRequest("Curso Temporário", "Descrição inicial do curso", "DevOps", 12, true));
        var created = (await createRes.Content.ReadFromJsonAsync<CourseSummaryDto>())!;

        var modRes = await instructor.PostAsJsonAsync($"/api/courses/{created.Id}/modules",
            new CreateModuleRequest("Módulo Único", 1));
        var mod = (await modRes.Content.ReadFromJsonAsync<ModuleDto>())!;

        var lessonRes = await instructor.PostAsJsonAsync($"/api/modules/{mod.Id}/lessons",
            new CreateLessonRequest("Aula Docker", "## Containers Seguros", 1, 20, "https://eduflow.edu.br/video"));
        Assert.Equal(HttpStatusCode.Created, lessonRes.StatusCode);

        var quizRes = await instructor.PostAsJsonAsync($"/api/courses/{created.Id}/quizzes",
            new CreateQuizRequest("Quiz Docker", 70m, [new CreateQuizQuestionRequest("USER root é seguro?", ["Não", "Sim"], 0)]));
        Assert.Equal(HttpStatusCode.Created, quizRes.StatusCode);

        var updateRes = await instructor.PutAsJsonAsync($"/api/courses/{created.Id}",
            new CreateCourseRequest("Curso Docker Atualizado", "Descrição revisada", "Cloud & SRE", 18, true));
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var updated = (await updateRes.Content.ReadFromJsonAsync<CourseSummaryDto>())!;
        Assert.Equal("Curso Docker Atualizado", updated.Title);
        Assert.Equal(1, updated.LessonsCount);
        Assert.Equal(1, updated.QuizzesCount);

        var deleteRes = await instructor.DeleteAsync($"/api/courses/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        var getAfterDelete = await instructor.GetAsync($"/api/courses/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDelete.StatusCode);
    }
}
