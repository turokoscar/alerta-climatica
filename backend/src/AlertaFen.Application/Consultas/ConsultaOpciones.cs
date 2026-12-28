namespace AlertaFen.Application.Consultas;

public sealed class ConsultaOpciones
{
    public const string Seccion = "Consulta";

    public int MaximoVertices { get; set; } = 200;
    public double MaximoAreaKm2 { get; set; } = 500;
    public double MaximaPrecisionMetros { get; set; } = 5000;
}
