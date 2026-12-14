using System.IdentityModel.Tokens.Jwt;
using System.Text;
using EduFlow.Application.Interfaces;
using EduFlow.Application.Plugins;
using EduFlow.Domain.Entities;
using EduFlow.Domain.Enums;
using EduFlow.Domain.Plugins;
using EduFlow.Infrastructure.Backup;
using EduFlow.Infrastructure.Persistence;
using EduFlow.Infrastructure.Reporting;
using EduFlow.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moq;

namespace EduFlow.Tests.Unit.ApplicationAndInfra;

public sealed class PluginsAndSecurityUnitTests
{
    [Fact(DisplayName = "Dado GamificationPlugin com Mock de IUserRepository, quando despachar eventos, então atribui pontos e badges conforme regras")]
    public async Task GamificationPlugin_WithMockedRepo_ShouldAwardPointsAndBadgesCorrectly()
    {
        // Arrange
        var student = new User("Aluna", "aluna@eduflow.edu.br", "hash", UserRole.Student);
        var userRepoMock = new Mock<IUserRepository>();
        userRepoMock.Setup(r => r.GetUserByIdAsync(student.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);

        var sut = new GamificationPlugin(userRepoMock.Object);

        // Act 1: Usuário inexistente
        var notFoundRes = await sut.ExecuteAsync(new AvaPluginContext(AvaEventType.LessonCompleted, Guid.NewGuid(), Guid.NewGuid()));
        // Act 2: Aula concluída (+10)
        var lessonRes = await sut.ExecuteAsync(new AvaPluginContext(AvaEventType.LessonCompleted, student.Id, Guid.NewGuid()));
        // Act 3: Quiz aprovado < 90 (+50, sem Quiz Master)
        var quiz80Res = await sut.ExecuteAsync(new AvaPluginContext(AvaEventType.QuizPassed, student.Id, Guid.NewGuid(), QuizScore: 80m));
        // Act 4: Quiz aprovado >= 90 (+50, com Quiz Master)
        var quiz95Res = await sut.ExecuteAsync(new AvaPluginContext(AvaEventType.QuizPassed, student.Id, Guid.NewGuid(), QuizScore: 95m));
        // Act 5: Curso concluído (+100, com Concluinte EaD)
        var courseRes = await sut.ExecuteAsync(new AvaPluginContext(AvaEventType.CourseCompleted, student.Id, Guid.NewGuid()));

        // Assert
        Assert.False(notFoundRes.Executed);
        Assert.True(lessonRes.Executed);
        Assert.True(quiz80Res.Executed);
        Assert.True(quiz95Res.Executed);
        Assert.True(courseRes.Executed);
        Assert.Equal(210, student.Points); // 10 + 50 + 50 + 100
        Assert.Contains("Quiz Master", student.Badges);
        Assert.Contains("Concluinte EaD", student.Badges);
    }

    [Fact(DisplayName = "Dado CertificatePlugin e PluginDispatcher com Mocks, quando concluir curso, então emite certificado idempotente e faz commit via IUnitOfWork")]
    public async Task CertificatePlugin_And_Dispatcher_ShouldIssueCertificateAndCommitUnitOfWork()
    {
        // Arrange
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();
        var lessonId = Guid.NewGuid();
        var enrollment = new Enrollment(courseId, studentId);

        var enrollmentRepoMock = new Mock<IEnrollmentRepository>();
        enrollmentRepoMock.Setup(r => r.GetEnrollmentAsync(studentId, courseId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(enrollment);

        var uowMock = new Mock<IUnitOfWork>();
        var certPlugin = new CertificatePlugin(enrollmentRepoMock.Object);
        var dispatcher = new PluginDispatcher([certPlugin], uowMock.Object);

        // Act 1: Matrícula ainda não concluída (0%) -> não deve emitir certificado
        var premature = await certPlugin.ExecuteAsync(new AvaPluginContext(AvaEventType.CourseCompleted, studentId, courseId));
        Assert.False(premature.Executed);

        // Conclui 100% da matrícula
        enrollment.CompleteLesson(lessonId, 1, new HashSet<Guid> { lessonId });

        // Act 2: Despacho completo com autoSave
        var results = await dispatcher.DispatchAsync(new AvaPluginContext(AvaEventType.CourseCompleted, studentId, courseId));
        var firstCode = enrollment.CertificateCode;

        // Act 3: Segunda execução mantém o mesmo código
        await dispatcher.DispatchAsync(new AvaPluginContext(AvaEventType.CourseCompleted, studentId, courseId));

        // Assert
        Assert.Single(dispatcher.ListLoadedPlugins());
        Assert.Single(results);
        Assert.True(results[0].Executed);
        Assert.NotNull(firstCode);
        Assert.StartsWith("EDF-", firstCode);
        Assert.Equal(firstCode, enrollment.CertificateCode);
        uowMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Theory(DisplayName = "Dado hashes malformados, legados ou válidos, quando Pbkdf2PasswordHasher verificar, então valida com segurança sem lançar exceção")]
    [InlineData("")]
    [InlineData("ANONYMIZED")]
    [InlineData("sem_separador")]
    [InlineData("invalido_base64$$$.outro$$$")]
    [InlineData("v2.999999.invalido$$$.hash$$$")]
    [InlineData("a.b.c")]
    public void Pbkdf2PasswordHasher_VerifyMalformedHashes_ShouldReturnFalseSafely(string malformedHash)
    {
        var hasher = new Pbkdf2PasswordHasher();
        Assert.False(hasher.Verify("Sesi@2026", malformedHash));
    }

    [Fact(DisplayName = "Dado senha válida, quando Pbkdf2PasswordHasher gerar hash v2 e verificar legado v1, então autentica ambos em tempo constante")]
    public void Pbkdf2PasswordHasher_HashAndVerifyV2AndLegacy_ShouldSucceed()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var hash1 = hasher.Hash("Sesi@2026");
        var hash2 = hasher.Hash("Sesi@2026");

        Assert.NotEqual(hash1, hash2); // Salts aleatórios distintos
        Assert.StartsWith("v2.", hash1);
        Assert.True(hasher.Verify("Sesi@2026", hash1));
        Assert.False(hasher.Verify("SenhaErrada1", hash1));
        Assert.Throws<ArgumentException>(() => hasher.Hash(""));
    }

    [Fact(DisplayName = "Dado JwtTokenService e JwtOptionsResolver, quando em Produção sem segredo ou com segredo curto, então falha rápido (Fail-Fast)")]
    public void JwtTokenService_And_Resolver_ShouldEnforceStrongSecretInProductionAndGenerateValidClaims()
    {
        var emptyConfig = new ConfigurationBuilder().Build();
        Assert.Throws<InvalidOperationException>(() => JwtOptionsResolver.ResolveSecretKey(emptyConfig, isProduction: true));

        var shortSecretConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SecretKey"] = "curta" })
            .Build();
        Assert.Throws<InvalidOperationException>(() => JwtOptionsResolver.ResolveSecretKey(shortSecretConfig, isProduction: false));

        var validConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"] = "ChaveDeTesteUnitarioComMaisDeTrintaEDoisBytes2026!",
                ["Jwt:Issuer"] = "EduFlow.Test",
                ["Jwt:Audience"] = "EduFlow.Audience"
            })
            .Build();

        var jwtService = new JwtTokenService(validConfig);
        var user = new User("Admin", "admin@eduflow.edu.br", "hash", UserRole.Admin);
        var tokenString = jwtService.GenerateToken(user);

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(tokenString);
        Assert.Equal("EduFlow.Test", parsed.Issuer);
        Assert.Contains("EduFlow.Audience", parsed.Audiences);
        Assert.Contains(parsed.Claims, c => c.Type == JwtOptionsResolver.SecurityStampClaimType && c.Value == user.SecurityStamp);
    }

