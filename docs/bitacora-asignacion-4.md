# Bitácora de delegación: Asignación 4 (historial de auditoría)

El agente es Claude Code. Trabajó con `CLAUDE.md` y con los criterios de `docs/criterios-auditoria.md`, escritos
antes de delegar.

## 1. Qué le pedí

**Primera entrega (PR #27, 27 de noviembre).** Le pedí construir la pieza 6, Auditoría, cumpliendo cada criterio
de `docs/criterios-auditoria.md` (commit `e878bfe`), con pruebas y la sección «Auditoría» del README. Devolvió
`RegistroAuditoria`, el registro de solicitudes, documentos, rol y contraseñas, la consulta con filtros y sus
pruebas (commits `c2ed356` a `b54bc85`). Todas las pruebas pasaban.

**Segunda entrega (esta asignación, 29 de noviembre).** Le pasé el enunciado de la Asignación 4 con esta
instrucción: «vamos con la última asignación». Le pedí comparar lo construido con el enunciado, completar lo que
faltara y recorrer la sección «Qué se revisa exactamente» con la aplicación en Docker.

## 2. Qué devolvió y en qué se equivocó

| N.º | Error del agente | Cómo lo detecté | Cómo se corrigió | Commit |
|---|---|---|---|---|
| E-1 | No auditaba **desactivar ni reactivar** un usuario. El requisito de la Práctica 1 ya decía que la auditoría de RF-CA-20 se exigía en la semana 14, y el enunciado lo pide en RF-AUD-04 | Una prueba de sondeo antes de la asignación: `Assert.Equal() Failure: Expected: 2, Actual: 0` | Acciones `DesactivarUsuario` y `ReactivarUsuario`; la reactivación ahora recibe el Administrador de la sesión | «Audita la desactivación…», «Audita la reactivación…» |
| E-2 | Cambiar a alguien **al mismo rol** dejaba un registro `Estándar → Estándar` | Prueba de sondeo: `Assert.Empty() Failure: Collection was not empty` | Sin cambio no hay registro (también desactivar o reactivar dos veces) | «No audita una operación que no cambia nada» |
| E-3 | Dos cambios **simultáneos** del mismo usuario o documento dejaban **dos registros**, uno con un valor anterior falso | Prueba de sondeo: `1 registro(s): Estándar->Administrador` y `1 registro(s) EliminarDocumento` | Tokens de concurrencia en `Usuario.Rol`, `Usuario.Desactivado` y `Documento.Eliminado`, más `ReintentoConcurrencia` | «Audita una sola vez los cambios simultáneos…», «Audita una sola vez la eliminación…» |
| E-4 | **El primer arreglo de E-3 no funcionó** para desactivar: su propia prueba siguió fallando | La prueba nueva falló: `DesactivarUsuario:Activo->Desactivado`. La desactivación abría una transacción manual; al fallar, la deshacía junto con el cambio de «la otra petición» y el reintento volvía a desactivar | Sin transacción manual: el usuario, sus sesiones y el registro se guardan en un solo `SaveChanges` | «Audita una sola vez los cambios simultáneos…» |
| E-5 | **Después de `docker compose down` y `up`, la aplicación no volvía a arrancar** (RD-09) | Al recorrer la lista del profesor en Docker: `dependency failed to start: container tt-a4-app-1 is unhealthy`. El registro mostraba sin fin `INSERT OR IGNORE INTO "__EFMigrationsLock"`. El proceso de correo migraba cada 15 segundos; `down` lo cortó con el candado de EF Core tomado | Solo el servidor y `crear-admin` migran; los procesos auxiliares solo comprueban que la base esté al día, y el servidor libera al arrancar un candado que quedó tomado | «Libera el candado de migraciones al arrancar» |

**Por qué pasaron.** E-1, E-2 y E-3 son criterios ausentes: la tabla «Qué se audita» no tenía desactivar ni
reactivar, y ningún criterio hablaba de operaciones sin cambio ni simultáneas. E-4 fue un error de la corrección
misma, que la prueba detectó antes de aceptarla. E-5 no lo detectaba ninguna prueba automática: solo apareció
siguiendo al pie de la letra la revisión del profesor con Docker.

**Qué cambié para la próxima vez.** Criterios A-09a a A-09d, A-20a y A-24 en `docs/criterios-auditoria.md`. En
`CLAUDE.md`: toda operación que cambia datos deja su registro en el mismo guardado, no usar transacciones manuales
con `ExecuteUpdate`, solo el servidor migra, y el punto 6 de «Antes de dar algo por terminado»
(`docker compose down` y `up`).

## 3. Evidencia de la verificación final en Docker

Recorrido de la sección 4 del enunciado, con la aplicación en contenedores y los valores de `.env.example`:

```
aprobar: 200 · rechazar: 200 · subir: 1 · eliminar: 200 · cambiar rol: 200
desactivar: 200 · reactivar: 200 · forzar restablecimiento: 200 · restablecer como usuario: 200

RestablecerContrasena   Usuario           id=2  usuario=2  Iniciado por: Usuario -> Contraseña reemplazada
ForzarRestablecimiento  Usuario           id=2  usuario=1  Iniciado por: Administrador -> Restablecimiento obligatorio
ReactivarUsuario        Usuario           id=3  usuario=1  Desactivado -> Activo
DesactivarUsuario       Usuario           id=3  usuario=1  Activo -> Desactivado
CambiarRol              Usuario           id=3  usuario=1  Estándar -> Administrador
EliminarDocumento       Documento         id=1  usuario=2  Activo -> Eliminado
SubirDocumento          Documento         id=1  usuario=2  No existía -> Activo: tt-a4.txt
RechazarSolicitud       SolicitudPermiso  id=2  usuario=1  Pendiente -> Rechazada: No corresponde
AprobarSolicitud        SolicitudPermiso  id=1  usuario=1  Pendiente -> Aplicada

Secretos en el historial: ninguno
usuarioId=2: 3 · entidad=Documento: 2 · entidad=Usuario: 5 · un día: 9 · rango sin datos: []
filtro inválido: 400 · como Estándar: 403 · sin sesión: 401 · PUT y DELETE /api/auditoria/1: 404
docker compose down (sin -v) y up → registros antes: 9, después: 9
```

## 4. Paralelo: un registro de auditoría y un commit

**Registro** (respuesta real de `GET /api/auditoria?entidad=SolicitudPermiso`):

```json
{"id":1,"usuarioId":1,"nombreUsuario":"Administrador","accion":"AprobarSolicitud","entidad":"SolicitudPermiso",
 "entidadId":1,"fecha":"2026-11-30T02:25:14.5992027Z","valorAnterior":"Pendiente","valorNuevo":"Aplicada"}
```

**Commit** (`git show --stat 2ee833c`): autor `Greilenny`, fecha `Fri Nov 27 21:43:37 2026 -0400`, mensaje
«Audita la resolución de cada solicitud de permiso (RF-AUD-02)», un archivo cambiado:
`ServicioSolicitudesPermiso.cs | 10 ++++++++++`.

| Commit de git | Registro de auditoría | En qué se parecen y en qué no |
|---|---|---|
| Autor (`Greilenny`) | `usuarioId` / `nombreUsuario` (`1`, `Administrador`) | Los dos dicen quién hizo el cambio. En git el autor lo escribe cada quien en su configuración y se puede inventar; en la auditoría sale de la sesión validada por el servidor |
| Mensaje («Audita la resolución…») | `accion` + `entidad` (`AprobarSolicitud`, `SolicitudPermiso`) | El mensaje es texto libre que escribe la persona; la acción es un valor fijo de una lista (`AccionesAuditadas`), por eso se puede filtrar |
| Fecha (`2026-11-27 21:43:37 -0400`) | `fecha` (`2026-11-30T02:25:14.5992027Z`) | En git la pone el equipo de quien hace el commit, con su zona horaria; en la auditoría la pone el reloj único del servidor, siempre en UTC (RD-11) |
| Identificador (`2ee833cf28a7…`) | `id` (`1`) | El hash de git se calcula con el contenido y con el commit anterior: si algo cambia, cambia el hash. El `id` es un número consecutivo que asigna la base y no protege el contenido |
| Archivos tocados (`ServicioSolicitudesPermiso.cs`) | `entidadId` (`1`) | git dice qué archivo cambió; la auditoría dice qué fila (qué solicitud) cambió |
| Diff (`+10` líneas, con lo que se quitó y lo que se agregó) | `valorAnterior` → `valorNuevo` (`Pendiente` → `Aplicada`) | Los dos guardan el antes y el después. El diff tiene todas las líneas; la auditoría solo el dato que importa |

**Lo que guarda git y la auditoría no:** el commit padre (la cadena completa de la historia), una foto entera del
proyecto en ese momento, el mensaje largo, quién lo integró (committer) y la posibilidad de volver a esa versión.

**Lo que guarda la auditoría y git no:** quién actuó comprobado por la sesión del servidor, la fila exacta que
cambió y un registro que nadie puede reescribir desde la aplicación (en git la historia se puede reescribir con
`rebase` y `push --force`).
