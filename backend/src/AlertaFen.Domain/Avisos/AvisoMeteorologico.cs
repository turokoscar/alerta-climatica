namespace AlertaFen.Domain.Avisos;

/// <summary>
/// Aviso meteorológico ya revisado. SENAMHI los numera por año y no publica la lista en su servicio de mapas:
/// este registro permite saber cuál es el siguiente. Sus zonas se guardan por día como <see cref="EmisionAviso"/>.
/// </summary>
public sealed class AvisoMeteorologico
{
    public required int Anio { get; init; }
    public required int Numero { get; init; }
    public required bool EsLluvia { get; init; }
    /// <summary>Última vez que se buscaron avisos nuevos después de este.</summary>
    public required DateTimeOffset RevisadoEn { get; set; }
}
