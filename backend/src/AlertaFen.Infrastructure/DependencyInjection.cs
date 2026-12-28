using AlertaFen.Application.Abstracciones;
using AlertaFen.Domain.Capas;
using AlertaFen.Infrastructure.Fuentes.Ingemmet;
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

        services.AddIngemmet(config);

        // Etapa 3: registrar aquí los adaptadores IFuenteCapa de SENAMHI.
        return services;
    }

    private static void AddIngemmet(this IServiceCollection services, IConfiguration config)
    {
        var o = config.GetSection(IngemmetOpciones.Seccion).Get<IngemmetOpciones>() ?? new IngemmetOpciones();

        // Un cliente por servidor: si uno cae, el corte de circuito no afecta al otro.
        AgregarCliente(FuenteIngemmet.Cliente, o.UrlBase);
        AgregarCliente(FuenteZonasCriticas.Cliente, o.UrlZonasCriticas);

        services.AddScoped<IFuenteCapa>(sp => new FuenteZonasCriticas(
            sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<TimeProvider>(), o));
        Registrar(CatalogoCapas.InundacionFluvial, o.RutaInundacion, FuenteIngemmet.NivelesInundacion);
        Registrar(CatalogoCapas.MovimientosMasa, o.RutaMovimientosMasa, FuenteIngemmet.NivelesMovimientosMasa);

        void AgregarCliente(string nombre, string url) =>
            services.AddHttpClient(nombre, c =>
                {
                    c.BaseAddress = new Uri(url);
                    c.Timeout = Timeout.InfiniteTimeSpan; // Los tiempos los controla la política de abajo.
                })
                .AddStandardResilienceHandler(r =>
                {
                    r.AttemptTimeout.Timeout = TimeSpan.FromSeconds(o.SegundosPorIntento);
                    r.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(o.SegundosEnTotal);
                    r.Retry.MaxRetryAttempts = 1;
                    r.Retry.Delay = TimeSpan.FromMilliseconds(500);
                    r.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(Math.Max(30, o.SegundosPorIntento * 2));
                    // Es un servicio público: se limitan las consultas simultáneas.
                    r.RateLimiter.DefaultRateLimiterOptions.PermitLimit = 20;
                    r.RateLimiter.DefaultRateLimiterOptions.QueueLimit = 100;
                });

        void Registrar(Capa capa, string ruta, IReadOnlyDictionary<int, string> niveles) =>
            services.AddScoped<IFuenteCapa>(sp => new FuenteIngemmet(
                sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<TimeProvider>(), capa, ruta, niveles));
    }
}
