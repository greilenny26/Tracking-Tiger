using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Tracking_Tiger.Core.Auditoria.Dominio;
using Tracking_Tiger.Core.ControlAcceso.Dominio;
using Tracking_Tiger.Core.Correo.Dominio;
using Tracking_Tiger.Core.Documentos.Dominio;
using Tracking_Tiger.Core.Notificaciones.Dominio;
using Tracking_Tiger.Core.Permisos.Dominio;

namespace Tracking_Tiger.Core.Persistencia;

// Contexto de base de datos del sistema.
public class ContextoDatos : DbContext
{
    public ContextoDatos(DbContextOptions<ContextoDatos> opciones)
        : base(opciones)
    {
    }

    public DbSet<CorreoEnCola> CorreosEnCola => Set<CorreoEnCola>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<TokenActivacion> TokensActivacion => Set<TokenActivacion>();
    public DbSet<SesionUsuario> SesionesUsuario => Set<SesionUsuario>();
    public DbSet<CodigoRecuperacion> CodigosRecuperacion => Set<CodigoRecuperacion>();
    public DbSet<SolicitudPermiso> SolicitudesPermiso => Set<SolicitudPermiso>();
    public DbSet<PermisoOtorgado> PermisosOtorgados => Set<PermisoOtorgado>();
    public DbSet<Documento> Documentos => Set<Documento>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<RegistroAuditoria> RegistrosAuditoria => Set<RegistroAuditoria>();

