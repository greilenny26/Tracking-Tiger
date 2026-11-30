using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.Auditoria.Aplicacion;
using Tracking_Tiger.Core.Comun;
using Tracking_Tiger.Core.ControlAcceso.Api;
using Tracking_Tiger.Core.ControlAcceso.Aplicacion;
using Tracking_Tiger.Core.ControlAcceso.Infraestructura;
using Tracking_Tiger.Core.Correo.Aplicacion;
using Tracking_Tiger.Core.Correo.Infraestructura;
using Tracking_Tiger.Core.Documentos.Aplicacion;
using Tracking_Tiger.Core.Documentos.Infraestructura;
using Tracking_Tiger.Core.Notificaciones.Aplicacion;
using Tracking_Tiger.Core.Permisos.Aplicacion;
using Tracking_Tiger.Core.Persistencia;
using Tracking_Tiger.Core.Reportes.Aplicacion;
using Tracking_Tiger.Core.Web;
using Tracking_Tiger.Negocio.Tarjetas.Aplicacion;
using Tracking_Tiger.Negocio.Tarjetas.Infraestructura;

var builder = WebApplication.CreateBuilder(args);

// El registro de peticiones de ASP.NET Core escribe la URL completa, con su query string, en nivel
// Information. GET /api/auth/activar?token=... dejaría el token en claro en la consola del servidor.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);

// RF-CA-05: el filtro de operaciones corre antes de toda acción y aplica CatalogoOperaciones.
builder.Services.AddControllers(opciones => opciones.Filters.Add<FiltroAutorizacionOperaciones>())
    .ConfigureApiBehaviorOptions(opciones =>
        opciones.InvalidModelStateResponseFactory = RespuestaSolicitudInvalida.Crear);

builder.Services.AddExceptionHandler<ManejadorErroresGlobal>();

builder.Services.AddSingleton<IReloj, RelojSistema>();
builder.Services.AddSingleton<IHasherContrasenas, HasherContrasenasPbkdf2>();

// RD-09: la ruta de la base de datos se lee de DB_RUTA; si no existe, se usa
// trackingtiger.db en la carpeta del proyecto, sin depender de desde dónde se ejecute.
var rutaBaseDatos = Environment.GetEnvironmentVariable("DB_RUTA");
if (string.IsNullOrWhiteSpace(rutaBaseDatos))
    rutaBaseDatos = Path.Combine(builder.Environment.ContentRootPath, "trackingtiger.db");

builder.Services.AddDbContext<ContextoDatos>(opciones =>
    opciones.UseSqlite($"Data Source={rutaBaseDatos}"));

builder.Services.AddScoped<EmisorActivacion>();
builder.Services.AddScoped<ServicioRegistro>();
builder.Services.AddScoped<ServicioActivacion>();
builder.Services.AddScoped<ServicioReenvioActivacion>();
builder.Services.AddScoped<ServicioSesion>();
builder.Services.AddScoped<ServicioAdministradorInicial>();
builder.Services.AddScoped<ServicioAdministracionUsuarios>();
builder.Services.AddScoped<ServicioRecuperacionContrasena>();
builder.Services.AddScoped<ServicioSolicitudesPermiso>();
builder.Services.AddScoped<ServicioTarjetas>();
builder.Services.AddScoped<ServicioDocumentos>();

// RF-DOC-05: el contenido de los documentos vive en SeaweedFS (SEAWEEDFS_URL), no en la base ni en la imagen.
builder.Services.AddHttpClient<IAlmacenDocumentos, AlmacenSeaweedFs>(cliente => cliente.Timeout = AlmacenSeaweedFs.TiempoMaximo);

// Tasa de cambio para las compras en otra moneda: la clave viene de TASA_CAMBIO_API_KEY (RD-10).
builder.Services.AddHttpClient<IProveedorTasaCambio, ProveedorTasaExchangeRate>(cliente => cliente.Timeout = ProveedorTasaExchangeRate.TiempoMaximo);

// Esquema de autenticación por defecto (RF-CA-07): valida la credencial de sesión; lo usa
// FiltroAutorizacionOperaciones para las operaciones que exigen sesión o rol.
builder.Services.AddAuthentication(ManejadorAutenticacionSesion.Esquema)
    .AddScheme<AuthenticationSchemeOptions, ManejadorAutenticacionSesion>(ManejadorAutenticacionSesion.Esquema, null);
builder.Services.AddAuthorization();

builder.Services.AddScoped<IColaCorreo, ColaCorreo>();
builder.Services.AddSingleton<IEnviadorCorreo, EnviadorSmtp>();
builder.Services.AddScoped<ProcesadorColaCorreo>();
builder.Services.AddScoped<ServicioConsultaCorreos>();
builder.Services.AddScoped<ServicioNotificaciones>();
builder.Services.AddScoped<ServicioReporteSolicitudes>();
builder.Services.AddScoped<ServicioReporteTarjetas>();
builder.Services.AddScoped<ServicioConsultaAuditoria>();

var app = builder.Build();

