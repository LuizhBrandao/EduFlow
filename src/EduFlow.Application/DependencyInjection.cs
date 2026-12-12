using EduFlow.Application.Plugins;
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
        return services;
    }
}
