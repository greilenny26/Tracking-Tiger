using Tracking_Tiger.Core.ControlAcceso.Dominio;

namespace Tracking_Tiger.Core.ControlAcceso.Aplicacion;

// RF-CA-05: ÚNICO lugar donde se declara quién puede ejecutar cada operación del sistema.
// Lo aplica FiltroAutorizacionOperaciones en el servidor (RD-06). Una operación que no está aquí
// se rechaza (denegar por defecto). Para una operación nueva: agregar su constante y su línea
// en Exigencias, y marcar el endpoint con [Operacion(CatalogoOperaciones.X)].
public static class CatalogoOperaciones
{
    public const string Registro = "registro";
    public const string Activar = "activar";
    public const string ReenviarActivacion = "reenviar-activacion";
    public const string IniciarSesion = "login";
    public const string ConsultarUsuarioActual = "yo";
    public const string CerrarSesion = "logout";
    public const string CambiarContrasenaPropia = "cambiar-contrasena";
    public const string SolicitarRecuperacion = "recuperar";
    public const string Restablecer = "restablecer";
    public const string ListarUsuarios = "listar-usuarios";
    public const string CambiarRol = "cambiar-rol";
    public const string DesactivarUsuario = "desactivar-usuario";
    public const string ReactivarUsuario = "reactivar-usuario";
    public const string ForzarRestablecimiento = "forzar-restablecimiento";
    public const string CrearSolicitudPermiso = "crear-solicitud-permiso";
    public const string ConsultarSolicitudesPendientes = "solicitudes-pendientes";
    public const string ConsultarMisSolicitudes = "mis-solicitudes";
    public const string AprobarSolicitud = "aprobar-solicitud";
    public const string RechazarSolicitud = "rechazar-solicitud";
    public const string EmitirTarjeta = "emitir-tarjeta";
    public const string RegistrarTransaccion = "registrar-transaccion";
    public const string ConsultarTarjeta = "consultar-tarjeta";
    public const string ReconocerActividad = "reconocer-actividad";
    public const string NoReconocerActividad = "no-reconocer-actividad";
    public const string LevantarBloqueoTotal = "levantar-bloqueo-total";
    public const string CancelarTarjeta = "cancelar-tarjeta";
    public const string ConsultarHistorialTarjeta = "historial-tarjeta";
    public const string SubirDocumento = "subir-documento";
    public const string ListarDocumentos = "listar-documentos";
    public const string ConsultarDocumento = "consultar-documento";
    public const string DescargarDocumento = "descargar-documento";
    public const string EliminarDocumento = "eliminar-documento";

    public const string ConsultarNotificaciones = "consultar-notificaciones";
    public const string MarcarNotificacionLeida = "marcar-notificacion-leida";
    public const string ConsultarPreferenciasNotificacion = "consultar-preferencias-notificacion";
    public const string CambiarPreferenciasNotificacion = "cambiar-preferencias-notificacion";
    public const string ConsultarColaCorreos = "consultar-cola-correos";
    public const string ReporteSolicitudesPermiso = "reporte-solicitudes-permiso";
    public const string ReporteRiesgoComercios = "reporte-riesgo-comercios";
    public const string ConsultarAuditoria = "consultar-auditoria";

    // Gestión de permisos: operaciones que un usuario Estándar puede pedir con una solicitud. Nunca se
    // incluyen las que administran usuarios, roles o solicitudes: aprobar una de esas dejaría que alguien
    // se diera más privilegios a sí mismo (escalada de privilegios).
    public static readonly IReadOnlyList<string> OperacionesSolicitables = [ListarUsuarios, LevantarBloqueoTotal];

