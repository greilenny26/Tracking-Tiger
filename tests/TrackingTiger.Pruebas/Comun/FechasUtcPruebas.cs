using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.Correo.Aplicacion;
using Tracking_Tiger.Core.Correo.Dominio;
using Tracking_Tiger.Core.Notificaciones.Dominio;

namespace TrackingTiger.Pruebas.Comun;

// H-07 (RD-11): dos registros creados en el mismo instante por piezas distintas muestran la misma hora,
// también después de leerlos de la base (antes perdían la marca UTC y salían sin "Z").
public sealed class FechasUtcPruebas : IDisposable
{
    private readonly BaseEnMemoria _base = new();

    public void Dispose() => _base.Dispose();

    [Fact]
    public async Task FechasLeidasDeLaBase_SiguenEnUtcConLaMismaHora()
    {
        // Preparar: una notificación y un correo creados en el mismo instante.
        var ana = await _base.CrearEstandarAsync("ana");
        _base.Contexto.Notificaciones.Add(Notificacion.Crear(ana, "prueba", "Mensaje", _base.Reloj.AhoraUtc));
        await new ColaCorreo(_base.Contexto, _base.Reloj).EncolarAsync("ana@prueba.local", "Asunto", "Cuerpo");
        await _base.Contexto.SaveChangesAsync();
        _base.Contexto.ChangeTracker.Clear();

        // Actuar
        var notificacion = await _base.Contexto.Notificaciones.AsNoTracking().SingleAsync();
        var correo = await _base.Contexto.CorreosEnCola.AsNoTracking().SingleAsync();

        // Verificar
        Assert.Equal(DateTimeKind.Utc, notificacion.Fecha.Kind);
        Assert.Equal(DateTimeKind.Utc, correo.FechaCreacion.Kind);
        Assert.Null(correo.FechaEnvio);
        Assert.Equal(notificacion.Fecha.ToString("O"), correo.FechaCreacion.ToString("O"));
        Assert.EndsWith("Z", notificacion.Fecha.ToString("O"));
    }

    // Las fechas opcionales (por ejemplo, FechaEnvio de un correo) reciben la misma regla.
    [Fact]
    public void FechasOpcionales_TambienSeLeenEnUtc()
    {
        var fechaEnvio = _base.Contexto.Model.FindEntityType(typeof(CorreoEnCola))!.FindProperty(nameof(CorreoEnCola.FechaEnvio))!;

        Assert.NotNull(fechaEnvio.GetValueConverter());
    }
}
