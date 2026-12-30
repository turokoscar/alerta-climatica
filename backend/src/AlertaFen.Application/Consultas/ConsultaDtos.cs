using AlertaFen.Application.Abstracciones;
using AlertaFen.Domain.Capas;
using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Consultas;

/// <param name="Geometria">Punto o polígono GeoJSON, en longitud y latitud.</param>
/// <param name="PrecisionMetros">Radio de error del GPS, si se usó.</param>
/// <param name="Tipo">Limita la consulta a los avisos o al terreno. Permite mostrar los avisos sin esperar a las fuentes lentas.</param>
/// <param name="Ubigeo">Código de un distrito completo, en lugar de la geometría.</param>
public sealed record ConsultaPeticion(Geometry? Geometria, double? PrecisionMetros, TipoCapa? Tipo = null, string? Ubigeo = null);

public sealed record ConsultaRespuesta(
    DateTimeOffset ConsultadoEn, string Advertencia, Lugar? Lugar, IReadOnlyList<ResultadoDto> Resultados);

public sealed record ResultadoDto(
    string Tema, string Nombre, TipoCapa Tipo, string Fuente, string? Escala,
    EstadoDato Estado, MotivoSinDato? Motivo, IReadOnlyList<NivelPeligro> Niveles,
    IReadOnlyList<LugarCercano> Lugares, IReadOnlyList<AvisoProximo> Proximos,
    DateOnly? FechaDato, DateTimeOffset? ObtenidoEn, bool Completo)
{
    public static ResultadoDto Desde(ResultadoCapa r) => new(
        r.Capa.Id, r.Capa.Nombre, r.Capa.Tipo, r.Capa.Fuente, r.Capa.Escala,
        r.Estado, r.Motivo, r.Niveles, r.Lugares, r.Proximos, r.FechaDato, r.ObtenidoEn, r.Completo);
}
