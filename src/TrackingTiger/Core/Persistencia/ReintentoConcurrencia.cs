using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Tracking_Tiger.Core.Persistencia;

// Dos peticiones simultáneas pueden leer el mismo estado y querer cambiarlo las dos (H-01, H-02, H-03).
// La base acepta solo el primer guardado: el segundo falla por el token de concurrencia (el estado ya no es
// el que leyó) o por un índice único. Entonces se descartan sus cambios en memoria y la operación se repite
// desde cero: al leer otra vez ve el estado nuevo y lo trata con sus propias reglas.
public static class ReintentoConcurrencia
{
    public const int MaximoIntentos = 5;

    // SQLITE_CONSTRAINT_UNIQUE: se violó un índice único.
    private const int ErrorIndiceUnico = 2067;

    // siSeAgota da la respuesta cuando todos los intentos chocaron con otra petición.
    public static async Task<T> EjecutarAsync<T>(ContextoDatos contexto, Func<Task<T>> operacion, Func<T> siSeAgota)
    {
        for (var intento = 1; ; intento++)
        {
            try
            {
                return await operacion();
            }
            catch (DbUpdateException error) when (EsConflicto(error))
            {
                contexto.ChangeTracker.Clear();
                if (intento == MaximoIntentos)
                    return siSeAgota();
            }
        }
    }

    private static bool EsConflicto(DbUpdateException error) =>
        error is DbUpdateConcurrencyException
        || error.InnerException is SqliteException { SqliteExtendedErrorCode: ErrorIndiceUnico };
}
