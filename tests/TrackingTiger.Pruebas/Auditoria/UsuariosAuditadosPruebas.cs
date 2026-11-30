using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.Auditoria.Dominio;
using Tracking_Tiger.Core.ControlAcceso.Aplicacion;

namespace TrackingTiger.Pruebas.Auditoria;

// Asignación 4: desactivar y reactivar usuarios (RF-AUD-04, RF-CA-20). Criterios A-09a a A-09d de
// docs/criterios-auditoria.md.
public sealed class UsuariosAuditadosPruebas : IDisposable
{
    private readonly BaseEnMemoria _base = new();
    private readonly ServicioAdministracionUsuarios _usuarios;

    public UsuariosAuditadosPruebas()
    {
        _usuarios = new ServicioAdministracionUsuarios(_base.Contexto, _base.Reloj);
    }

    public void Dispose() => _base.Dispose();

    // A-09a (RF-AUD-04, RF-CA-20)
    [Fact]
    public async Task Desactivar_RegistraQuienLoHizoYElEstadoAnteriorYElNuevo()
    {
        // Preparar
        var admin = await _base.CrearAdministradorAsync("admin");
        var ana = await _base.CrearEstandarAsync("ana");

        // Actuar
        await _usuarios.DesactivarAsync(ana, admin);

        // Verificar
        var registro = await _base.Contexto.RegistrosAuditoria.AsNoTracking().SingleAsync();
        Assert.Equal((admin, AccionesAuditadas.DesactivarUsuario, EntidadesAuditadas.Usuario, ana, "Activo", "Desactivado", _base.Reloj.AhoraUtc),
            (registro.UsuarioId, registro.Accion, registro.Entidad, registro.EntidadId, registro.ValorAnterior, registro.ValorNuevo, registro.Fecha));
    }

    // A-09b (RF-AUD-04, RF-CA-20)
    [Fact]
    public async Task Reactivar_RegistraQuienLoHizoYElEstadoAnteriorYElNuevo()
    {
        // Preparar
        var admin = await _base.CrearAdministradorAsync("admin");
        var ana = await _base.CrearEstandarAsync("ana");
        await _base.DesactivarAsync(ana);

        // Actuar
        await _usuarios.ReactivarAsync(ana, admin);

        // Verificar
        var registro = await _base.Contexto.RegistrosAuditoria.AsNoTracking().SingleAsync();
        Assert.Equal((admin, AccionesAuditadas.ReactivarUsuario, EntidadesAuditadas.Usuario, ana, "Desactivado", "Activo", _base.Reloj.AhoraUtc),
            (registro.UsuarioId, registro.Accion, registro.Entidad, registro.EntidadId, registro.ValorAnterior, registro.ValorNuevo, registro.Fecha));
    }

    // A-09c (RF-AUD-04): una operación que no cambia nada no deja un registro con el mismo valor antes y después.
    [Fact]
    public async Task OperacionSinCambio_RespondeExitoSinCrearRegistro()
    {
        // Preparar
        var admin = await _base.CrearAdministradorAsync("admin");
        var ana = await _base.CrearEstandarAsync("ana");
        var luis = await _base.CrearEstandarAsync("luis");
        await _base.DesactivarAsync(luis);

        // Actuar
        var mismoRol = await _usuarios.CambiarRolAsync(ana, "Estandar", admin);
        var yaActiva = await _usuarios.ReactivarAsync(ana, admin);
        var yaDesactivado = await _usuarios.DesactivarAsync(luis, admin);

        // Verificar
        Assert.Equal(EstadoCambioRol.Cambiado, mismoRol.Estado);
        Assert.Equal(EstadoReactivacion.Reactivado, yaActiva.Estado);
        Assert.Equal(EstadoDesactivacion.Desactivado, yaDesactivado.Estado);
        Assert.Empty(await _base.Contexto.RegistrosAuditoria.ToListAsync());
    }

    // A-09d (RF-AUD-04): otra petición hizo el mismo cambio entre la lectura y el guardado. La otra petición se
    // simula con BaseEnMemoria.Simultaneo; su registro no existe aquí, así que este no debe crear ninguno.
    [Fact]
    public async Task CambioSimultaneoDelMismoUsuario_NoDejaUnSegundoRegistroConUnValorAnteriorFalso()
    {
        // Preparar
        var admin = await _base.CrearAdministradorAsync("admin");
        var ana = await _base.CrearEstandarAsync("ana");
        var luis = await _base.CrearEstandarAsync("luis");
        _base.Contexto.ChangeTracker.Clear();

        // Actuar
        _base.Simultaneo.Programar(c => c.Database.ExecuteSqlAsync($"UPDATE Usuarios SET Rol = 'Administrador' WHERE Id = {ana}"));
        await _usuarios.CambiarRolAsync(ana, "Administrador", admin);
        _base.Simultaneo.Programar(c => c.Database.ExecuteSqlAsync($"UPDATE Usuarios SET Activo = 0, Desactivado = 1 WHERE Id = {luis}"));
        await _usuarios.DesactivarAsync(luis, admin);

        // Verificar
        Assert.Empty(await _base.Contexto.RegistrosAuditoria.ToListAsync());
    }
}