    public static readonly IReadOnlyDictionary<string, ExigenciaAcceso> Exigencias = new Dictionary<string, ExigenciaAcceso>
    {
        [Registro]               = ExigenciaAcceso.Publica,
        [Activar]                = ExigenciaAcceso.Publica,
        [ReenviarActivacion]     = ExigenciaAcceso.Publica,
        [IniciarSesion]          = ExigenciaAcceso.Publica,
        [ConsultarUsuarioActual] = ExigenciaAcceso.Autenticada,
        [CerrarSesion]           = ExigenciaAcceso.Autenticada,
        [CambiarContrasenaPropia] = ExigenciaAcceso.Autenticada,
        [SolicitarRecuperacion]  = ExigenciaAcceso.Publica,
        [Restablecer]            = ExigenciaAcceso.Publica,
        // RF-GP-05: solicitable. La ejecuta el Administrador o quien tenga un permiso aprobado y vigente.
        [ListarUsuarios]         = ExigenciaAcceso.DeRolOPermiso(Rol.Administrador),
        [CambiarRol]             = ExigenciaAcceso.DeRol(Rol.Administrador),
        [DesactivarUsuario]      = ExigenciaAcceso.DeRol(Rol.Administrador),
        [ReactivarUsuario]       = ExigenciaAcceso.DeRol(Rol.Administrador),
        [ForzarRestablecimiento] = ExigenciaAcceso.DeRol(Rol.Administrador),
        // RF-GP-01: solo un usuario Estándar crea solicitudes (el Administrador ya tiene acceso).
        [CrearSolicitudPermiso]  = ExigenciaAcceso.DeRol(Rol.Estandar),
        // RF-GP-02: el Administrador ve las pendientes de todos; cada usuario, solo las suyas.
        [ConsultarSolicitudesPendientes] = ExigenciaAcceso.DeRol(Rol.Administrador),
        [ConsultarMisSolicitudes] = ExigenciaAcceso.Autenticada,
        // RF-GP-03, RF-GP-04: solo el Administrador resuelve; que no sea su propia solicitud lo decide la máquina (RF-GP-07).
        [AprobarSolicitud]       = ExigenciaAcceso.DeRol(Rol.Administrador),
        [RechazarSolicitud]      = ExigenciaAcceso.DeRol(Rol.Administrador),
        // RF-NEG-06, módulo Tarjetas. Emitir, registrar transacciones (simulan la red de pago) y consultar: cualquier usuario con sesión.
        [EmitirTarjeta]          = ExigenciaAcceso.Autenticada,
        [RegistrarTransaccion]   = ExigenciaAcceso.Autenticada,
        [ConsultarTarjeta]       = ExigenciaAcceso.Autenticada,
        // Las acciones sobre la tarjeta las ejecuta el agente de fraude (Estándar), no el Administrador.
        [ReconocerActividad]     = ExigenciaAcceso.DeRol(Rol.Estandar),
        [NoReconocerActividad]   = ExigenciaAcceso.DeRol(Rol.Estandar),
        // Además del rol, ServicioTarjetas exige un permiso aprobado y vigente en Gestión de permisos.
        [LevantarBloqueoTotal]   = ExigenciaAcceso.DeRol(Rol.Estandar),
        [CancelarTarjeta]        = ExigenciaAcceso.DeRol(Rol.Estandar),
        // El Administrador supervisa: revisa el historial de transiciones de cada tarjeta.
        [ConsultarHistorialTarjeta] = ExigenciaAcceso.DeRol(Rol.Administrador),
        // RF-DOC-01 a 04: todas exigen sesión. Que solo el dueño o un Administrador vean, descarguen o eliminen
        // cada documento lo decide ServicioDocumentos, porque depende del documento concreto.
        [SubirDocumento]         = ExigenciaAcceso.Autenticada,
        [ListarDocumentos]       = ExigenciaAcceso.Autenticada,
        [ConsultarDocumento]     = ExigenciaAcceso.Autenticada,
        [DescargarDocumento]     = ExigenciaAcceso.Autenticada,
        [EliminarDocumento]      = ExigenciaAcceso.Autenticada,
        // RF-NOT-04, 05, 07: con sesión; que cada quien toque solo lo suyo lo decide ServicioNotificaciones.
        [ConsultarNotificaciones] = ExigenciaAcceso.Autenticada,
        [MarcarNotificacionLeida] = ExigenciaAcceso.Autenticada,
        [ConsultarPreferenciasNotificacion] = ExigenciaAcceso.Autenticada,
        [CambiarPreferenciasNotificacion] = ExigenciaAcceso.Autenticada,
        // RF-NOT-11: la cola de correos es del Administrador.
        [ConsultarColaCorreos]   = ExigenciaAcceso.DeRol(Rol.Administrador),
        // RF-REP-04: el reporte del Core limita a un Estándar a sus datos; el de comercios es del Administrador.
        [ReporteSolicitudesPermiso] = ExigenciaAcceso.Autenticada,
        [ReporteRiesgoComercios] = ExigenciaAcceso.DeRol(Rol.Administrador),
        // RF-AUD-07: la auditoría es del Administrador; un Estándar recibe rechazo aunque pida solo lo suyo.
        [ConsultarAuditoria]     = ExigenciaAcceso.DeRol(Rol.Administrador),
    };
}

public enum TipoExigencia
{
    Publica,
    Autenticada,
    Rol,
    // RF-GP-05: el rol indicado, o cualquier usuario con un permiso otorgado y vigente para la operación.
    RolOPermiso
}

// Quién puede ejecutar una operación: cualquiera, cualquier usuario con sesión, o solo un rol concreto.
public sealed record ExigenciaAcceso(TipoExigencia Tipo, Rol? RolRequerido = null)
{
    public static readonly ExigenciaAcceso Publica = new(TipoExigencia.Publica);
    public static readonly ExigenciaAcceso Autenticada = new(TipoExigencia.Autenticada);
    public static ExigenciaAcceso DeRol(Rol rol) => new(TipoExigencia.Rol, rol);
    public static ExigenciaAcceso DeRolOPermiso(Rol rol) => new(TipoExigencia.RolOPermiso, rol);
}
