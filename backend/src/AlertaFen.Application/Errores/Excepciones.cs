namespace AlertaFen.Application.Errores;

/// <summary>La petición no se puede atender. El mensaje se muestra al usuario.</summary>
public sealed class SolicitudInvalidaException(string codigo, string mensaje) : Exception(mensaje)
{
    public string Codigo { get; } = codigo;
}

/// <summary>Una fuente externa no respondió. El mensaje se muestra al usuario.</summary>
public sealed class FuenteNoDisponibleException(string mensaje) : Exception(mensaje);

/// <summary>Falta preparar el servicio, por ejemplo cargar el límite nacional.</summary>
public sealed class ServicioNoListoException(string mensaje) : Exception(mensaje);