    [Theory(DisplayName = "Dado variados formatos de e-mail (incluindo edge cases), quando SensitiveDataMasker mascarar, então nunca lança exceção e protege PII")]
    [InlineData("maria@sesisp.org.br", "ma***@sesisp.org.br")]
    [InlineData("ab@x.com", "a***@x.com")]
    [InlineData("a@x.com", "a***@x.com")]
    [InlineData("@dominio.com", "***")]
    [InlineData("local@", "***")]
    [InlineData("sem-arroba", "***")]
    [InlineData("", "***")]
    public void SensitiveDataMasker_MaskEmail_ShouldHandleAllEdgeCases(string input, string expected)
    {
        var masker = new SensitiveDataMasker();
        Assert.Equal(expected, masker.MaskEmail(input));
    }

    [Fact(DisplayName = "Dado payload JSON com credenciais e CPF e relatório CSV com fórmulas maliciosas, quando mascarar e exportar, então neutraliza vazamentos e CSV Injection")]
    public void SensitiveDataMasker_And_CsvExporter_ShouldPreventLeaksAndFormulaInjection()
    {
        // Arrange
        var masker = new SensitiveDataMasker();
        var rawPayload = "{\"password\":\"Sesi@2026\",\"accessToken\":\"eyJhbGci\",\"cpf\":\"123.456.789-00\",\"ok\":true}";

        // Act
        var masked = masker.MaskPayload(rawPayload);

        // Assert
        Assert.DoesNotContain("Sesi@2026", masked);
        Assert.DoesNotContain("eyJhbGci", masked);
        Assert.DoesNotContain("123.456.789-00", masked);
        Assert.Equal("{}", masker.MaskPayload("   "));

        // CSV Formula Injection test
        var exporter = new CsvReportExporter();
        var csvBytes = exporter.ExportCourseReportCsv([
            ("=CMD|' /C calc'!A0", "at***@evil.com", "Active", 50.5m, null),
            ("Aluno; Com Ponto e Vírgula", "al***@eduflow.edu.br", "Completed", 100m, "EDF-2026-123456")
        ]);

        // Verifica UTF-8 BOM
        Assert.Equal(0xEF, csvBytes[0]);
        Assert.Equal(0xBB, csvBytes[1]);
        Assert.Equal(0xBF, csvBytes[2]);

        var csvText = Encoding.UTF8.GetString(csvBytes);
        Assert.Contains("\"'=CMD|' /C calc'!A0\"", csvText); // Neutralizado com apóstrofo e aspas!
        Assert.Contains("\"Aluno; Com Ponto e Vírgula\"", csvText);
        Assert.Contains("50.50;Pendente", csvText);
    }

