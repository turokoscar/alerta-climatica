using AlertaFen.Application.Consultas;
using Microsoft.Extensions.DependencyInjection;

namespace AlertaFen.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IConsultaServicio, ConsultaServicio>();
        return services;
    }
}
