using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.ControlAcceso.Aplicacion;
using Tracking_Tiger.Core.Permisos.Aplicacion;
using Tracking_Tiger.Core.Permisos.Dominio;

namespace TrackingTiger.Pruebas.Permisos;

// Hallazgos de la Asignación 3 sobre peticiones simultáneas en Gestión de permisos (docs/auditoria-asignacion-3.md).
// La otra petición se simula con CambioSimultaneo: guarda su cambio justo antes que la operación probada.
public sealed class SolicitudesSimultaneasPruebas : IDisposable
{
    private const string Permiso = CatalogoOperaciones.ListarUsuarios;

    private readonly BaseEnMemoria _base = new();
    private readonly ServicioSolicitudesPermiso _permisos;

    public SolicitudesSimultaneasPruebas()
    {
        _permisos = new ServicioSolicitudesPermiso(_base.Contexto, _base.Reloj);
    }

    public void Dispose() => _base.Dispose();

    // H-01 (RF-NOT-02, criterio N-05a): otra petición rechaza la solicitud mientras esta la aprueba.
    [Fact]
    public async Task Aprobar_MientrasOtraPeticionLaRechaza_NoOtorgaElPermisoNiAvisaLaAprobacion()
    {
        // Preparar
        var admin = await _base.CrearAdministradorAsync("admin");
        var ana = await _base.CrearEstandarAsync("ana");
        var solicitud = (await _permisos.CrearAsync(ana, Permiso)).Solicitud!.Id;
        var ahora = _base.Reloj.AhoraUtc;
        _base.Simultaneo.Programar(contexto => contexto.Database.ExecuteSqlAsync(
            $"UPDATE SolicitudesPermiso SET Estado = 'Rechazada', RechazadaPorId = {admin}, MotivoRechazo = 'Otra petición', FechaResolucion = {ahora} WHERE Id = {solicitud}"));

        // Actuar
        var resultado = await _permisos.AprobarAsync(solicitud, admin, 60);

        // Verificar
        Assert.Equal(EstadoResolucion.NoPermitida, resultado.Estado);
        _base.Contexto.ChangeTracker.Clear();
        Assert.Equal(EstadoSolicitud.Rechazada, (await _base.Contexto.SolicitudesPermiso.SingleAsync()).Estado);
        Assert.Empty(await _base.Contexto.PermisosOtorgados.ToListAsync());
        Assert.Empty(await _base.Contexto.Notificaciones.Where(n => n.DestinatarioId == ana).ToListAsync());
    }

    // H-03 (RF-NOT-01, criterio N-02a): otra petición del mismo usuario crea la misma solicitud mientras esta la crea.
    [Fact]
    public async Task Crear_MientrasOtraPeticionCreaLaMisma_SeRechazaComoYaPendienteSinAvisar()
    {
        // Preparar
        var admin = await _base.CrearAdministradorAsync("admin");
        var ana = await _base.CrearEstandarAsync("ana");
        var ahora = _base.Reloj.AhoraUtc;
        _base.Simultaneo.Programar(contexto => contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO SolicitudesPermiso (SolicitanteId, PermisoSolicitado, Estado, FechaCreacion) VALUES ({ana}, {Permiso}, 'Pendiente', {ahora})"));

        // Actuar
        var resultado = await _permisos.CrearAsync(ana, Permiso);

        // Verificar
        Assert.Equal(EstadoCreacionSolicitud.YaPendiente, resultado.Estado);
        _base.Contexto.ChangeTracker.Clear();
        Assert.Single(await _base.Contexto.SolicitudesPermiso.ToListAsync());
        Assert.Empty(await _base.Contexto.Notificaciones.Where(n => n.DestinatarioId == admin).ToListAsync());
    }
}
