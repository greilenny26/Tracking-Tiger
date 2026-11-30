using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.Correo.Aplicacion;
using Tracking_Tiger.Core.Notificaciones.Aplicacion;
using Tracking_Tiger.Core.Permisos.Aplicacion;
using Tracking_Tiger.Negocio.Tarjetas.Aplicacion;
using Tracking_Tiger.Negocio.Tarjetas.Dominio;

namespace TrackingTiger.Pruebas.Tarjetas;

// H-02 (docs/auditoria-asignacion-3.md): transacciones simultáneas sobre la misma tarjeta.
// La otra petición se simula con CambioSimultaneo: guarda su cambio justo antes que la operación probada.
public sealed class TransaccionesSimultaneasPruebas : IDisposable
{
    private readonly BaseEnMemoria _base = new();
    private readonly ServicioNotificaciones _notificaciones;
    private readonly ServicioTarjetas _tarjetas;

    public TransaccionesSimultaneasPruebas()
    {
        _notificaciones = new ServicioNotificaciones(_base.Contexto, _base.Reloj, new ColaCorreo(_base.Contexto, _base.Reloj));
        var permisos = new ServicioSolicitudesPermiso(_base.Contexto, _base.Reloj, _notificaciones);
        _tarjetas = new ServicioTarjetas(_base.Contexto, _base.Reloj, permisos, new TasaCambioFalsa(), _notificaciones);
    }

    public void Dispose() => _base.Dispose();

    // H-02 (RF-NOT-03, criterio N-07d): otra transacción ya pasó la tarjeta a BloqueoSuave mientras esta la procesaba.
    [Fact]
    public async Task Declinacion_MientrasOtraPeticionYaBloqueo_NoBloqueaNiAvisaOtraVez()
    {
        // Preparar: ana reactivó la tarjeta y ya hay dos declinaciones nuevas.
        var ana = await _base.CrearEstandarAsync("ana");
        var tarjeta = (await _tarjetas.EmitirAsync("Ana Pérez", "4321", 100m)).Tarjeta!.Id;
        for (var i = 0; i < ServicioTarjetas.DeclinacionesParaRafaga; i++)
            await _tarjetas.RegistrarTransaccionAsync(tarjeta, 500m, "Tienda");
        await _tarjetas.ReconocerActividadAsync(tarjeta, ana);
        _base.Reloj.AhoraUtc = _base.Reloj.AhoraUtc.AddMinutes(1);
        await _tarjetas.RegistrarTransaccionAsync(tarjeta, 500m, "Tienda");
        await _tarjetas.RegistrarTransaccionAsync(tarjeta, 500m, "Tienda");
        _base.Simultaneo.Programar(contexto => contexto.Database.ExecuteSqlAsync(
            $"UPDATE Tarjetas SET Estado = 'BloqueoSuave' WHERE Id = {tarjeta}"));

        // Actuar: la tercera declinación completaría la ráfaga.
        var resultado = await _tarjetas.RegistrarTransaccionAsync(tarjeta, 500m, "Tienda");

        // Verificar
        Assert.Equal(EstadoOperacionTarjeta.Exito, resultado.Estado);
        Assert.Equal("La tarjeta está en BloqueoSuave.", resultado.Transaccion!.MotivoDeclinacion);
        _base.Contexto.ChangeTracker.Clear();
        var bloqueosDelSistema = await _base.Contexto.Set<HistorialEstadoTarjeta>()
            .CountAsync(h => h.EstadoNuevo == EstadoTarjeta.BloqueoSuave);
        Assert.Equal(1, bloqueosDelSistema);
        Assert.Empty(await _notificaciones.ListarAsync(ana));
        Assert.Equal(6, await _base.Contexto.Set<Transaccion>().CountAsync());
    }

    // H-02, la misma causa en otro lugar: dos compras aprobadas a la vez no pueden pasarse del crédito.
    [Fact]
    public async Task Compra_MientrasOtraPeticionConsumioElCredito_SeDeclina()
    {
        // Preparar
        var tarjeta = (await _tarjetas.EmitirAsync("Ana Pérez", "4321", 100m)).Tarjeta!.Id;
        _base.Contexto.ChangeTracker.Clear();
        _base.Simultaneo.Programar(contexto => contexto.Database.ExecuteSqlAsync(
            $"UPDATE Tarjetas SET Consumido = {90m} WHERE Id = {tarjeta}"));

        // Actuar
        var resultado = await _tarjetas.RegistrarTransaccionAsync(tarjeta, 50m, "Tienda");

        // Verificar
        Assert.False(resultado.Transaccion!.Aprobada);
        _base.Contexto.ChangeTracker.Clear();
        Assert.Equal(90m, (await _base.Contexto.Set<Tarjeta>().SingleAsync()).Consumido);
    }
}
