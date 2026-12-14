using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduFlow.Application.DTOs;
using EduFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EduFlow.Tests.Integration.Fixtures;

public sealed class EduFlowWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"EduFlowIntegrationTestDb_{Guid.NewGuid():N}";
    private readonly int _authPermitLimit;

    public EduFlowWebApplicationFactory(int authPermitLimit = 500)
    {
        _authPermitLimit = authPermitLimit;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["UseInMemoryDatabase"] = "true",
                ["InMemoryDatabaseName"] = _dbName,
                ["Jwt:SecretKey"] = "EduFlow-IntegrationTest-SecretKey-Minimum32Bytes-2026!",
                ["Jwt:Issuer"] = "EduFlow.Api",
                ["Jwt:Audience"] = "EduFlow.Client",
                ["RateLimiting:AuthPermitLimit"] = _authPermitLimit.ToString(),
                ["RateLimiting:AuthWindowSeconds"] = "60",
                ["Swagger:Enabled"] = "true"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<EduFlowDbContext>>();
            services.AddDbContext<EduFlowDbContext>(options =>
                options.UseInMemoryDatabase(_dbName));
        });
    }

    public HttpClient CreateAnonymousClient() => CreateClient();

    public async Task<(HttpClient Client, AuthResponse Auth)> CreateAuthenticatedClientAsync(string email, string password)
    {
        var client = CreateClient();
        var loginRes = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        loginRes.EnsureSuccessStatusCode();

        var auth = (await loginRes.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth);
    }

    public async Task<(HttpClient Client, AuthResponse Auth)> RegisterAndCreateStudentClientAsync(
        string fullName = "Aluno Novo",
        string? email = null,
        string password = "Password123")
    {
        var client = CreateClient();
        var actualEmail = email ?? $"student-{Guid.NewGuid():N}@eduflow.edu.br";

        var regRes = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(fullName, actualEmail, password));
        regRes.EnsureSuccessStatusCode();

        var auth = (await regRes.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth);
    }
}