    // RF-AUD-06: la auditoría solo admite agregar. Cambiar o borrar un registro se rechaza antes de guardar.
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RechazarCambiosEnAuditoria();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RechazarCambiosEnAuditoria();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    // RD-11: toda fecha del sistema está en UTC. SQLite guarda texto sin zona horaria, así que al leerla
    // se marca como UTC: lo recién creado y lo leído de la base se muestran igual (terminan en "Z").
    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        configuracion.Properties<DateTime>().HaveConversion<ConvertidorFechaUtc>();
    }

    private sealed class ConvertidorFechaUtc() : ValueConverter<DateTime, DateTime>(
        fecha => fecha,
        fecha => DateTime.SpecifyKind(fecha, DateTimeKind.Utc));

    private void RechazarCambiosEnAuditoria()
    {
        if (ChangeTracker.Entries<RegistroAuditoria>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("El registro de auditoría no se puede modificar ni eliminar.");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // RD-03: el módulo de negocio registra sus entidades con su propia IEntityTypeConfiguration<T>.
        // El Core las aplica sin nombrarlas: si se elimina el negocio, el Core sigue compilando y ejecutándose.
        // El negocio lee y escribe sus entidades con contexto.Set<T>().
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ContextoDatos).Assembly);

        modelBuilder.Entity<CorreoEnCola>(correo =>
        {
            correo.ToTable("CorreosEnCola");
            correo.HasKey(c => c.Id);
            correo.Property(c => c.Destinatario).IsRequired().HasMaxLength(320);
            correo.Property(c => c.Asunto).IsRequired().HasMaxLength(200);
            correo.Property(c => c.Cuerpo).IsRequired();
            correo.Property(c => c.Estado).IsRequired().HasConversion<string>().HasMaxLength(20);
            correo.Property(c => c.Intentos).IsRequired();
            correo.Property(c => c.FechaCreacion).IsRequired();
            correo.Property(c => c.UltimoError).HasMaxLength(1000);
            correo.HasIndex(c => c.Estado);
        });

        modelBuilder.Entity<Usuario>(usuario =>
        {
            usuario.ToTable("Usuarios");
            usuario.HasKey(u => u.Id);
            usuario.Property(u => u.Nombre).IsRequired().HasMaxLength(100);
            usuario.Property(u => u.Correo).IsRequired().HasMaxLength(320);
            usuario.Property(u => u.HashContrasena).IsRequired();
            usuario.Property(u => u.Activo).IsRequired();
            // A-09d: el estado y el rol son tokens de concurrencia: dos administradores que cambian al mismo usuario
            // a la vez no pueden pisarse ni dejar dos registros de auditoría (ServicioAdministracionUsuarios repite).
            usuario.Property(u => u.Desactivado).IsRequired().HasDefaultValue(false).IsConcurrencyToken();
            usuario.Property(u => u.IntentosFallidos).IsRequired().HasDefaultValue(0);
            usuario.Property(u => u.BloqueadoHasta);
            // RF-CA-04: se guarda como texto ("Administrador" / "Estandar"), legible en DB Browser.
            usuario.Property(u => u.Rol).IsRequired().HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            usuario.Property(u => u.FechaCreacion).IsRequired();
            // RF-CA-01: la base rechaza un segundo usuario con el mismo correo.
            usuario.HasIndex(u => u.Correo).IsUnique();
        });

        modelBuilder.Entity<TokenActivacion>(token =>
        {
            token.ToTable("TokensActivacion");
            token.HasKey(t => t.Id);
            token.Property(t => t.TokenHash).IsRequired().HasMaxLength(64);
            token.Property(t => t.FechaEmision).IsRequired();
            token.Property(t => t.FechaVencimiento).IsRequired();
            token.Property(t => t.Usado).IsRequired();
            token.Property(t => t.Invalidado).IsRequired();
            // La activación busca el token por su hash.
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasOne(t => t.Usuario)
                .WithMany()
                .HasForeignKey(t => t.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SesionUsuario>(sesion =>
        {
            sesion.ToTable("SesionesUsuario");
            sesion.HasKey(s => s.Id);
            sesion.Property(s => s.TokenHash).IsRequired().HasMaxLength(64);
            sesion.Property(s => s.FechaEmision).IsRequired();
            sesion.Property(s => s.FechaVencimiento).IsRequired();
            sesion.Property(s => s.Revocada).IsRequired().HasDefaultValue(false);
            // Cada petición autenticada busca la sesión por el hash de su token.
            sesion.HasIndex(s => s.TokenHash).IsUnique();
            sesion.HasOne(s => s.Usuario)
                .WithMany()
                .HasForeignKey(s => s.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CodigoRecuperacion>(codigo =>
        {
            codigo.ToTable("CodigosRecuperacion");
            codigo.HasKey(c => c.Id);
            codigo.Property(c => c.CodigoHash).IsRequired().HasMaxLength(64);
            codigo.Property(c => c.FechaEmision).IsRequired();
            codigo.Property(c => c.FechaVencimiento).IsRequired();
            codigo.Property(c => c.Usado).IsRequired().HasDefaultValue(false);
            // La recuperación busca el código por su hash (SHA-256 de 32 bytes aleatorios).
            codigo.HasIndex(c => c.CodigoHash);
            codigo.HasOne(c => c.Usuario)
                .WithMany()
                .HasForeignKey(c => c.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SolicitudPermiso>(solicitud =>
        {
            solicitud.ToTable("SolicitudesPermiso");
            solicitud.HasKey(s => s.Id);
            solicitud.Property(s => s.PermisoSolicitado).IsRequired().HasMaxLength(50);
            // El estado se guarda como texto ("Pendiente", "Aplicada"…), legible en DB Browser.
            // H-01: token de concurrencia. Al guardar se exige que el estado siga siendo el que se leyó;
            // si otra petición lo cambió, el guardado falla y ServicioSolicitudesPermiso repite la operación.
            solicitud.Property(s => s.Estado).IsRequired().HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            solicitud.Property(s => s.MotivoRechazo).HasMaxLength(500);
            solicitud.Property(s => s.FechaCreacion).IsRequired();
            // RF-GP-02: el Administrador consulta por estado; cada usuario consulta las suyas.
            solicitud.HasIndex(s => s.Estado);
            solicitud.HasIndex(s => s.SolicitanteId);
            // H-03: la base impide dos solicitudes Pendientes del mismo permiso para el mismo usuario, aunque lleguen
            // al mismo tiempo. ServicioSolicitudesPermiso.CrearAsync repite la operación y responde «ya pendiente».
            solicitud.HasIndex(s => new { s.SolicitanteId, s.PermisoSolicitado })
                .IsUnique()
                .HasFilter("\"Estado\" = 'Pendiente'")
                .HasDatabaseName("IX_SolicitudesPermiso_PendienteUnica");
            // Restrict: una solicitud es historial; borrar un usuario no debe borrarla en silencio.
            solicitud.HasOne<Usuario>().WithMany().HasForeignKey(s => s.SolicitanteId).OnDelete(DeleteBehavior.Restrict);
            solicitud.HasOne<Usuario>().WithMany().HasForeignKey(s => s.AprobadorId).OnDelete(DeleteBehavior.Restrict);
            solicitud.HasOne<Usuario>().WithMany().HasForeignKey(s => s.RechazadaPorId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PermisoOtorgado>(permiso =>
        {
            permiso.ToTable("PermisosOtorgados");
            permiso.HasKey(p => p.Id);
            permiso.Property(p => p.Operacion).IsRequired().HasMaxLength(50);
            permiso.Property(p => p.FechaOtorgamiento).IsRequired();
            permiso.Property(p => p.FechaVencimiento).IsRequired();
            // RF-GP-05: en cada petición el filtro busca un permiso vigente por usuario y operación.
            permiso.HasIndex(p => new { p.UsuarioId, p.Operacion });
            permiso.HasOne<Usuario>().WithMany().HasForeignKey(p => p.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            permiso.HasOne<SolicitudPermiso>().WithMany().HasForeignKey(p => p.SolicitudId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Documento>(documento =>
        {
            documento.ToTable("Documentos");
            documento.HasKey(d => d.Id);
            documento.Property(d => d.Nombre).IsRequired().HasMaxLength(255);
            documento.Property(d => d.Tipo).IsRequired().HasMaxLength(100);
            documento.Property(d => d.Tamano).IsRequired();
            documento.Property(d => d.FechaSubida).IsRequired();
            documento.Property(d => d.RutaAlmacenamiento).IsRequired().HasMaxLength(200);
            // A-09d: token de concurrencia, para que dos eliminaciones simultáneas no dejen dos registros de auditoría.
            documento.Property(d => d.Eliminado).IsRequired().HasDefaultValue(false).IsConcurrencyToken();
            documento.Property(d => d.FechaEliminacion);
            // RF-DOC-02: cada usuario lista los suyos.
            documento.HasIndex(d => d.UsuarioId);
            // Restrict: el documento es historial de quien lo subió; borrar el usuario no debe borrarlo en silencio.
            documento.HasOne<Usuario>().WithMany().HasForeignKey(d => d.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Notificacion>(notificacion =>
        {
            notificacion.ToTable("Notificaciones");
            notificacion.HasKey(n => n.Id);
            notificacion.Property(n => n.Tipo).IsRequired().HasMaxLength(Notificacion.LargoMaximoTipo);
            notificacion.Property(n => n.Mensaje).IsRequired().HasMaxLength(Notificacion.LargoMaximoMensaje);
            notificacion.Property(n => n.Leida).IsRequired();
            notificacion.Property(n => n.Fecha).IsRequired();
            // RF-NOT-04: cada usuario consulta las suyas.
            notificacion.HasIndex(n => n.DestinatarioId);
            // Restrict: borrar el usuario no debe borrar su historial en silencio.
            notificacion.HasOne<Usuario>().WithMany().HasForeignKey(n => n.DestinatarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RegistroAuditoria>(registro =>
        {
            registro.ToTable("RegistrosAuditoria");
            registro.HasKey(r => r.Id);
            registro.Property(r => r.Accion).IsRequired().HasMaxLength(RegistroAuditoria.LargoMaximoAccion);
            registro.Property(r => r.Entidad).IsRequired().HasMaxLength(RegistroAuditoria.LargoMaximoEntidad);
            registro.Property(r => r.EntidadId).IsRequired();
            registro.Property(r => r.Fecha).IsRequired();
            registro.Property(r => r.ValorAnterior).IsRequired().HasMaxLength(RegistroAuditoria.LargoMaximoValor);
            registro.Property(r => r.ValorNuevo).IsRequired().HasMaxLength(RegistroAuditoria.LargoMaximoValor);
            // RF-AUD-07: se filtra por usuario, por entidad y por fecha.
            registro.HasIndex(r => r.UsuarioId);
            registro.HasIndex(r => r.Entidad);
            registro.HasIndex(r => r.Fecha);
            // Restrict: borrar un usuario no debe borrar lo que hizo.
            registro.HasOne<Usuario>().WithMany().HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        // RF-NOT-07: los usuarios que ya existían quedan con el correo activado.
        modelBuilder.Entity<Usuario>().Property(u => u.NotificacionesPorCorreo).IsRequired().HasDefaultValue(true);
    }
}
