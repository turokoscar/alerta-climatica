using System.Text.Json;
using System.Text.Json.Serialization;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO.Converters;

namespace AlertaFen.Api;

/// <summary>
/// Lee GeoJSON con NetTopologySuite. Convierte sus errores en JsonException
/// para que un cuerpo mal formado responda 400 y no 500.
/// </summary>
public sealed class GeometriaConverter : JsonConverter<Geometry>
{
    private static readonly JsonSerializerOptions Interno = new() { Converters = { new GeoJsonConverterFactory() } };

    public override Geometry? Read(ref Utf8JsonReader reader, Type tipo, JsonSerializerOptions opciones)
    {
        try
        {
            return JsonSerializer.Deserialize<Geometry>(ref reader, Interno);
        }
        catch (Exception ex) when (ex is not JsonException)
        {
            throw new JsonException("La geometría GeoJSON no es válida.", ex);
        }
    }

    public override void Write(Utf8JsonWriter writer, Geometry valor, JsonSerializerOptions opciones) =>
        JsonSerializer.Serialize(writer, valor, Interno);
}
