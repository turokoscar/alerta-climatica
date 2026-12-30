using System.Globalization;
using System.Text;

namespace AlertaFen.Domain.Salud;

/// <summary>El reporte no trae ubigeo: los distritos se reconocen por sus nombres, sin tildes ni signos.</summary>
public static class ClaveDistrito
{
    // Nombres que el Ministerio escribe distinto que el mapa de distritos.
    private static readonly Dictionary<string, string> Variantes = new() { ["NAZCA"] = "NASCA", ["DANIEL ALOMIAS ROBLES"] = "DANIEL ALOMIA ROBLES" };

    public static string De(string departamento, string provincia, string distrito) =>
        string.Join('|', new[] { departamento, provincia, distrito }.Select(Nombre));

    public static string Nombre(string texto)
    {
        var letras = new StringBuilder();
        foreach (var c in texto.ToUpperInvariant().Normalize(NormalizationForm.FormD))
        {
            if (char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            letras.Append(char.IsLetterOrDigit(c) ? c : ' ');
        }
        var nombre = string.Join(' ', letras.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return Variantes.GetValueOrDefault(nombre, nombre);
    }
}
