using AlertaFen.Application.Abstracciones;
using AlertaFen.Infrastructure.Persistencia;
using AlertaFen.Infrastructure.Territorio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AlertaFen.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AlertaFenDbContext>(o =>
            o.UseNpgsql(config.GetConnectionString("AlertaFen"), n => n.UseNetTopologySuite()));
        services.AddScoped<ITerritorioRepositorio, TerritorioRepositorio>();
        services.AddScoped<CargadorLimiteNacional>();

        // Etapas 2 y 3: registrar aquí los adaptadores IFuenteCapa de INGEMMET y SENAMHI.
        return services;
    }
}