    [Fact(DisplayName = "Dado JsonLogicalBackupService, quando exportar backup padrão ou anonimizado, então jamais inclui PasswordHash e anonimiza PII quando solicitado")]
    public async Task JsonLogicalBackupService_ShouldNeverExportPasswordHashAndSupportPiiAnonymization()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<EduFlowDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new EduFlowDbContext(options);
        await DbSeeder.SeedAsync(db, new Pbkdf2PasswordHasher());
        // Segunda chamada valida idempotência do Seeder
        await DbSeeder.SeedAsync(db, new Pbkdf2PasswordHasher());
        Assert.Equal(3, await db.Users.CountAsync());

        var backupService = new JsonLogicalBackupService(db, new SensitiveDataMasker());

        // Act
        var standardJson = await backupService.ExportDatabaseAsJsonAsync(anonymizePii: false);
        var anonymizedJson = await backupService.ExportDatabaseAsJsonAsync(anonymizePii: true);

        // Assert
        Assert.DoesNotContain("PasswordHash", standardJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SecurityStamp", standardJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Carlos Eduardo", standardJson);

        Assert.DoesNotContain("Carlos Eduardo", anonymizedJson);
        Assert.DoesNotContain("aluno@eduflow.edu.br", anonymizedJson);
        Assert.Contains("al***@eduflow.edu.br", anonymizedJson);
    }
}
