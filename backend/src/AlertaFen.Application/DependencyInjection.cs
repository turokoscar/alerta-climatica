using AlertaFen.Application.Clima;
using AlertaFen.Application.Consultas;
using AlertaFen.Application.Mapa;
using AlertaFen.Application.Rios;
using AlertaFen.Application.Salud;
using Microsoft.Extensions.DependencyInjection;

namespace AlertaFen.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ValidadorLugar>();
        services.AddScoped<IClimaServicio, ClimaServicio>();
        services.AddScoped<IMapaServicio, MapaServicio>();
        services.AddScoped<IConsultaServicio, ConsultaServicio>();
        services.AddScoped<IRiosServicio, RiosServicio>();
        services.AddScoped<ISaludServicio, SaludServicio>();
        return services;
    }
}
