using System.Net;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Avisos;
using AlertaFen.Domain.Capas;
using AlertaFen.Infrastructure.Fuentes.Ingemmet;
using AlertaFen.Infrastructure.Fuentes.Senamhi;
using AlertaFen.Infrastructure.Persistencia;
using AlertaFen.Infrastructure.Territorio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Microsoft.Extensions.Http.Resilience;

namespace AlertaFen.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContextFactory<AlertaFenDbContext>(o =>
            o.UseNpgsql(config.GetConnectionString("AlertaFen"), n => n.UseNetTopologySuite()));
        services.AddScoped<ITerritorioRepositorio, TerritorioRepositorio>();
        services.AddScoped<CargadorLimiteNacional>();

        services.AddIngemmet(config);
        services.AddSenamhi(config);
        return services;
    }

    private static void AddSenamhi(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<AvisosOpciones>(config.GetSection(AvisosOpciones.Seccion));
        services.AddSingleton<IAvisosRepositorio, AvisosRepositorio>();
        services.AddScoped<IngestaAvisos>();
        services.AddHostedService<TrabajadorAvisos>();
        services.AddHttpClient(DescargaAvisosSenamhi.Cliente, c =>
            {
                c.BaseAddress = new Uri(config["Senamhi:UrlBase"] ?? "https://idesep.senamhi.gob.pe/geoserver/");
                c.Timeout = TimeSpan.FromMinutes(2); // Quebradas pesa más de 20 MB sin comprimir.
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                // SENAMHI descarta cerca de la mitad de las conexiones nuevas (medido el 28/12/2026):
                // conviene abandonar pronto y reintentar.
                ConnectTimeout = TimeSpan.FromSeconds(5)
            })
            .AddResilienceHandler("reintentos", p => p.AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = 6,
                Delay = TimeSpan.FromSeconds(1),
                BackoffType = DelayBackoffType.Constant,
                UseJitter = true,
                // El agotamiento de ConnectTimeout llega como cancelación, que el filtro estándar no reintenta.
                ShouldHandle = a => ValueTask.FromResult(!a.Context.CancellationToken.IsCancellationRequested &&
                    (HttpClientResiliencePredicates.IsTransient(a.Outcome) || a.Outcome.Exception is OperationCanceledException))
            }));

        Registrar(CatalogoCapas.Lluvia24h, "g_prono_pp_24h:view_aviso24h");
        Registrar(CatalogoCapas.ActivacionQuebradas, "g_acti_quebrada:view_av_activ_qdra");

        void Registrar(Capa capa, string capaWfs)
        {
            services.AddScoped<IDescargaAvisos>(sp =>
                new DescargaAvisosSenamhi(sp.GetRequiredService<IHttpClientFactory>(), capa.Id, capaWfs));
            services.AddScoped<IFuenteCapa>(sp => new FuenteAvisos(capa, sp.GetRequiredService<IAvisosRepositorio>(),
                sp.GetRequiredService<IOptions<AvisosOpciones>>(), sp.GetRequiredService<TimeProvider>()));
        }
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
