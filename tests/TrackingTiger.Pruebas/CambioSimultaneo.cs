using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace TrackingTiger.Pruebas;

// Simula otra petición que guarda su cambio justo antes que la operación probada: entre que la operación
// lee los datos y los guarda (H-01, H-02, H-03). Se ejecuta una sola vez, en el siguiente guardado.
public sealed class CambioSimultaneo : SaveChangesInterceptor
{
    private Func<DbContext, Task>? _cambio;

    public void Programar(Func<DbContext, Task> cambio) => _cambio = cambio;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData datos,
        InterceptionResult<int> resultado, CancellationToken cancelacion = default)
    {
        var cambio = _cambio;
        _cambio = null;
        if (cambio is not null)
            await cambio(datos.Context!);

        return resultado;
    }
}
