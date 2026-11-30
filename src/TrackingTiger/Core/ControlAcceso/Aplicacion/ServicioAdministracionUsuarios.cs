using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.Auditoria.Dominio;
using Tracking_Tiger.Core.Comun;
using Tracking_Tiger.Core.ControlAcceso.Dominio;
using Tracking_Tiger.Core.Persistencia;

namespace Tracking_Tiger.Core.ControlAcceso.Aplicacion;

// Operaciones del Administrador sobre los usuarios (RF-CA-21, RF-CA-08, RF-CA-20). Quién puede ejecutarlas
// lo decide CatalogoOperaciones; aquí solo vive la lógica (RD-02).
public sealed class ServicioAdministracionUsuarios
{
    private readonly ContextoDatos _contexto;
    private readonly IReloj _reloj;

    // Sin reloj explícito (pruebas) se usa el del sistema, en UTC (RD-11).
    public ServicioAdministracionUsuarios(ContextoDatos contexto, IReloj? reloj = null)
    {
        _contexto = contexto;
        _reloj = reloj ?? new RelojSistema();
    }

    // Listado ordenado por fecha de creación (el Id desempata). La consulta solo lee las cinco
    // columnas públicas: los campos internos ni siquiera se cargan de la base.
    public async Task<IReadOnlyList<UsuarioListado>> ListarAsync()
    {
        var filas = await _contexto.Usuarios
            .AsNoTracking()
            .OrderBy(u => u.FechaCreacion)
            .ThenBy(u => u.Id)
            .Select(u => new { u.Id, u.Nombre, u.Correo, u.Rol, u.Activo })
            .ToListAsync();

        return filas
            .Select(f => new UsuarioListado(f.Id, f.Nombre, f.Correo, f.Rol.ToString(), f.Activo))
            .ToList();
    }

    // RF-CA-08: cambia el rol de un usuario. Surte efecto en la siguiente petición de ese usuario,
    // porque FiltroAutorizacionOperaciones lee el rol de la base en cada petición.
    private async Task<ResultadoCambioRol> CambiarRolUnaVezAsync(int usuarioId, string? rolSolicitado, int idSolicitante)
    {
        // El id de quien pide la operación viene de la sesión del servidor, nunca del cliente.
        if (usuarioId == idSolicitante)
            return ResultadoCambioRol.PropioUsuario();

        if (string.IsNullOrWhiteSpace(rolSolicitado))
            return ResultadoCambioRol.RolInvalido("El rol es obligatorio.");

        // Solo los nombres declarados en Rol (sin distinguir mayúsculas). No se aceptan números
        // ("0", "1") ni valores fuera del enum, que Enum.TryParse sí aceptaría.
        var nombre = Enum.GetNames<Rol>()
            .FirstOrDefault(n => n.Equals(rolSolicitado.Trim(), StringComparison.OrdinalIgnoreCase));
        if (nombre is null)
            return ResultadoCambioRol.RolInvalido(
                $"El rol no es válido. Valores permitidos: {string.Join(", ", Enum.GetNames<Rol>())}.");

        var usuario = await _contexto.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId);
        if (usuario is null)
            return ResultadoCambioRol.NoEncontrado();

        var rolAnterior = usuario.Rol;
        // A-09c: si ya tiene ese rol no cambia nada, así que no hay nada que guardar ni auditar.
        if (rolAnterior == Enum.Parse<Rol>(nombre))
            return ResultadoCambioRol.Cambiado(Listado(usuario));

        usuario.CambiarRol(Enum.Parse<Rol>(nombre));

        // RF-AUD-04: rol anterior y nuevo, en el mismo guardado que el cambio.
        _contexto.RegistrosAuditoria.Add(RegistroAuditoria.Crear(idSolicitante, AccionesAuditadas.CambiarRol,
            EntidadesAuditadas.Usuario, usuario.Id, rolAnterior.NombreVisible(), usuario.Rol.NombreVisible(), _reloj.AhoraUtc));
        await _contexto.SaveChangesAsync();

