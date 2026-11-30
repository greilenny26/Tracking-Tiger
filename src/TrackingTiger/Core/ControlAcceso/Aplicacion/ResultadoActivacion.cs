namespace Tracking_Tiger.Core.ControlAcceso.Aplicacion;

public enum EstadoActivacion
{
    Activada,
    EnlaceInvalido,
    EnlaceUsado,
    EnlaceVencido
}

// Resultado de abrir el enlace de activación (RF-CA-16). El rechazo usa un mensaje genérico:
// no revela si el token existió ni a qué cuenta pertenece.
public sealed record ResultadoActivacion(EstadoActivacion Estado, string Mensaje)
{
    public static ResultadoActivacion Activada() =>
        new(EstadoActivacion.Activada, "Tu cuenta se activó correctamente. Ya puedes iniciar sesión.");

    public static ResultadoActivacion EnlaceInvalido() =>
        new(EstadoActivacion.EnlaceInvalido, "El enlace de activación no es válido.");

    public static ResultadoActivacion EnlaceUsado() =>
        new(EstadoActivacion.EnlaceUsado, "Este enlace de activación ya fue usado.");

    public static ResultadoActivacion EnlaceVencido() =>
        new(EstadoActivacion.EnlaceVencido, "El enlace de activación ya venció.");
}
