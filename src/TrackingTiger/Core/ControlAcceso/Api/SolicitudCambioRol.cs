using Tracking_Tiger.Core.ControlAcceso.Dominio;

namespace Tracking_Tiger.Core.ControlAcceso.Api;

// Cuerpo JSON de PUT /api/usuarios/{id}/rol. Admite null para dar un mensaje controlado (RD-07).
public sealed record SolicitudCambioRol(string? Rol);
