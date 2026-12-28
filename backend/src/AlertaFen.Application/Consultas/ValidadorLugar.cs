using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Errores;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Consultas;

/// <summary>Reglas comunes de toda consulta: geometría correcta, tamaño razonable y dentro del Perú.</summary>
public sealed class ValidadorLugar(ITerritorioRepositorio territorio, IOptions<ConsultaOpciones> opciones)
{
    private readonly ConsultaOpciones _opciones = opciones.Value;

    public async Task<Geometry> ValidarAsync(ConsultaPeticion peticion, CancellationToken ct)
    {
        var geometria = ValidarGeometria(peticion);

        var evaluacion = await territorio.EvaluarAsync(geometria, ct)
            ?? throw new ServicioNoListoException("Falta cargar el límite nacional.");

        if (!evaluacion.DentroDelPeru)
            throw new SolicitudInvalidaException("fuera_del_peru", "El lugar debe estar dentro del Perú.");
        if (evaluacion.AreaKm2 > _opciones.MaximoAreaKm2)
            throw new SolicitudInvalidaException("area_excesiva",
                $"El área es muy grande. El máximo es {_opciones.MaximoAreaKm2:0} km².");
        return geometria;
    }

    private Geometry ValidarGeometria(ConsultaPeticion peticion)
    {
        var g = peticion.Geometria;
        if (g is not (Point or Polygon) || g.IsEmpty)
            throw new SolicitudInvalidaException("geometria_no_admitida", "Envía un punto o un polígono.");
        if (g.NumPoints > _opciones.MaximoVertices)
            throw new SolicitudInvalidaException("demasiados_vertices",
                $"El polígono admite hasta {_opciones.MaximoVertices} vértices.");
        if (g.Coordinates.Any(c => !(Math.Abs(c.X) <= 180 && Math.Abs(c.Y) <= 90)))
            throw new SolicitudInvalidaException("coordenadas_invalidas", "Las coordenadas no son válidas.");
        if (!g.IsValid)
            throw new SolicitudInvalidaException("poligono_invalido", "Las líneas de la zona se cruzan.");
        if (peticion.PrecisionMetros is { } p && !(p >= 0 && p <= _opciones.MaximaPrecisionMetros))
            throw new SolicitudInvalidaException("precision_invalida",
                "La ubicación es muy imprecisa. Marca el punto en el mapa.");

        var copia = g.Copy();
        copia.SRID = 4326;
        return copia;
    }
}
