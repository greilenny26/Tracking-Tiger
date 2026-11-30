using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.Correo.Aplicacion;
using Tracking_Tiger.Core.Correo.Dominio;
using Tracking_Tiger.Core.Correo.Infraestructura;

namespace TrackingTiger.Pruebas.Correo;

// H-05 (RF-NOT-10, criterio C-05a): un error de configuración no es un fallo del correo y no gasta sus intentos.
// Usa el enviador real: el remitente se revisa antes de conectar, así que no hace falta un servidor.
public sealed class ErrorDeConfiguracionPruebas : IDisposable
{
    private readonly BaseEnMemoria _base = new();

    public void Dispose() => _base.Dispose();

    [Fact]
    public async Task RemitenteInvalido_NoSumaIntentos_YElCorreoSiguePendiente()
    {
        // Preparar
        await new ColaCorreo(_base.Contexto, _base.Reloj).EncolarAsync("ana@prueba.local", "Asunto", "Cuerpo");
        var variables = new Dictionary<string, string>
        {
            [ConfiguracionSmtp.VariableHost] = "smtp.prueba.local",
            [ConfiguracionSmtp.VariableUsuario] = "usuario@prueba.local",
            [ConfiguracionSmtp.VariableClave] = "valor-de-prueba",
            [ConfiguracionSmtp.VariableRemitente] = "remitente mal escrito"
        };
        var procesador = new ProcesadorColaCorreo(_base.Contexto, new EnviadorSmtp(), _base.Reloj, variables.GetValueOrDefault);

        // Actuar: tantas ejecuciones como intentos permitidos.
        ResultadoProcesarCola? resultado = null;
        for (var i = 0; i < ProcesadorColaCorreo.MaximoIntentos; i++)
            resultado = await procesador.ProcesarPendientesAsync();

        // Verificar
        Assert.False(resultado!.Exito);
        Assert.Contains(ConfiguracionSmtp.VariableRemitente, resultado.Mensaje);
        _base.Contexto.ChangeTracker.Clear();
        var correo = await _base.Contexto.CorreosEnCola.SingleAsync();
        Assert.Equal(EstadoCorreo.Pendiente, correo.Estado);
        Assert.Equal(0, correo.Intentos);
    }
}
