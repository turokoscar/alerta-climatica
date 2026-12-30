using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Avisos;
using AlertaFen.Application.Consultas;
using AlertaFen.Application.Errores;
using AlertaFen.Domain.Salud;

namespace AlertaFen.Application.Salud;

public interface IReportesSalud
{
    Task<IReadOnlyList<ReporteSalud>> LeerAsync(CancellationToken ct);
    Task GuardarAsync(IReadOnlyList<ReporteSalud> reportes, CancellationToken ct);
}

/// <param name="Lugar">Con Otros en verdadero, los casos son solo del distrito que ocupa más superficie de la zona.</param>
public sealed record SaludRespuesta(Lugar Lugar, IReadOnlyList<EnfermedadDto> Enfermedades);

/// <param name="CasosDistrito">Confirmados y probables en el año; null si el distrito no figura en el reporte.</param>
/// <param name="CasosRecientes">Del departamento, en las últimas <paramref name="Semanas"/> semanas.</param>
public sealed record EnfermedadDto(string Enfermedad, int Anio, DateOnly Corte, int? CasosDistrito, int CasosRecientes, int Semanas);

public interface ISaludServicio
{
    Task<SaludRespuesta> ConsultarAsync(ConsultaPeticion peticion, CancellationToken ct);
}

public sealed class SaludServicio(
    ValidadorLugar validador, ITerritorioRepositorio territorio, IReportesSalud reportes, TimeProvider reloj) : ISaludServicio
{
    private const int SemanasRecientes = 4;
    private const int DiasMaximos = 30;

    public async Task<SaludRespuesta> ConsultarAsync(ConsultaPeticion peticion, CancellationToken ct)
    {
        var geometria = await validador.ValidarAsync(peticion, ct);
        var lugar = peticion.Ubigeo is { } u
            ? await territorio.DistritoAsync(u, ct) is { } d ? new Lugar(d.Nombre, d.Provincia, d.Departamento, Otros: false) : null
            : await territorio.UbicarAsync(geometria, ct);
        var desde = reloj.Hoy().AddDays(-DiasMaximos);
        var vigentes = (await reportes.LeerAsync(ct)).Where(r => r.Corte >= desde).ToList();
        if (lugar is null || vigentes.Count == 0) throw new FuenteNoDisponibleException("No pudimos consultar los casos de dengue y leptospirosis.");

        var clave = ClaveDistrito.De(lugar.Departamento, lugar.Provincia, lugar.Distrito);
        var departamento = ClaveDistrito.Nombre(lugar.Departamento);
        return new(lugar, [.. vigentes.OrderBy(r => r.Enfermedad).Select(r =>
        {
            // Las semanas que aún no llegan figuran en cero en todo el país.
            var semanas = r.PorSemana.Values.Max(s => Array.FindLastIndex(s, n => n > 0)) + 1;
            var recientes = Math.Min(semanas, SemanasRecientes);
            return new EnfermedadDto(r.Enfermedad, r.Anio, r.Corte,
                r.PorDistrito.TryGetValue(clave, out var casos) ? casos : null,
                r.PorSemana.GetValueOrDefault(departamento, []).Take(semanas).TakeLast(recientes).Sum(), recientes);
        })]);
    }
}
