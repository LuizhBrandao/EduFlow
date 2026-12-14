using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduFlow.Application.DTOs;
using EduFlow.Domain.Enums;
using EduFlow.Tests.Integration.Fixtures;
using Microsoft.AspNetCore.Mvc;

namespace EduFlow.Tests.Integration;

public sealed class AuthRbacAndSecurityHeadersIntegrationTests
{
    [Fact(DisplayName = "Dado pipeline HTTP, quando consultar HealthChecks, Swagger, ReDoc e API, então emite X-Correlation-ID, Security Headers e ProblemDetails")]
    public async Task Pipeline_HealthChecksHeadersOpenApiAndCorrelationId_ShouldBeCompliant()
    {
        // Arrange
        await using var factory = new EduFlowWebApplicationFactory();
        using var client = factory.CreateAnonymousClient();
        client.DefaultRequestHeaders.Add("X-Correlation-ID", "corr-sesi-2026-xyz");

        // Act
        var liveRes = await client.GetAsync("/health/live");
        var readyRes = await client.GetAsync("/health/ready");
        var legacyHealthRes = await client.GetAsync("/health");
        var swaggerJsonRes = await client.GetAsync("/swagger/v1/swagger.json");
        var redocRes = await client.GetAsync("/redoc/index.html");
        var indexHtmlRes = await client.GetAsync("/");

        // Assert
        Assert.Equal(HttpStatusCode.OK, liveRes.StatusCode);
        Assert.Equal(HttpStatusCode.OK, readyRes.StatusCode);
        Assert.Equal(HttpStatusCode.OK, legacyHealthRes.StatusCode);
        Assert.Equal(HttpStatusCode.OK, swaggerJsonRes.StatusCode);
        Assert.Equal(HttpStatusCode.OK, redocRes.StatusCode);
        Assert.Equal(HttpStatusCode.OK, indexHtmlRes.StatusCode);

        Assert.Equal("corr-sesi-2026-xyz", readyRes.Headers.GetValues("X-Correlation-ID").Single());
        Assert.Equal("nosniff", indexHtmlRes.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", indexHtmlRes.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin-when-cross-origin", indexHtmlRes.Headers.GetValues("Referrer-Policy").Single());
        Assert.True(indexHtmlRes.Headers.Contains("Content-Security-Policy"));
    }

    [Fact(DisplayName = "Dado registro anônimo tentando escalar Role=Admin ou enviando senha fraca, quando registrar, então bloqueia senha fraca (400) e força Role=Student")]
    public async Task Auth_Register_ShouldValidateStrongPasswordPreventPrivilegeEscalationAndAllowAdminRoleCreation()
    {
        // Arrange
        await using var factory = new EduFlowWebApplicationFactory();
        using var anonClient = factory.CreateAnonymousClient();

        // Act 1: Senha fraca -> 400 ValidationProblemDetails
        var weakRes = await anonClient.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Usuário Fraco", "fraco@eduflow.edu.br", "123"));
        Assert.Equal(HttpStatusCode.BadRequest, weakRes.StatusCode);

        // Act 2: Tentativa de escalar privilégio para Admin sendo anônimo -> forçado para Student
        var escalateRes = await anonClient.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Hacker Tentativa", "hacker@eduflow.edu.br", "Forte1234", UserRole.Admin));
        Assert.Equal(HttpStatusCode.Created, escalateRes.StatusCode);
        var escalatedAuth = (await escalateRes.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal("Student", escalatedAuth.Role);

        // Act 3: Duplicidade de e-mail -> 409 Conflict ProblemDetails
        var dupRes = await anonClient.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Duplicado", "HACKER@eduflow.edu.br", "Forte1234"));
        Assert.Equal(HttpStatusCode.Conflict, dupRes.StatusCode);
        var problem = await dupRes.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(409, problem.Status);

        // Act 4: Admin autenticado criando novo Instructor -> permitido (Role = Instructor)
        var (adminClient, _) = await factory.CreateAuthenticatedClientAsync("admin@eduflow.edu.br", "Sesi@2026");
        var createInstrRes = await adminClient.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Prof. Marcos", "marcos.prof@eduflow.edu.br", "Forte1234", UserRole.Instructor));
        Assert.Equal(HttpStatusCode.Created, createInstrRes.StatusCode);
        var instrAuth = (await createInstrRes.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal("Instructor", instrAuth.Role);
    }

    [Fact(DisplayName = "Dado Rate Limiting configurado em /api/auth/login, quando exceder limite de tentativas, então retorna 429 TooManyRequests ProblemDetails")]
    public async Task Auth_RateLimiter_ShouldRejectBurstTrafficWith429ProblemDetails()
    {
        // Arrange
        await using var factory = new EduFlowWebApplicationFactory(authPermitLimit: 2);
        using var client = factory.CreateAnonymousClient();

        // Act
        var r1 = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("naoexiste@eduflow.edu.br", "Errada123"));
        var r2 = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("naoexiste@eduflow.edu.br", "Errada123"));
        var r3 = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("naoexiste@eduflow.edu.br", "Errada123"));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, r1.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, r2.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, r3.StatusCode);
        Assert.Equal("application/problem+json", r3.Content.Headers.ContentType?.MediaType);
    }

    [Fact(DisplayName = "Dado matriz RBAC (Anonymous, Student, Instructor, Admin), quando acessar endpoints restritos, então aplica 401 e 403 rigorosamente")]
    public async Task RbacMatrix_AllProtectedEndpoints_ShouldEnforce401And403()
    {
        // Arrange
        await using var factory = new EduFlowWebApplicationFactory();
        using var anon = factory.CreateAnonymousClient();
        var (student, _) = await factory.CreateAuthenticatedClientAsync("aluno@eduflow.edu.br", "Sesi@2026");
        var (instructor, _) = await factory.CreateAuthenticatedClientAsync("instrutor@eduflow.edu.br", "Sesi@2026");
        var (admin, _) = await factory.CreateAuthenticatedClientAsync("admin@eduflow.edu.br", "Sesi@2026");

        // Anonymous -> 401 em rotas autenticadas
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/enrollments/my")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/reports/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/lgpd/my-data/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/admin/backup/export-json")).StatusCode);

        // Token forjado/malformado -> 401 ProblemDetails
        using var badJwtClient = factory.CreateAnonymousClient();
        badJwtClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "eyJhbGciOiJIUzI1NiJ9.invalido.assinatura");
        Assert.Equal(HttpStatusCode.Unauthorized, (await badJwtClient.GetAsync("/api/auth/me")).StatusCode);

        // Student -> 403 em rotas de Instrutor e Admin
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsJsonAsync("/api/courses",
            new CreateCourseRequest("Curso Proibido", "Descricao valida", "TI", 10))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync("/api/reports/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync("/api/lgpd/audit-logs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync("/api/admin/backup/export-json")).StatusCode);

        // Instructor -> 200 em relatórios, mas 403 em rotas exclusivas de Admin
        Assert.Equal(HttpStatusCode.OK, (await instructor.GetAsync("/api/reports/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await instructor.GetAsync("/api/lgpd/audit-logs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await instructor.GetAsync("/api/admin/backup/export-json")).StatusCode);

        // Admin -> 200 em tudo
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/lgpd/audit-logs")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/backup/export-json")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/api/plugins")).StatusCode);
    }
}
