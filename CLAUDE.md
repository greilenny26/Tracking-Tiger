# Contexto del agente: Tracking Tiger

El agente que se usa en este repositorio es Claude Code; este es su archivo de contexto.

## Propósito
Sistema antifraude para tarjetas de débito y crédito, proyecto de Programación III (ITLA).
Tiene un **Core** común (control de acceso, gestión de permisos, documentos, notificaciones,
cola de correos, reportes) y un **módulo de negocio** (Tarjetas, con su máquina de estados).

## Lenguaje y framework
- C# sobre .NET 10 (`net10.0`), ASP.NET Core Web API.
- EF Core + SQLite. MailKit para SMTP. xUnit para las pruebas.
- Docker Compose para levantarlo; SeaweedFS guarda los archivos.

## Cómo correr
Desde la raíz del repositorio. `.env` lo crea la persona copiando `.env.example`:

```
docker compose up --build
```

La API responde en `http://localhost:5000`. Sin Docker: ver la sección «Ejecutar» del README.

## Cómo probar
```
dotnet test
```
No necesita variables de entorno ni la aplicación levantada. Las peticiones manuales están en `docs/pruebas.http`.

## Estructura
- `src/TrackingTiger/Core/<Pieza>/<Capa>/`: una carpeta por pieza del Core y, dentro, una por capa: `Api`,
  `Aplicacion`, `Dominio` e `Infraestructura` (ver `docs/adr/0002-capas-por-modulo.md`). Lo mismo en `Negocio/Tarjetas/`.
  `Comun`, `Persistencia` y `Web` son compartidas y no tienen capas.
- Dependencias permitidas: Api → Aplicacion → Dominio; Infraestructura → Aplicacion y Dominio. El Dominio no usa
  EF Core, ASP.NET Core ni la base de datos. Toda clase nueva va en la capa que le corresponde, con el namespace
  de su carpeta. `Arquitectura/CapasPruebas.cs` lo comprueba en cada `dotnet test`.
- `src/TrackingTiger/Negocio/Tarjetas/`: módulo de negocio. El Core NUNCA referencia a Negocio (RD-03).
- `src/TrackingTiger/Migrations/`: migraciones de EF Core, se aplican solas al iniciar.
- `tests/TrackingTiger.Pruebas/`: pruebas, una carpeta por pieza.
- `docs/requisitos/`: requisitos exactos. Léelos antes de implementar.

## Convenciones de código
- Clases, métodos, propiedades, mensajes al usuario y comentarios en español.
- La lógica de negocio no va en los controladores (RD-02).
- Quién puede ejecutar cada operación se declara solo en `Core/ControlAcceso/Aplicacion/CatalogoOperaciones.cs`
  y se valida en el servidor (RF-CA-05, RD-06).
- El id del usuario sale siempre de la sesión, nunca de la petición.
- Toda fecha se toma de `IReloj`, en UTC (RD-11). Al leerla de la base también sale en UTC: no quitar el
  conversor de `ContextoDatos.ConfigureConventions` y probar las fechas después de leerlas, no solo al crearlas.
- Toda entrada externa se valida (RD-07). Los errores no exponen trazas, rutas ni consultas (RD-08).
- Contraseñas con hash y sal. De los tokens (activación, recuperación, sesión) se guarda solo el hash.
- Respuestas idénticas exista o no el correo (activación, recuperación); mismo mensaje en login fallido.
- Los correos nunca se envían dentro de la operación: se registran en `CorreoEnCola` y los envía un proceso aparte.
- Toda operación que lee un estado y después lo cambia debe resistir dos peticiones simultáneas (H-01): el estado
  es token de concurrencia (o hay un índice único) y la operación usa `ReintentoConcurrencia`. Se prueba con
  `BaseEnMemoria.Simultaneo`, que simula la otra petición entre la lectura y el guardado.
- Al corregir un defecto se busca la misma regla en los demás servicios (H-02: la tarjeta repetía el problema
  de la solicitud en su estado y en su consumo; las dos cosas son tokens de concurrencia).
- Una regla de unicidad («solo una pendiente») la garantiza la base con un índice único, no solo una consulta
  previa (H-03). Toda migración nueva que agregue un índice único resuelve antes los datos que lo violarían.
