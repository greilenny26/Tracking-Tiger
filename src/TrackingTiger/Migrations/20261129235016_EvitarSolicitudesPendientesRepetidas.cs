using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tracking_Tiger.Migrations
{
    /// <inheritdoc />
    public partial class EvitarSolicitudesPendientesRepetidas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // H-03: una base que ya tenga solicitudes Pendientes repetidas no podría crear el índice. Se conserva la
            // primera de cada grupo y las demás se cierran como rechazadas, con un motivo que lo explica.
            migrationBuilder.Sql("""
                UPDATE "SolicitudesPermiso"
                SET "Estado" = 'Rechazada',
                    "MotivoRechazo" = 'Solicitud repetida: se conservó la primera pendiente (H-03).',
                    "FechaResolucion" = strftime('%Y-%m-%d %H:%M:%f', 'now')
                WHERE "Estado" = 'Pendiente'
                  AND "Id" NOT IN (
                      SELECT MIN("Id") FROM "SolicitudesPermiso"
                      WHERE "Estado" = 'Pendiente'
                      GROUP BY "SolicitanteId", "PermisoSolicitado");
                """);

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesPermiso_PendienteUnica",
                table: "SolicitudesPermiso",
                columns: new[] { "SolicitanteId", "PermisoSolicitado" },
                unique: true,
                filter: "\"Estado\" = 'Pendiente'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SolicitudesPermiso_PendienteUnica",
                table: "SolicitudesPermiso");
        }
    }
}
