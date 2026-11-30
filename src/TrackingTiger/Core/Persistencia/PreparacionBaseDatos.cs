using Microsoft.EntityFrameworkCore;

namespace Tracking_Tiger.Core.Persistencia;

// RD-09: prepara la base de datos al arrancar, sin que un proceso cortado deje la aplicación sin poder iniciar.
//
// EF Core toma un candado (tabla __EFMigrationsLock) mientras aplica migraciones. Si el proceso se corta en ese
// momento (por ejemplo, docker compose down), el candado queda tomado y el siguiente Migrate() espera para siempre.
// Por eso solo el servidor y crear-admin migran, y el servidor libera al arrancar un candado que haya quedado.
public static class PreparacionBaseDatos
{
    private const string TablaCandado = "__EFMigrationsLock";

    // Servidor web: al arrancar no hay ninguna migración en curso (los procesos auxiliares no migran), así que
    // un candado que exista es de un proceso que se cortó. Se libera y se aplican las migraciones pendientes.
    public static void PrepararAlIniciarServidor(ContextoDatos contexto)
    {
        LiberarCandadoAbandonado(contexto);
        contexto.Database.Migrate();
    }

    // Procesos auxiliares (enviar-correos, encolar-prueba): no migran, porque los corta docker compose down en
    // cualquier momento y dejarían el candado tomado. Solo comprueban que la base esté al día.
    public static bool EstaAlDia(ContextoDatos contexto) => !contexto.Database.GetPendingMigrations().Any();

    // Devuelve cuántos candados se liberaron. Si la tabla aún no existe (base nueva), no hace nada.
    public static int LiberarCandadoAbandonado(ContextoDatos contexto)
    {
        var existe = contexto.Database
            .SqlQueryRaw<int>($"SELECT COUNT(*) AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name = '{TablaCandado}'")
            .AsEnumerable()
            .Single() > 0;

        return existe ? contexto.Database.ExecuteSqlRaw($"DELETE FROM \"{TablaCandado}\"") : 0;
    }
}
