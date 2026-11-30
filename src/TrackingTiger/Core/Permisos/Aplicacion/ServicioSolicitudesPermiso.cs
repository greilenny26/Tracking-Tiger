using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.Auditoria.Dominio;
using Tracking_Tiger.Core.Comun;
using Tracking_Tiger.Core.ControlAcceso.Aplicacion;
using Tracking_Tiger.Core.ControlAcceso.Dominio;
using Tracking_Tiger.Core.Correo.Aplicacion;
using Tracking_Tiger.Core.Notificaciones.Aplicacion;
using Tracking_Tiger.Core.Permisos.Dominio;
using Tracking_Tiger.Core.Persistencia;

namespace Tracking_Tiger.Core.Permisos.Aplicacion;

// Lógica de Gestión de permisos (RD-02). Quién puede ejecutar cada operación lo decide
// CatalogoOperaciones; los ids de usuario llegan siempre de la sesión del servidor, nunca del cliente.
public sealed class ServicioSolicitudesPermiso
{
    // Igual al largo de la columna MotivoRechazo en ContextoDatos.
    private const int LargoMaximoMotivo = 500;

    private readonly ContextoDatos _contexto;
    private readonly IReloj _reloj;

    private readonly ServicioNotificaciones _notificaciones;

    // Sin notificaciones explícitas (pruebas) se arman sobre el mismo contexto y reloj.
    public ServicioSolicitudesPermiso(ContextoDatos contexto, IReloj reloj, ServicioNotificaciones? notificaciones = null)
    {
        _contexto = contexto;
        _reloj = reloj;
        _notificaciones = notificaciones ?? new ServicioNotificaciones(contexto, reloj, new ColaCorreo(contexto, reloj));
    }

    // RF-GP-01: crea la solicitud en Pendiente. Solo se pueden pedir las operaciones declaradas en
    // CatalogoOperaciones.OperacionesSolicitables; cualquier otro valor se rechaza de forma controlada (RD-07).
    // H-03: si otra petición creó la misma solicitud mientras tanto, el índice único de la base lo impide; se repite
    // y la comprobación de «ya pendiente» la encuentra, así que no se crea otra ni se avisa otra vez.
    public Task<ResultadoCreacionSolicitud> CrearAsync(int solicitanteId, string? permisoSolicitado) =>
        ReintentoConcurrencia.EjecutarAsync(_contexto, () => CrearUnaVezAsync(solicitanteId, permisoSolicitado),
            ResultadoCreacionSolicitud.YaPendiente);

    private async Task<ResultadoCreacionSolicitud> CrearUnaVezAsync(int solicitanteId, string? permisoSolicitado)
    {
        if (string.IsNullOrWhiteSpace(permisoSolicitado))
            return ResultadoCreacionSolicitud.PermisoInvalido("El permiso solicitado es obligatorio.");

        var permiso = CatalogoOperaciones.OperacionesSolicitables
            .FirstOrDefault(o => o.Equals(permisoSolicitado.Trim(), StringComparison.OrdinalIgnoreCase));
        if (permiso is null)
            return ResultadoCreacionSolicitud.PermisoInvalido(
                $"Ese permiso no se puede solicitar. Valores permitidos: {string.Join(", ", CatalogoOperaciones.OperacionesSolicitables)}.");

        var yaPendiente = await _contexto.SolicitudesPermiso.AnyAsync(s =>
            s.SolicitanteId == solicitanteId && s.PermisoSolicitado == permiso && s.Estado == EstadoSolicitud.Pendiente);
        if (yaPendiente)
            return ResultadoCreacionSolicitud.YaPendiente();

        // Si ya tiene ese permiso vigente no hace falta pedirlo; podrá pedirlo de nuevo cuando venza.
        var ahora = _reloj.AhoraUtc;
        var vigente = await _contexto.PermisosOtorgados
            .Where(p => p.UsuarioId == solicitanteId && p.Operacion == permiso && p.FechaVencimiento > ahora)
            .OrderByDescending(p => p.FechaVencimiento)
            .FirstOrDefaultAsync();
        if (vigente is not null)
            return ResultadoCreacionSolicitud.YaVigente(vigente.FechaVencimiento);

        var solicitud = SolicitudPermiso.Crear(solicitanteId, permiso, _reloj.AhoraUtc);
        _contexto.SolicitudesPermiso.Add(solicitud);

        // RF-NOT-01: el aviso a los Administradores se guarda junto con la solicitud.
        var nombre = await _contexto.Usuarios.Where(u => u.Id == solicitanteId).Select(u => u.Nombre).SingleAsync();
        await _notificaciones.AgregarParaAdministradoresAsync("solicitud-creada",
            "Nueva solicitud de permiso",
            $"{nombre} solicitó el permiso {permiso}. Está pendiente de resolución.");

        await _contexto.SaveChangesAsync();

        var listado = (await ListarAsync(s => s.Id == solicitud.Id)).Single();
        return ResultadoCreacionSolicitud.Creada(listado);
    }

