using System.Net;
using System.Threading.RateLimiting;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Avisos;
using AlertaFen.Application.Clima;
using AlertaFen.Application.Mapa;
using AlertaFen.Application.Rios;
using AlertaFen.Application.Salud;
using AlertaFen.Domain.Capas;
using AlertaFen.Infrastructure.Fuentes.Cdc;
using AlertaFen.Infrastructure.Fuentes.Ingemmet;
using AlertaFen.Infrastructure.Fuentes.OpenMeteo;
using AlertaFen.Infrastructure.Fuentes.Senamhi;
using AlertaFen.Infrastructure.Persistencia;
using AlertaFen.Infrastructure.Territorio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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
        services.AddScoped<IMapaAvisos, MapaAvisos>();
        services.AddScoped<ITerritorioRepositorio, TerritorioRepositorio>();
        services.AddScoped<CargadorLimiteNacional>();
        services.AddScoped<CargadorDistritos>();

        services.AddIngemmet(config);
        services.AddSenamhi(config);
        services.AddRios(config);

        services.AddSingleton<IReportesSalud, ReportesSalud>();
        services.AddSingleton(sp => new SalaDiaria(
            new Uri(config["Salud:UrlSala"] ?? "wss://app7.dge.gob.pe/maps2/shiny_sala_diaria_web/"), sp.GetRequiredService<TimeProvider>()));
        services.AddHostedService<TrabajadorSalud>();
        services.AddOpenMeteo(config);
        return services;
    }

    private static void AddOpenMeteo(this IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton<IFuenteClima, FuenteOpenMeteo>();
        services.AddHttpClient(FuenteOpenMeteo.Cliente, c =>
            {
                c.BaseAddress = new Uri(config["OpenMeteo:UrlBase"] ?? "https://api.open-meteo.com/");
                c.Timeout = Timeout.InfiniteTimeSpan; // Los tiempos los controla la política de abajo.
            })
            .AddResilienceHandler("clima", p => p
                .AddTimeout(TimeSpan.FromSeconds(8))
                .AddRetry(new HttpRetryStrategyOptions { MaxRetryAttempts = 1, Delay = TimeSpan.FromMilliseconds(300) })
                // El servicio gratuito admite 10 000 consultas al día y 600 por minuto.
                .AddRateLimiter(new FixedWindowRateLimiter(new() { PermitLimit = 9000, Window = TimeSpan.FromDays(1) }))
                .AddRateLimiter(new FixedWindowRateLimiter(new() { PermitLimit = 500, Window = TimeSpan.FromMinutes(1) }))
                .AddTimeout(TimeSpan.FromSeconds(3.5)));
    }

    private static void AddSenamhi(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<AvisosOpciones>(config.GetSection(AvisosOpciones.Seccion));
        services.AddSingleton<IAvisosRepositorio, AvisosRepositorio>();
        services.AddSingleton<IMeteorologicosRepositorio, MeteorologicosRepositorio>();
        services.AddSingleton<IDescargaMeteorologicos, DescargaMeteorologicosSenamhi>();
        services.AddScoped<IngestaAvisos>();
        services.AddScoped<IngestaMeteorologicos>();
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
            services.AddScoped<IFuenteCapa>(sp =>
            {
                var opciones = sp.GetRequiredService<IOptions<AvisosOpciones>>();
                var reloj = sp.GetRequiredService<TimeProvider>();
                var fuente = new FuenteAvisos(capa, sp.GetRequiredService<IAvisosRepositorio>(), opciones, reloj);
                return capa == CatalogoCapas.Lluvia24h
                    ? new FuenteLluvia(fuente, sp.GetRequiredService<IMeteorologicosRepositorio>(), opciones, reloj,
                        sp.GetRequiredService<ILogger<FuenteLluvia>>())
                    : fuente;
            });
        }
    }

    private static void AddRios(this IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton<RiosSenamhi>();
        services.AddSingleton<ICopiaRios>(sp => sp.GetRequiredService<RiosSenamhi>());
        services.AddHostedService<TrabajadorRios>();
        services.AddHttpClient(RiosSenamhi.Cliente, c =>
            {
                c.BaseAddress = new Uri(config["Senamhi:UrlApi"] ?? "https://interoperabilidad.senamhi.gob.pe/api/");
                c.Timeout = Timeout.InfiniteTimeSpan; // Los tiempos los controla la política de abajo.
                if (config[TrabajadorRios.Clave] is { Length: > 0 } clave) c.DefaultRequestHeaders.Add("apikey", clave.Trim());
            })
            .RedactLoggedHeaders(["apikey"])
            // Sin redirecciones: la clave nunca debe llegar a otro servidor.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
            .AddResilienceHandler("rios", p => p
                .AddRetry(new HttpRetryStrategyOptions { MaxRetryAttempts = 2, Delay = TimeSpan.FromSeconds(2) })
                // La cuenta admite 1000 consultas al día y 60 por minuto, y se comparte con el equipo de desarrollo.
                .AddRateLimiter(new FixedWindowRateLimiter(new() { PermitLimit = 600, Window = TimeSpan.FromDays(1) }))
                .AddRateLimiter(new FixedWindowRateLimiter(new() { PermitLimit = 40, Window = TimeSpan.FromMinutes(1), QueueLimit = 100 }))
                .AddTimeout(TimeSpan.FromSeconds(15)));
    }

    private static void AddIngemmet(this IServiceCollection services, IConfiguration config)
    {
        var o = config.GetSection(IngemmetOpciones.Seccion).Get<IngemmetOpciones>() ?? new IngemmetOpciones();

        // Un cliente por servidor: si uno cae, el corte de circuito no afecta al otro.
        AgregarCliente(FuenteIngemmet.Cliente, o.UrlBase);
        AgregarCliente(FuenteZonasCriticas.Cliente, o.UrlZonasCriticas);

        // Cliente aparte: pintar el mapa nunca debe frenar ni cortar una consulta.
        services.AddSingleton<ICopiaTerreno, CopiaTerreno>();
        services.AddSingleton<ColaTerreno>();
        services.AddHostedService<TrabajadorTerreno>();
        services.AddSingleton<IMapaTerreno>(sp => new MapaIngemmet(sp.GetRequiredService<IHttpClientFactory>(), o,
            sp.GetRequiredService<ICopiaTerreno>(), sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<ILogger<MapaIngemmet>>()));
        services.AddHttpClient(MapaIngemmet.Cliente, c => c.Timeout = Timeout.InfiniteTimeSpan)
            .AddResilienceHandler("mapa", p => p
                .AddConcurrencyLimiter(permitLimit: 8, queueLimit: 200)
                .AddRetry(new HttpRetryStrategyOptions { MaxRetryAttempts = 1, Delay = TimeSpan.FromMilliseconds(500) })
                .AddTimeout(TimeSpan.FromSeconds(12)));

        services.AddScoped<IFuenteCapa>(sp => new FuenteZonasCriticas(
            sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<TimeProvider>(), o));
        Registrar(CatalogoCapas.InundacionFluvial, o.RutaInundacion, FuenteIngemmet.NivelesInundacion, FuenteConCopia.ColoresInundacion);
        Registrar(CatalogoCapas.MovimientosMasa, o.RutaMovimientosMasa, FuenteIngemmet.NivelesMovimientosMasa, FuenteConCopia.ColoresMovimientosMasa);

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

        void Registrar(Capa capa, string ruta, IReadOnlyDictionary<int, string> niveles, IReadOnlyDictionary<int, (byte, byte, byte)> colores) =>
            services.AddScoped<IFuenteCapa>(sp =>
            {
                var reloj = sp.GetRequiredService<TimeProvider>();
                var enLinea = new FuenteIngemmet(sp.GetRequiredService<IHttpClientFactory>(), reloj, capa, ruta, niveles);
                return new FuenteConCopia(enLinea, capa, niveles, colores, sp.GetRequiredService<ICopiaTerreno>(),
                    sp.GetRequiredService<ColaTerreno>(), reloj, sp.GetRequiredService<ILogger<FuenteConCopia>>());
            });
    }
}
