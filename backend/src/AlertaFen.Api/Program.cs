using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using AlertaFen.Api;
using AlertaFen.Api.Errores;
using AlertaFen.Application;
using AlertaFen.Application.Consultas;
using AlertaFen.Infrastructure;
using AlertaFen.Infrastructure.Persistencia;
using AlertaFen.Infrastructure.Territorio;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ConsultaOpciones>(builder.Configuration.GetSection(ConsultaOpciones.Seccion));
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.Converters.Add(new GeometriaConverter());
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
});
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorErrores>();
builder.Services.AddHealthChecks().AddDbContextCheck<AlertaFenDbContext>();

// Límite holgado: muchos celulares comparten la IP de su operador, y cada lugar usa dos consultas (avisos y terreno).
var porMinuto = builder.Configuration.GetValue("LimiteConsultasPorMinuto", 240);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Cada vista del mapa pide unas veinte imágenes por capa.
    foreach (var (politica, limite) in new[] { (Limites.Consultas, porMinuto), (Limites.Clima, porMinuto), (Limites.Mapa, porMinuto * 10) })
        o.AddPolicy(politica, http => RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limite, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// Uso: dotnet run --project src/AlertaFen.Api -- preparar-bd <departamentos.geojson> <distritos.geojson>
if (args is ["preparar-bd", var departamentos, var distritos])
{
    await using var scope = app.Services.CreateAsyncScope();
    var cargador = scope.ServiceProvider.GetRequiredService<CargadorLimiteNacional>();
    Console.WriteLine(await cargador.EjecutarAsync(departamentos, "SENAMHI, límite de departamento", CancellationToken.None));
    Console.WriteLine(await scope.ServiceProvider.GetRequiredService<CargadorDistritos>().EjecutarAsync(distritos, CancellationToken.None));
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();

if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
