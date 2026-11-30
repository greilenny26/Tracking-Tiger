using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using Tracking_Tiger.Core.ControlAcceso.Api;
using Tracking_Tiger.Core.ControlAcceso.Aplicacion;

namespace TrackingTiger.Pruebas.Auditoria;

// A-20a (RF-AUD-07, RD-06): el filtro de autorización, el mismo que corre en cada petición, rechaza la consulta
// del historial a un Estándar aunque la petición se construya a mano. No levanta la aplicación (RD-12).
public sealed class ConsultaSoloAdministradorPruebas : IDisposable
{
    private readonly BaseEnMemoria _base = new();

    public void Dispose() => _base.Dispose();

    [Fact]
    public async Task ConsultarHistorial_ComoEstandar_SeRechazaCon403()
    {
        // Preparar
        var ana = await _base.CrearEstandarAsync("ana");
        var contexto = ContextoDeConsulta(ana);

        // Actuar
        await Filtro().OnAuthorizationAsync(contexto);

        // Verificar
        var rechazo = Assert.IsType<ObjectResult>(contexto.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, rechazo.StatusCode);
    }

    [Fact]
    public async Task ConsultarHistorial_ComoAdministrador_PasaElFiltro()
    {
        // Preparar
        var admin = await _base.CrearAdministradorAsync("admin");
        var contexto = ContextoDeConsulta(admin);

        // Actuar
        await Filtro().OnAuthorizationAsync(contexto);

        // Verificar
        Assert.Null(contexto.Result);
    }

    [Fact]
    public async Task ConsultarHistorial_SinSesion_PideAutenticarse()
    {
        // Preparar
        var contexto = ContextoDeConsulta(usuarioId: null);

        // Actuar
        await Filtro().OnAuthorizationAsync(contexto);

        // Verificar
        Assert.IsType<ChallengeResult>(contexto.Result);
    }

    private FiltroAutorizacionOperaciones Filtro() =>
        new(_base.Contexto, NullLogger<FiltroAutorizacionOperaciones>.Instance, _base.Reloj);

    // Una petición a GET /api/auditoria: el endpoint declara la operación ConsultarAuditoria, como en el controlador.
    private static AuthorizationFilterContext ContextoDeConsulta(int? usuarioId)
    {
        var identidad = usuarioId is null
            ? new ClaimsIdentity()
            : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, usuarioId.Value.ToString())], "Sesion");
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(identidad) };
        var accion = new ActionDescriptor { EndpointMetadata = [new OperacionAttribute(CatalogoOperaciones.ConsultarAuditoria)] };

        return new AuthorizationFilterContext(new ActionContext(http, new RouteData(), accion), []);
    }
}
