using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.Correo.Aplicacion;

namespace TrackingTiger.Pruebas.Correo;

// H-06 (RD-07, criterio C-11): la cola rechaza un destinatario que no es una dirección de correo válida.
public sealed class DestinatarioInvalidoPruebas : IDisposable
{
    private readonly BaseEnMemoria _base = new();

    public void Dispose() => _base.Dispose();

    [Theory]
    [InlineData("no-es-un-correo")]
    [InlineData("a@")]
    [InlineData("@@@")]
    [InlineData("uno@prueba.local, dos@prueba.local")]
    public async Task Encolar_DestinatarioInvalido_SeRechazaSinCrearCorreo(string destinatario)
    {
        // Preparar
        var cola = new ColaCorreo(_base.Contexto, _base.Reloj);

        // Actuar
        var alEncolar = await cola.EncolarAsync(destinatario, "Asunto", "Cuerpo");
        var alAgregar = cola.Agregar(destinatario, "Asunto", "Cuerpo");
        await _base.Contexto.SaveChangesAsync();

        // Verificar
        Assert.False(alEncolar.Exito);
        Assert.False(alAgregar.Exito);
        Assert.Empty(await _base.Contexto.CorreosEnCola.ToListAsync());
    }
}
