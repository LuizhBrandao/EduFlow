using EduFlow.Application.Plugins;
using EduFlow.Application.UseCases;
using EduFlow.Domain.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace EduFlow.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAvaPlugin, GamificationPlugin>();
        services.AddScoped<IAvaPlugin, CertificatePlugin>();
        services.AddScoped<PluginDispatcher>();

        services.AddScoped<AuthUseCases>();
        services.AddScoped<CourseUseCases>();
        services.AddScoped<EnrollmentUseCases>();
        services.AddScoped<QuizUseCases>();
        services.AddScoped<GovernanceAndLgpdUseCases>();

        return services;
    }
}