    // RF-GP-03 y RF-GP-05: el Administrador aprueba y elige cuántos minutos durará el permiso. Primero la máquina
    // valida Pendiente → Aprobada (registra quién y cuándo, RF-GP-07); luego se otorga el permiso y el sistema
    // pasa la solicitud a Aplicada. Todo se guarda en un solo SaveChanges: o queda todo o no queda nada.
    // H-01: si otra petición resolvió la solicitud mientras tanto, se repite y la máquina de estados lo rechaza.
    public Task<ResultadoResolucionSolicitud> AprobarAsync(int solicitudId, int administradorId, int? minutosVigencia) =>
        ReintentoConcurrencia.EjecutarAsync(_contexto, () => AprobarUnaVezAsync(solicitudId, administradorId, minutosVigencia),
            SolicitudOcupada);

    private async Task<ResultadoResolucionSolicitud> AprobarUnaVezAsync(int solicitudId, int administradorId, int? minutosVigencia)
    {
        if (minutosVigencia is null
            || minutosVigencia < PermisoOtorgado.MinutosVigenciaMinimo
            || minutosVigencia > PermisoOtorgado.MinutosVigenciaMaximo)
            return ResultadoResolucionSolicitud.DatoInvalido(
                $"minutosVigencia es obligatorio y debe estar entre {PermisoOtorgado.MinutosVigenciaMinimo} " +
                $"y {PermisoOtorgado.MinutosVigenciaMaximo} (30 días).");

        var solicitud = await _contexto.SolicitudesPermiso.SingleOrDefaultAsync(s => s.Id == solicitudId);
        if (solicitud is null)
            return ResultadoResolucionSolicitud.NoEncontrada();

        if (!await EsAdministradorAsync(administradorId))
            return ResultadoResolucionSolicitud.NoPermitida("Solo un Administrador puede aprobar solicitudes.");

        var ahora = _reloj.AhoraUtc;
        var aprobacion = MaquinaEstadosSolicitud.IntentarTransicion(solicitud, EstadoSolicitud.Aprobada, administradorId, ahora);
        if (!aprobacion.Exito)
            return ResultadoResolucionSolicitud.NoPermitida(aprobacion.Mensaje);

        // RF-GP-05: el cambio de permiso se aplica solo, sin intervención manual.
        _contexto.PermisosOtorgados.Add(PermisoOtorgado.Otorgar(solicitud, minutosVigencia.Value, ahora));
        var aplicacion = MaquinaEstadosSolicitud.IntentarTransicion(solicitud, EstadoSolicitud.Aplicada, actorId: null, ahora);
        if (!aplicacion.Exito)
            return ResultadoResolucionSolicitud.NoPermitida(aplicacion.Mensaje);

        // RF-NOT-02: se avisa al solicitante en el mismo guardado de la resolución.
        await _notificaciones.AgregarAsync([solicitud.SolicitanteId], "solicitud-aprobada",
            "Tu solicitud de permiso fue aprobada",
            $"Tu solicitud del permiso {solicitud.PermisoSolicitado} fue aprobada. " +
            $"Vigencia: {minutosVigencia.Value} minutos.");

        // RF-AUD-02: quién aprobó qué y cuándo, en el mismo guardado.
        _contexto.RegistrosAuditoria.Add(RegistroAuditoria.Crear(administradorId, AccionesAuditadas.AprobarSolicitud,
            EntidadesAuditadas.SolicitudPermiso, solicitud.Id, nameof(EstadoSolicitud.Pendiente), solicitud.Estado.ToString(), ahora));

        await _contexto.SaveChangesAsync();
        return ResultadoResolucionSolicitud.Resuelta((await ListarAsync(s => s.Id == solicitudId)).Single());
    }

    // RF-GP-04: el Administrador rechaza una solicitud pendiente con un motivo escrito. La máquina de estados
    // decide si se permite (motivo, estado, RF-GP-07); si no, la solicitud no cambia y no se guarda nada.
    // H-01: igual que al aprobar, una resolución simultánea hace repetir la operación.
    public Task<ResultadoResolucionSolicitud> RechazarAsync(int solicitudId, int administradorId, string? motivo) =>
        ReintentoConcurrencia.EjecutarAsync(_contexto, () => RechazarUnaVezAsync(solicitudId, administradorId, motivo),
            SolicitudOcupada);

    private static ResultadoResolucionSolicitud SolicitudOcupada() =>
        ResultadoResolucionSolicitud.NoPermitida("La solicitud se está resolviendo en otra petición. Consulta su estado e inténtalo de nuevo.");

