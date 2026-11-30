# ADR 0002: Cada módulo con sus propias capas

**Estado:** Aceptada. **Fecha:** 2026-11-29.

## Contexto

Cada pieza del Core (Control de acceso, Correo, Documentos, Notificaciones, Permisos, Reportes, Auditoría) y el
módulo Tarjetas tenían todos sus archivos en una sola carpeta: controladores, servicios, entidades y clases
técnicas (SMTP, SeaweedFS, hash de contraseñas) mezclados. En clase se observó que cada módulo debe tener sus
propias capas. Con todo mezclado, no se ve a simple vista qué es regla de negocio y qué es detalle técnico
(RD-01, RD-02).

## Decisión

Dentro de cada módulo hay una carpeta, y un namespace, por capa:

- **Api:** controladores HTTP y cuerpos de las peticiones. Solo traducen HTTP ↔ servicio.
- **Aplicacion:** servicios con las reglas de cada caso de uso, sus resultados y las interfaces que necesitan
  (por ejemplo `IEnviadorCorreo`, `IAlmacenDocumentos`, `IProveedorTasaCambio`).
- **Dominio:** entidades, estados, máquinas de estados y reglas puras. No usa EF Core, ASP.NET Core ni la base.
- **Infraestructura:** implementaciones técnicas de esas interfaces (`EnviadorSmtp`, `AlmacenSeaweedFs`,
  `ProveedorTasaExchangeRate`, `HasherContrasenasPbkdf2`) y los mapeos de EF Core del negocio.

Las dependencias van en un solo sentido: Api → Aplicacion → Dominio, e Infraestructura → Aplicacion y Dominio.
`Comun` (reloj único), `Persistencia` (`ContextoDatos`) y `Web` (errores globales) son compartidas.
La prueba `tests/TrackingTiger.Pruebas/Arquitectura/CapasPruebas.cs` falla si alguien rompe estas reglas.

## Alternativas

- **Un proyecto .csproj por capa y por módulo** (por ejemplo `Core.ControlAcceso.Domain`): el compilador
  impediría las dependencias prohibidas, pero serían unos 30 proyectos y cambiaría cómo se compila, se prueba
  y se empaqueta en Docker a pocos días de la entrega. Se descartó por riesgo. Las mismas reglas las comprueba
  `CapasPruebas` en cada `dotnet test`.
- **Dejarlo como estaba:** no cumple la observación hecha en clase.

## Consecuencias

- Cambiaron las carpetas y los namespaces, no el comportamiento: las mismas pruebas pasan y no hizo falta
  ninguna migración nueva (las tablas no cambiaron).
- Los servicios de Aplicacion usan `ContextoDatos` directamente, sin repositorios propios: EF Core ya cumple
  ese papel y agregar repositorios no cambiaría ninguna regla.
- Una clase nueva se crea en la capa que le corresponde; si la pone en otra, `CapasPruebas` lo detecta.
