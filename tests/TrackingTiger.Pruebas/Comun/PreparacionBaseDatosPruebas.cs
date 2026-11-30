using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.Persistencia;

namespace TrackingTiger.Pruebas.Comun;

// RD-09 (Asignación 4, criterio A-24): si docker compose down corta un proceso mientras migra, el candado de
// migraciones de EF Core queda tomado y el siguiente arranque esperaría para siempre. El servidor lo libera.
public sealed class PreparacionBaseDatosPruebas : IDisposable
{
    private readonly BaseEnMemoria _base = new();

    public void Dispose() => _base.Dispose();

    [Fact]
    public void CandadoQueQuedoTomado_SeLiberaAlIniciarElServidor()
    {
        // Preparar: el candado que deja un proceso cortado a mitad de una migración.
        _base.Contexto.Database.ExecuteSqlRaw(
            "CREATE TABLE \"__EFMigrationsLock\" (\"Id\" INTEGER NOT NULL PRIMARY KEY, \"Timestamp\" TEXT NOT NULL)");
        _base.Contexto.Database.ExecuteSqlRaw(
            "INSERT INTO \"__EFMigrationsLock\" VALUES (1, '2026-11-30 02:08:59.1234567+00:00')");

        // Actuar
        var liberados = PreparacionBaseDatos.LiberarCandadoAbandonado(_base.Contexto);

        // Verificar
        Assert.Equal(1, liberados);
        Assert.Equal(0, _base.Contexto.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM \"__EFMigrationsLock\"").AsEnumerable().Single());
    }

    [Fact]
    public void BaseNueva_SinTablaDeCandado_NoFalla()
    {
        // Actuar
        var liberados = PreparacionBaseDatos.LiberarCandadoAbandonado(_base.Contexto);

        // Verificar
        Assert.Equal(0, liberados);
    }
}
