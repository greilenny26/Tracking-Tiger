namespace Tracking_Tiger.Core.Correo.Aplicacion;

// Error al conectar o enviar, con un mensaje en español apto para mostrar.
// El mensaje nunca incluye credenciales, respuestas del servidor ni detalles internos (RD-08).
// DetieneElLote indica que los demás correos también fallarían (servidor inalcanzable, credenciales
// rechazadas), así que no tiene sentido seguir intentando en esta ejecución.
// EsDeConfiguracion (H-05) indica que el problema está en las variables SMTP y no en el correo: no gasta intentos.
public sealed class ErrorEnvioCorreo : Exception
{
    public bool DetieneElLote { get; }
    public bool EsDeConfiguracion { get; }

    public ErrorEnvioCorreo(string mensaje, bool detieneElLote, bool esDeConfiguracion = false)
        : base(mensaje)
    {
        DetieneElLote = detieneElLote || esDeConfiguracion;
        EsDeConfiguracion = esDeConfiguracion;
    }
}
