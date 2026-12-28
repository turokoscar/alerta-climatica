namespace AlertaFen.Infrastructure.Fuentes.Ingemmet;

public sealed class IngemmetOpciones
{
    public const string Seccion = "Ingemmet";

    /// <summary>Raíz de los servicios ArcGIS REST, terminada en "/".</summary>
    public string UrlBase { get; set; } = "https://geocatmin.ingemmet.gob.pe/arcgis/rest/services/";
    public string RutaInundacion { get; set; } = "SERV_SUSCEPTIBILIDAD_INUNDACION_FLUVIAL_MIL1/MapServer/0";
    public string RutaMovimientosMasa { get; set; } = "SERV_SUSCEPTIBLE_MOV_MASA_REGIONAL/MapServer/1";

    /// <summary>Zonas críticas ante El Niño 2026-2027, publicadas por INGEMMET en "Perú en Alerta 2026".</summary>
    public string UrlZonasCriticas { get; set; } =
        "https://services1.arcgis.com/IOnDXYLCAWAfoO54/arcgis/rest/services/ZonaCriticaNi%C3%B1o2026/FeatureServer/0";
    public double RadioZonasCriticasMetros { get; set; } = 1000;

    public int SegundosPorIntento { get; set; } = 8;
    public int SegundosEnTotal { get; set; } = 20;
}
