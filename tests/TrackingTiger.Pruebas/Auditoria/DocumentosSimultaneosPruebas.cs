using System.Text;
using Microsoft.EntityFrameworkCore;
using Tracking_Tiger.Core.Auditoria.Dominio;
using Tracking_Tiger.Core.Documentos.Aplicacion;

namespace TrackingTiger.Pruebas.Auditoria;

// A-09d (RF-AUD-03): dos eliminaciones simultáneas del mismo documento dejan un solo registro.
// La otra petición se simula con BaseEnMemoria.Simultaneo: guarda su cambio justo antes que esta.
public sealed class DocumentosSimultaneosPruebas : IDisposable
{
    private readonly BaseEnMemoria _base = new();

    public void Dispose() => _base.Dispose();

    [Fact]
    public async Task EliminarMientrasOtraPeticionLoElimina_NoDejaUnSegundoRegistro()
    {
        // Preparar
        var ana = await _base.CrearEstandarAsync("ana");
        var documentos = new ServicioDocumentos(_base.Contexto, _base.Reloj, new AlmacenVacio());
        await documentos.SubirAsync(ana, "contrato.txt", "text/plain", 3, new MemoryStream(Encoding.UTF8.GetBytes("abc")));
        var id = await _base.Contexto.Documentos.Select(d => d.Id).SingleAsync();
        _base.Contexto.ChangeTracker.Clear();
        _base.Simultaneo.Programar(c => c.Database.ExecuteSqlAsync($"UPDATE Documentos SET Eliminado = 1 WHERE Id = {id}"));

        // Actuar
        var resultado = await documentos.EliminarAsync(id, ana);

        // Verificar
        Assert.Equal(EstadoOperacionDocumento.NoEncontrado, resultado.Estado);
        Assert.Empty(await _base.Contexto.RegistrosAuditoria.Where(r => r.Accion == AccionesAuditadas.EliminarDocumento).ToListAsync());
    }

    private sealed class AlmacenVacio : IAlmacenDocumentos
    {
        public Task GuardarAsync(string ruta, Stream contenido, string tipo, CancellationToken cancelacion = default) => Task.CompletedTask;

        public Task<Stream?> AbrirAsync(string ruta, CancellationToken cancelacion = default) => Task.FromResult<Stream?>(null);
    }
}