    private async Task<ResultadoResolucionSolicitud> RechazarUnaVezAsync(int solicitudId, int administradorId, string? motivo)
    {
        if (motivo is not null && motivo.Trim().Length > LargoMaximoMotivo)
            return ResultadoResolucionSolicitud.DatoInvalido($"El motivo admite como máximo {LargoMaximoMotivo} caracteres.");

        var solicitud = await _contexto.SolicitudesPermiso.SingleOrDefaultAsync(s => s.Id == solicitudId);
        if (solicitud is null)
            return ResultadoResolucionSolicitud.NoEncontrada();

        if (!await EsAdministradorAsync(administradorId))
            return ResultadoResolucionSolicitud.NoPermitida("Solo un Administrador puede rechazar solicitudes.");

        var transicion =MaquinaEstadosSolicitud.IntentarTransicion(
            solicitud, EstadoSolicitud.Rechazada, administradorId, _reloj.AhoraUtc, motivo);
        if (!transicion.Exito)
            return ResultadoResolucionSolicitud.NoPermitida(transicion.Mensaje);

        // RF-NOT-02: en un rechazo se incluye el motivo.
        await _notificaciones.AgregarAsync([solicitud.SolicitanteId], "solicitud-rechazada",
            "Tu solicitud de permiso fue rechazada",
            $"Tu solicitud del permiso {solicitud.PermisoSolicitado} fue rechazada. Motivo: {solicitud.MotivoRechazo}");

        // RF-AUD-02: quién rechazó qué, cuándo y con qué motivo, en el mismo guardado.
        _contexto.RegistrosAuditoria.Add(RegistroAuditoria.Crear(administradorId, AccionesAuditadas.RechazarSolicitud,
            EntidadesAuditadas.SolicitudPermiso, solicitud.Id, nameof(EstadoSolicitud.Pendiente),
            $"{solicitud.Estado}: {solicitud.MotivoRechazo}", solicitud.FechaResolucion ?? _reloj.AhoraUtc));

        await _contexto.SaveChangesAsync();
        return ResultadoResolucionSolicitud.Resuelta((await ListarAsync(s => s.Id == solicitudId)).Single());
    }

    // RF-GP-02: solicitudes en Pendiente de todos los usuarios. Solo el Administrador llega aquí (catálogo).
    public Task<IReadOnlyList<SolicitudPermisoListado>> ListarPendientesAsync() =>
        ListarAsync(s => s.Estado == EstadoSolicitud.Pendiente);

    // RF-GP-02: un usuario solo ve SUS solicitudes; el id sale de su sesión, así no puede ver las de otros.
    public Task<IReadOnlyList<SolicitudPermisoListado>> ListarDeUsuarioAsync(int usuarioId) =>
        ListarAsync(s => s.SolicitanteId == usuarioId);

    // RF-GP-05: ¿el usuario tiene un permiso aprobado y vigente para la operación? Lo consultan los módulos que
    // exigen un permiso dentro de su propia lógica (por ejemplo, levantar un Bloqueo Total de una tarjeta).
    public Task<bool> TienePermisoVigenteAsync(int usuarioId, string operacion)
    {
        var ahora = _reloj.AhoraUtc;
        return _contexto.PermisosOtorgados.AnyAsync(p =>
            p.UsuarioId == usuarioId && p.Operacion == operacion && p.FechaVencimiento > ahora);
    }

    // RF-GP-03 y RF-GP-04: solo un Administrador resuelve solicitudes. CatalogoOperaciones ya lo exige en el
    // endpoint; el servicio lo vuelve a comprobar para que la regla viva también en Gestión de permisos.
    private Task<bool> EsAdministradorAsync(int usuarioId) =>
        _contexto.Usuarios.AnyAsync(u => u.Id == usuarioId && u.Rol == Rol.Administrador);

    private async Task<IReadOnlyList<SolicitudPermisoListado>> ListarAsync(Expression<Func<SolicitudPermiso, bool>> filtro)
    {
        var filas = await _contexto.SolicitudesPermiso
            .AsNoTracking()
            .Where(filtro)
            .Join(_contexto.Usuarios, s => s.SolicitanteId, u => u.Id, (s, u) => new { Solicitud = s, NombreSolicitante = u.Nombre })
            .OrderBy(f => f.Solicitud.FechaCreacion)
            .ThenBy(f => f.Solicitud.Id)
            .ToListAsync();

        // Fecha de vencimiento del permiso que otorgó cada solicitud aprobada (RF-GP-05).
        var ids = filas.Select(f => f.Solicitud.Id).ToList();
        var vencimientos = await _contexto.PermisosOtorgados
            .AsNoTracking()
            .Where(p => ids.Contains(p.SolicitudId))
            .ToDictionaryAsync(p => p.SolicitudId, p => p.FechaVencimiento);

        return filas
            .Select(f => new SolicitudPermisoListado(
                f.Solicitud.Id, f.Solicitud.SolicitanteId, f.NombreSolicitante, f.Solicitud.PermisoSolicitado,
                f.Solicitud.Estado.ToString(), f.Solicitud.FechaCreacion, f.Solicitud.AprobadorId,
                f.Solicitud.RechazadaPorId, f.Solicitud.MotivoRechazo, f.Solicitud.FechaResolucion,
                vencimientos.TryGetValue(f.Solicitud.Id, out var vence) ? vence : null))
            .ToList();
    }
}
