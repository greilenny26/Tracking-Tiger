using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.ControlAcceso.Aplicacion;
using Tracking_Tiger.Core.Permisos.Aplicacion;

namespace TrackingTiger.Pruebas.Notificaciones;

// Criterio N-01a (RF-NOT-01): caso que los criterios de la Práctica 5 no cubrían y la auditoría agregó.
public sealed class SinAdministradorActivoPruebas : IDisposable
{
    private readonly BaseEnMemoria _base = new();

    public void Dispose() => _base.Dispose();

    [Fact]
    public async Task CrearSolicitud_SinAdministradoresActivos_SeCreaSinNotificacionesNiCorreos()
    {
        // Preparar
        var admin = await _base.CrearAdministradorAsync("admin");
        await _base.DesactivarAsync(admin);
        var ana = await _base.CrearEstandarAsync("ana");
        var permisos = new ServicioSolicitudesPermiso(_base.Contexto, _base.Reloj);

        // Actuar
        var resultado = await permisos.CrearAsync(ana, CatalogoOperaciones.ListarUsuarios);

        // Verificar
        Assert.Equal(EstadoCreacionSolicitud.Creada, resultado.Estado);
        Assert.Empty(await _base.Contexto.Notificaciones.ToListAsync());
        Assert.Empty(await _base.Contexto.CorreosEnCola.ToListAsync());
    }
}
