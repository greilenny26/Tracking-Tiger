using Tracking_Tiger.Core.Permisos.Aplicacion;
using Tracking_Tiger.Core.Reportes.Aplicacion;
using Tracking_Tiger.Negocio.Tarjetas.Aplicacion;
using Tracking_Tiger.Negocio.Tarjetas.Dominio;
using TrackingTiger.Pruebas.Tarjetas;

namespace TrackingTiger.Pruebas.Reportes;

// H-04 (RF-REP-02, criterio R-02a): un mismo comercio escrito de distintas formas es una sola fila del reporte.
public sealed class ComercioUnicoPruebas : IDisposable
{
    private readonly BaseEnMemoria _base = new();
    private readonly ServicioTarjetas _tarjetas;
    private readonly ServicioReporteTarjetas _reporte;

    public ComercioUnicoPruebas()
    {
        _tarjetas = new ServicioTarjetas(_base.Contexto, _base.Reloj, new ServicioSolicitudesPermiso(_base.Contexto, _base.Reloj),
            new TasaCambioFalsa());
        _reporte = new ServicioReporteTarjetas(_base.Contexto);
    }

    public void Dispose() => _base.Dispose();

    [Fact]
    public async Task Reporte_UneElMismoComercioConMayusculasOEspaciosDistintos()
    {
        // Preparar
        var tarjeta = (await _tarjetas.EmitirAsync("Ana Pérez", "4321", 1000m)).Tarjeta!.Id;
        foreach (var comercio in new[] { "Tienda Uno", "tienda uno", "TIENDA  UNO", "  Tienda\tUno " })
            await _tarjetas.RegistrarTransaccionAsync(tarjeta, 10m, comercio);

        // Actuar
        var filas = await _reporte.RiesgoPorComercioAsync(new RangoFechas(null, null));

        // Verificar
        var fila = Assert.Single(filas);
        Assert.Equal("TIENDA UNO", fila.Comercio);
        Assert.Equal(4, fila.Transacciones);
        Assert.Equal(40m, fila.MontoAprobado);
    }
}