        return ResultadoCambioRol.Cambiado(new UsuarioListado(
            usuario.Id, usuario.Nombre, usuario.Correo, usuario.Rol.ToString(), usuario.Activo));
    }

    // RF-CA-20: desactiva al usuario y revoca TODAS sus sesiones abiertas en un solo guardado (una transacción):
    // o quedan ambas cosas, con su registro de auditoría, o ninguna. Desde la siguiente petición sus credenciales
    // dejan de servir (el esquema de sesión rechaza sesiones revocadas y usuarios inactivos) y no puede iniciar sesión.
    private async Task<ResultadoDesactivacion> DesactivarUnaVezAsync(int usuarioId, int idSolicitante)
    {
        // RF-CA-20: el id de quien pide la operación viene de la sesión del servidor, nunca del cliente.
        // Se compara antes de tocar nada: si es la propia cuenta no se revoca nada.
        if (usuarioId == idSolicitante)
            return ResultadoDesactivacion.PropioUsuario();

        var usuario = await _contexto.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId);
        if (usuario is null)
            return ResultadoDesactivacion.NoEncontrado();

        // A-09c: ya estaba desactivado (y sus sesiones, revocadas): no hay nada que guardar ni auditar.
        if (usuario.Desactivado)
            return ResultadoDesactivacion.Desactivado(Listado(usuario));

        usuario.Desactivar();
        foreach (var sesion in await _contexto.SesionesUsuario.Where(s => s.UsuarioId == usuarioId && !s.Revocada).ToListAsync())
            sesion.Revocar();
        // RF-AUD-04, RF-CA-20: quién desactivó a quién, en el mismo guardado que la desactivación.
        _contexto.RegistrosAuditoria.Add(RegistroAuditoria.Crear(idSolicitante, AccionesAuditadas.DesactivarUsuario,
            EntidadesAuditadas.Usuario, usuario.Id, "Activo", "Desactivado", _reloj.AhoraUtc));
        await _contexto.SaveChangesAsync();

        return ResultadoDesactivacion.Desactivado(new UsuarioListado(
            usuario.Id, usuario.Nombre, usuario.Correo, usuario.Rol.ToString(), usuario.Activo));
    }

    // RF-CA-20: reactiva al usuario. Las sesiones revocadas al desactivarlo siguen revocadas
    // (el esquema de sesión las rechaza siempre); para entrar debe iniciar sesión de nuevo.
    // RF-AUD-04: idSolicitante es el Administrador de la sesión, para registrar quién reactivó.
    private async Task<ResultadoReactivacion> ReactivarUnaVezAsync(int usuarioId, int idSolicitante)
    {
        var usuario = await _contexto.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId);
        if (usuario is null)
            return ResultadoReactivacion.NoEncontrado();

        // RF-CA-20: si nunca activó su cuenta por correo, reactivar no la activa (no se salta ese paso).
        if (!usuario.Activo && !usuario.Desactivado)
            return ResultadoReactivacion.SinActivarPorCorreo();

        // A-09c: ya estaba activo: no hay nada que guardar ni auditar.
        if (!usuario.Desactivado)
            return ResultadoReactivacion.Reactivado(Listado(usuario));

        usuario.Reactivar();
        // RF-AUD-04, RF-CA-20: quién reactivó a quién, en el mismo guardado que la reactivación.
        _contexto.RegistrosAuditoria.Add(RegistroAuditoria.Crear(idSolicitante, AccionesAuditadas.ReactivarUsuario,
            EntidadesAuditadas.Usuario, usuario.Id, "Desactivado", "Activo", _reloj.AhoraUtc));
        await _contexto.SaveChangesAsync();

        return ResultadoReactivacion.Reactivado(new UsuarioListado(
            usuario.Id, usuario.Nombre, usuario.Correo, usuario.Rol.ToString(), usuario.Activo));
    }

    private static UsuarioListado Listado(Usuario usuario) =>
        new(usuario.Id, usuario.Nombre, usuario.Correo, usuario.Rol.ToString(), usuario.Activo);

    // A-09d (RF-AUD-04): si otra petición cambió al mismo usuario entre la lectura y el guardado (su rol o si está
    // desactivado son tokens de concurrencia), la operación se repite con el estado nuevo. Así queda un solo
    // registro y su valor anterior es el real. Con el estado nuevo, repetir el mismo cambio no audita nada (A-09c).
    public Task<ResultadoCambioRol> CambiarRolAsync(int usuarioId, string? rolSolicitado, int idSolicitante) =>
        ReintentoConcurrencia.EjecutarAsync(_contexto, () => CambiarRolUnaVezAsync(usuarioId, rolSolicitado, idSolicitante),
            UsuarioOcupado<ResultadoCambioRol>);

    public Task<ResultadoDesactivacion> DesactivarAsync(int usuarioId, int idSolicitante) =>
        ReintentoConcurrencia.EjecutarAsync(_contexto, () => DesactivarUnaVezAsync(usuarioId, idSolicitante),
            UsuarioOcupado<ResultadoDesactivacion>);

    public Task<ResultadoReactivacion> ReactivarAsync(int usuarioId, int idSolicitante) =>
        ReintentoConcurrencia.EjecutarAsync(_contexto, () => ReactivarUnaVezAsync(usuarioId, idSolicitante),
            UsuarioOcupado<ResultadoReactivacion>);

    // Cinco choques seguidos con otras peticiones: el manejador global responde un error genérico (RD-08).
    private static T UsuarioOcupado<T>() =>
        throw new InvalidOperationException("El usuario recibió demasiados cambios simultáneos.");
}