// Paso único de arranque (RD-09). El servidor web y crear-admin aplican las migraciones pendientes: con un clon
// nuevo crean la base de datos desde cero; si ya está al día, no hacen nada. Los procesos auxiliares
// (encolar-prueba, enviar-correos) no migran: solo comprueban que la base esté al día (ver PreparacionBaseDatos).
var esProcesoAuxiliar = args.Length > 0 && args[0] is "encolar-prueba" or "enviar-correos";
try
{
    using var alcanceMigracion = app.Services.CreateScope();
    var contextoInicial = alcanceMigracion.ServiceProvider.GetRequiredService<ContextoDatos>();

    if (esProcesoAuxiliar)
    {
        if (!PreparacionBaseDatos.EstaAlDia(contextoInicial))
        {
            Console.WriteLine("La base de datos todavía no está preparada. Inicia primero la aplicación (dotnet run o docker compose up).");
            Environment.ExitCode = 1;
            return;
        }
    }
    else if (args.Length > 0 && args[0] == "crear-admin")
        contextoInicial.Database.Migrate();
    else
        PreparacionBaseDatos.PrepararAlIniciarServidor(contextoInicial);
}
catch (Exception)
{
    // RD-08: no se muestran trazas ni consultas.
    Console.WriteLine("No se pudo preparar la base de datos. Verifica que el archivo no esté en uso y que haya permisos de escritura.");
    Environment.ExitCode = 1;
    return;
}

// Comando de desarrollo: dotnet run -- encolar-prueba <destinatario>
// Encola un correo de prueba y termina sin levantar el servidor web.
// Solo sirve para probar la cola y el enviador; la lógica vive en ColaCorreo.
if (args.Length > 0 && args[0] == "encolar-prueba")
{
    if (args.Length < 2)
    {
        Console.WriteLine("Uso: dotnet run -- encolar-prueba <destinatario>");
        Environment.ExitCode = 1;
        return;
    }

    using var alcance = app.Services.CreateScope();
    var cola = alcance.ServiceProvider.GetRequiredService<IColaCorreo>();
    var reloj = alcance.ServiceProvider.GetRequiredService<IReloj>();

    try
    {
        var resultado = await cola.EncolarAsync(
            args[1],
            "Correo de prueba de Tracking Tiger",
            $"Este es un correo de prueba de la cola. Encolado el {reloj.AhoraUtc:yyyy-MM-dd HH:mm:ss} UTC.");

        Console.WriteLine(resultado.Exito
            ? $"{resultado.Mensaje} Id: {resultado.CorreoId}"
            : $"Rechazado: {resultado.Mensaje}");
        Environment.ExitCode = resultado.Exito ? 0 : 1;
    }
    catch (Exception)
    {
        // RD-08: no se muestran trazas ni consultas.
        Console.WriteLine("No se pudo encolar el correo. Verifica que la base de datos esté creada y migrada.");
        Environment.ExitCode = 1;
    }

    return;
}

// Proceso independiente de envío (RF-NOT-09): dotnet run -- enviar-correos
// Envía los correos pendientes y termina sin levantar el servidor web. La lógica vive en ProcesadorColaCorreo.
if (args.Length > 0 && args[0] == "enviar-correos")
{
    using var alcance = app.Services.CreateScope();
    var procesador = alcance.ServiceProvider.GetRequiredService<ProcesadorColaCorreo>();

    // RF-NOT-12: un solo envío a la vez, aunque se ejecute a mano mientras corre el proceso periódico.
    // El archivo queda abierto en exclusiva hasta que este envío termina.
    FileStream candado;
    try
    {
        candado = new FileStream(rutaBaseDatos + ".envio.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    catch (IOException)
    {
        Console.WriteLine("Ya hay otro envío de correos en curso. Vuelve a ejecutarlo en unos segundos.");
        Environment.ExitCode = 1;
        return;
    }

    using var candadoAbierto = candado;

    try
    {
        var resultado = await procesador.ProcesarPendientesAsync();

        foreach (var aviso in resultado.Avisos)
            Console.WriteLine(aviso);
        Console.WriteLine(resultado.Mensaje);
        Environment.ExitCode = resultado.Exito ? 0 : 1;
    }
    catch (Exception)
    {
        // RD-08: no se muestran trazas, consultas ni datos del servidor.
        Console.WriteLine("No se pudo completar el envío de correos. Revisa la configuración SMTP y la conexión.");
        Environment.ExitCode = 1;
    }

    return;
}

// Comando crear-admin (RF-CA-04): dotnet run -- crear-admin
// Crea el primer Administrador desde ADMIN_CORREO_INICIAL y ADMIN_CLAVE_INICIAL y termina sin levantar
// el servidor web. La lógica vive en ServicioAdministradorInicial.
if (args.Length > 0 && args[0] == "crear-admin")
{
    using var alcance = app.Services.CreateScope();
    var servicio = alcance.ServiceProvider.GetRequiredService<ServicioAdministradorInicial>();

    try
    {
        var resultado = await servicio.CrearAsync();
        Console.WriteLine(resultado.Mensaje);
        Environment.ExitCode = resultado.Exito ? 0 : 1;
    }
    catch (Exception)
    {
        // RD-08: no se muestran trazas, consultas ni datos.
        Console.WriteLine("No se pudo crear el Administrador inicial. Verifica la base de datos e inténtalo de nuevo.");
        Environment.ExitCode = 1;
    }

    return;
}

// Manejo global de errores (RD-08): se aplica también en Development, así el cliente
// nunca ve la página de excepciones de desarrollo. La lógica está en ManejadorErroresGlobal.
app.UseExceptionHandler(_ => { });

// Interfaz web sencilla para probar la API (wwwroot/index.html): http://localhost:5000/. Solo arma peticiones;
// las reglas y los permisos siguen en el servidor (RD-02, RD-06).
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