- Todo texto por el que se agrupa un reporte se normaliza al guardarlo (H-04: el comercio va en mayúsculas y
  con un solo espacio). Un criterio que diga «una sola fila» define antes cuándo dos valores son el mismo.
- Un error de configuración SMTP (variable faltante o mal escrita, credenciales rechazadas) no gasta intentos
  de los correos (H-05): se marca con `ErrorEnvioCorreo.EsDeConfiguracion`. Solo un fallo del envío los gasta.
- Toda operación que cambia un usuario, un documento o una solicitud deja su registro de auditoría en el mismo
  guardado, con valor anterior y nuevo; si no cambia nada, no deja registro (Asignación 4). Al agregar una operación
  nueva que cambia datos, se agrega su acción en `AccionesAuditadas` y su prueba.
- No usar transacciones manuales (`BeginTransaction`) con `ExecuteUpdate`: todo en un solo `SaveChanges`, así el
  reintento por concurrencia funciona (Asignación 4: la transacción manual deshacía el cambio simulado).
- Solo el servidor aplica migraciones; los procesos auxiliares no, porque `docker compose down` los corta en
  cualquier momento y dejarían tomado el candado de EF Core (Asignación 4, RD-09).
- Una regla de validación se aplica en la pieza que recibe el dato, no solo en la pantalla que lo pide (H-06:
  `ColaCorreo` valida el destinatario con `ValidadorCorreo`, igual que el registro).

## Restricciones: lo que el agente no puede hacer
- **Nunca leer, imprimir, copiar ni modificar `.env` ni `.env.cmd`.**
- **Nunca escribir credenciales ni claves** en el código, los documentos, las pruebas o los commits.
  Se leen de variables de entorno (RD-10). Cada variable nueva se agrega a `.env.example` con un valor de ejemplo.
- No ejecutar `git commit`, `git push` ni crear etiquetas: eso lo hace la dueña del repositorio.
- No modificar ni borrar etiquetas, ramas entregadas ni migraciones ya existentes en `Migrations/`.
- No cambiar las máquinas de estados (`MaquinaEstadosSolicitud`, `MaquinaEstadosTarjeta`) ni sus tablas
  sin que se pida expresamente.
- No cambiar el comportamiento del Control de acceso, Gestión de permisos ni Documentos salvo para
  conectar una notificación o un registro de auditoría; sus pruebas existentes deben seguir pasando sin modificarse.
- No agregar paquetes NuGet sin preguntar.
- No avanzar a otra funcionalidad sin que se pida.

## Reglas de commits (el profesor las califica)
- Nunca trabajar directo en `main`. Una rama por funcionalidad: `feat/<nombre>`.
- Un commit = un caso = un solo ID de requisito en el asunto.
- Asunto en español, imperativo, sin " y ", " e ", " o " ni "/". Formato: `Verbo + qué (RF-XX-NN)`.
- No mezclar cambios sin relación en una misma tarea.

## Antes de dar algo por terminado
1. Compila (`dotnet build`) y `dotnet test` pasa.
2. Cada criterio de `docs/criterios-*.md` que aplique está comprobado.
3. Cada tarea agrega su caso a `docs/pruebas.http` (petición + resultado esperado como comentario).
4. Se listan los archivos tocados y cómo probar el cambio.
5. Se prueban también los casos que los criterios suelen olvidar (Asignación 3): entradas vacías, mal escritas o
   fuera de rango, una petición sin cuerpo, ningún Administrador activo, dos peticiones simultáneas, un rango de
   fechas sin datos, un destinatario inválido, una variable de configuración mal escrita y los datos leídos de
   vuelta de la base.
6. Si toca datos persistentes: `docker compose down` (sin `-v`) y `up`, y comprobar que la app arranca y los datos
   siguen ahí (RD-09).

## Habilidades disponibles
- `skills.cmd build`: compila con `dotnet build`.
- `skills.cmd test`: ejecuta las pruebas.
- `skills.cmd check-secrets`: busca credenciales expuestas.
- `skills.cmd clean`: limpia ejecutables y temporales.
- `skills.cmd db-migrate <nombre>`: crea y aplica una migración de EF Core.
- `skills.cmd git-feature <nombre>`: crea la rama `feat/<nombre>`.
