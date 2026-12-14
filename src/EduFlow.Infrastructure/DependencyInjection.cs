using EduFlow.Application.Interfaces;
using EduFlow.Infrastructure.Backup;
using EduFlow.Infrastructure.Persistence;
using EduFlow.Infrastructure.Reporting;
using EduFlow.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        var useInMemory = string.Equals(configuration["UseInMemoryDatabase"], "true", StringComparison.OrdinalIgnoreCase);
        var inMemoryDbName = string.IsNullOrWhiteSpace(configuration["InMemoryDatabaseName"])
            ? "EduFlowDemoDb"
            : configuration["InMemoryDatabaseName"]!;

        services.AddDbContext<EduFlowDbContext>(options =>
        {
            if (useInMemory || string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseInMemoryDatabase(inMemoryDbName);
            }
            else
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorCodesToAdd: null);
                });
            }
        });

        services.AddScoped<EduFlowRepository>();
        services.AddScoped<IEduFlowRepository>(sp => sp.GetRequiredService<EduFlowRepository>());
        services.AddScoped<IUserRepository>(sp => sp.GetRequiredService<EduFlowRepository>());
        services.AddScoped<ICourseRepository>(sp => sp.GetRequiredService<EduFlowRepository>());
        services.AddScoped<IEnrollmentRepository>(sp => sp.GetRequiredService<EduFlowRepository>());
        services.AddScoped<IQuizRepository>(sp => sp.GetRequiredService<EduFlowRepository>());
        services.AddScoped<IAuditLogRepository>(sp => sp.GetRequiredService<EduFlowRepository>());
        services.AddScoped<IAnalyticsReadGateway>(sp => sp.GetRequiredService<EduFlowRepository>());
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<EduFlowRepository>());

        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IDataMasker, SensitiveDataMasker>();
        services.AddSingleton<ICsvExporter, CsvReportExporter>();
        services.AddScoped<ILogicalBackupService, JsonLogicalBackupService>();

        return services;
    }
}
