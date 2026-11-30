# Bitácora de delegación: Asignación 3

Auditoría de lo que el agente (Claude Code) construyó en la Práctica 5: notificaciones, cola de correos y
reportes. La auditoría, con la evidencia de cada hallazgo, está en `docs/auditoria-asignacion-3.md`.
El script `docs/auditoria-asignacion-3.ps1` reproduce los casos.

## Cómo se delegó en la Práctica 5

El agente trabajó con el archivo de contexto `CLAUDE.md` y los criterios de
`docs/criterios-notificaciones-reportes.md`, escritos antes de delegar (commits `496cfa3` y `87b1198`).
La instrucción fue implementar cada requisito RF-NOT y RF-REP hasta que cada criterio se cumpliera, con
sus pruebas. Se aceptó el trabajo porque todos los criterios pasaban (115 pruebas en el tag `practica-5`).

## Cómo se corrigió

Las correcciones las hizo el agente. La instrucción que le di en la sesión de la auditoría fue:

> «corrige los allaszos [...] detalla los criterios escenciales, y continua completa la asignacion»

Antes de aceptar cada corrección comprobé:

1. Que la prueba nueva falla sobre el código anterior a la corrección y pasa con ella.
2. Que `dotnet test` pasa completo, sin modificar las pruebas anteriores.
3. Que el script de la auditoría ya no reproduce el hallazgo.

Cada corrección es un commit propio que empieza por el número del hallazgo (`git log --grep "H-0"`).
El criterio nuevo y la regla nueva de `CLAUDE.md` van en el mismo commit que la corrección.

## Resumen

| Hallazgo | Gravedad | Por qué pasó | Corregido |
|---|---|---|---|
| H-01 Aprobar y rechazar a la vez | Alta | Criterio ausente | Sí |
| H-02 Bloqueo Suave repetido | Media | Criterio ambiguo | Sí |
| H-03 Solicitudes repetidas simultáneas | Media | Criterio ausente | Sí |
| H-04 Comercio partido en el reporte | Media | Criterio ambiguo | Sí |
| H-05 Remitente mal escrito gasta los intentos | Media | Criterio ambiguo | Sí |
| H-06 Destinatario inválido en la cola | Media | Criterio ausente | Sí |
| H-07 Fechas sin zona horaria | Baja | Criterio ausente | Sí |
| H-08 Cuerpo vacío en preferencias | Baja | Criterio ausente | No (ver abajo) |

---

## H-01. Aprobar y rechazar a la vez (alta)

- **Qué se pidió:** RF-NOT-02 y el criterio N-05: «Una solicitud ya resuelta, se intenta resolver otra vez:
  se rechaza y no se crea ninguna notificación».
- **Qué entregó el agente:** `ServicioSolicitudesPermiso` lee la solicitud, la cambia en memoria y la guarda
  sin comprobar que siguiera Pendiente (commit `e93d914`). Con dos peticiones a la vez, las dos responden 200.
  El solicitante recibe «aprobada» y «rechazada», y una solicitud quedó `Rechazada` con el permiso vigente
  (auditoría, bloque 2).
- **Por qué pasó:** criterio ausente. N-05 solo probaba resolver una vez y después otra, nunca las dos a la
  vez. La prueba del agente cumplía el criterio tal como estaba escrito.
- **Corrección:** el agente. El estado de la solicitud es token de concurrencia; si cambió entre la lectura y
  el guardado, `ReintentoConcurrencia` repite la operación y la máquina de estados la rechaza.
  Prueba: `Aprobar_MientrasOtraPeticionLaRechaza_NoOtorgaElPermisoNiAvisaLaAprobacion`.
  Commit: `H-01: resuelve una sola vez una solicitud simultánea (RF-NOT-02)`.
- **Qué cambias:** criterio N-05a y la decisión «Peticiones simultáneas» en los criterios. En `CLAUDE.md`:
  toda operación que lee un estado y lo cambia resiste dos peticiones simultáneas, y se prueba con
  `BaseEnMemoria.Simultaneo`.

## H-02. Bloqueo Suave repetido (media)

- **Qué se pidió:** RF-NOT-03 y los criterios N-07 («la misma tarjeta ya en BloqueoSuave: se registra otra
  transacción y no se crea otra notificación») y N-07c («recibe una sola notificación»).
- **Qué entregó el agente:** `ServicioTarjetas.RegistrarTransaccionAsync` decide el bloqueo con la tarjeta que
  leyó, sin comprobar que siguiera Activa al guardar (commit `cb1a119`). Con 10 declinaciones a la vez hubo
  2 y 5 cambios a BloqueoSuave seguidos, y el agente recibió 2 y 5 avisos iguales (auditoría, bloque 4).
- **Por qué pasó:** criterio ambiguo. N-07 dice «otra transacción», pero no dice si llega después o al
  mismo tiempo. Se entendió como «después» y así se probó.
- **Corrección:** el agente. El estado y el consumo de la tarjeta son tokens de concurrencia, y las
  transacciones y las acciones de los agentes usan `ReintentoConcurrencia`. Se corrigió la causa, no solo el
  aviso: la misma falla dejaba que dos compras simultáneas superaran el crédito.
  Pruebas: `Declinacion_MientrasOtraPeticionYaBloqueo_NoBloqueaNiAvisaOtraVez` y
  `Compra_MientrasOtraPeticionConsumioElCredito_SeDeclina`.
  Commit: `H-02: bloquea una sola vez una tarjeta con transacciones simultáneas (RF-NOT-03)`.
- **Qué cambias:** criterio N-07d. En `CLAUDE.md`: al corregir un defecto se busca la misma regla en los
  demás servicios.

## H-03. Solicitudes repetidas simultáneas (media)

- **Qué se pidió:** RF-NOT-01 y el criterio N-02: «una solicitud que se rechaza al crearla (permiso no válido
  o ya pendiente): no se crea ninguna notificación ni correo».
- **Qué entregó el agente:** `CrearAsync` consulta si ya hay una pendiente y guarda después (commit
  `e93d914`); la base no lo impedía. Con 6 peticiones iguales a la vez se crearon 6 solicitudes y el
  Administrador recibió 6 notificaciones (auditoría, bloque 1).
- **Por qué pasó:** criterio ausente. N-02 cubría la solicitud repetida una después de otra, no dos
  peticiones a la vez.
- **Corrección:** el agente. Índice único en la base para «una sola Pendiente por usuario y permiso»; si se
  viola, la operación se repite y responde «ya pendiente». La migración cierra antes las pendientes
  repetidas que ya existieran (se comprobó sobre una base con 6 repetidas).
  Prueba: `Crear_MientrasOtraPeticionCreaLaMisma_SeRechazaComoYaPendienteSinAvisar`.
  Commit: `H-03: impide dos solicitudes pendientes iguales (RF-NOT-01)`.
- **Qué cambias:** criterio N-02a. En `CLAUDE.md`: una regla de unicidad la garantiza la base con un índice
  único, no solo una consulta previa.

## H-04. Comercio partido en el reporte (media)

- **Qué se pidió:** RF-REP-02 y el criterio R-02: «A aparece en una sola fila».
- **Qué entregó el agente:** el reporte agrupa por el texto exacto del comercio (commit `73c40b2`).
  «Tienda Uno», «tienda uno» y «Tienda  Uno» salieron en filas distintas (auditoría, bloque 5).
- **Por qué pasó:** criterio ambiguo. R-02 pedía una sola fila por comercio, pero nunca definió cuándo dos
  nombres son el mismo comercio. La prueba usaba siempre «A» escrito igual.
- **Corrección:** el agente. El comercio se normaliza al registrar la transacción (mayúsculas, un solo
  espacio), así cualquier pieza que lo use ve el mismo nombre.
  Prueba: `Reporte_UneElMismoComercioConMayusculasOEspaciosDistintos`.
  Commit: `H-04: agrupa el mismo comercio escrito distinto (RF-REP-02)`.
- **Qué cambias:** criterio R-02a y la definición «Mismo comercio». En `CLAUDE.md`: todo texto por el que se
  agrupa se normaliza al guardarlo, y un criterio de «una sola fila» define antes cuándo dos valores son el
  mismo.

## H-05. Remitente mal escrito gasta los intentos (media)

- **Qué se pidió:** RF-NOT-10 y el criterio C-05: «Faltan variables SMTP obligatorias: informa el problema y
  no suma intentos».
- **Qué entregó el agente:** las variables que faltan no suman intentos, pero un `SMTP_REMITENTE` mal escrito
  sí: a la tercera ejecución el correo quedó Fallido sin haberse intentado enviar (commits `75390ff` y
  `7cf4b72`; auditoría, bloque 8).
- **Por qué pasó:** criterio ambiguo. C-05 hablaba de variables que faltan, no de variables mal escritas ni de
  credenciales rechazadas. El agente cumplió solo el caso escrito.
- **Corrección:** el agente. `ErrorEnvioCorreo.EsDeConfiguracion` marca el remitente inválido y las
  credenciales rechazadas; el procesador los trata como una variable que falta.
  Prueba: `RemitenteInvalido_NoSumaIntentos_YElCorreoSiguePendiente`.
  Commit: `H-05: no gasta intentos por un error de configuración (RF-NOT-10)`.
- **Qué cambias:** criterio C-05a. En `CLAUDE.md`: un error de configuración SMTP no gasta intentos.

## H-06. Destinatario inválido en la cola (media)

- **Qué se pidió:** RD-07 («toda entrada externa se valida») aplicado a la cola de correos.
- **Qué entregó el agente:** `ColaCorreo` solo comprobaba que el destinatario no estuviera vacío (commit
  `74d7fef`). Aceptó `no-es-un-correo`, `a@`, `@@@` y dos direcciones juntas, y en modo consola quedaron
  como enviados (auditoría, bloque 7).
- **Por qué pasó:** criterio ausente. Ningún criterio de la cola hablaba del destinatario; el formato solo se
  validaba en el registro de usuarios.
- **Corrección:** el agente. `ColaCorreo` valida el destinatario con `ValidadorCorreo`, la misma regla del
  registro, para los dos caminos de entrada (`EncolarAsync` y `Agregar`).
  Prueba: `Encolar_DestinatarioInvalido_SeRechazaSinCrearCorreo` (4 casos).
  Commit: `H-06: rechaza en la cola un destinatario inválido (RD-07)`.
- **Qué cambias:** criterio C-11. En `CLAUDE.md`: la validación va en la pieza que recibe el dato.

## H-07. Fechas sin zona horaria (baja)

- **Qué se pidió:** RD-11 en `CLAUDE.md`: «Toda fecha se toma de `IReloj`, en UTC».
- **Qué entregó el agente:** las fechas se guardaban en UTC, pero al leerlas de la base salían sin la marca
  UTC. Una tarjeta recién emitida mostraba `...Z` y la misma fecha leída después, sin `Z` (auditoría,
  bloques 1 y 6).
- **Por qué pasó:** criterio ausente. Ningún criterio pedía comparar fechas después de leerlas de la base;
  las pruebas solo miraban objetos recién creados.
- **Corrección:** el agente. Conversor en `ContextoDatos` que marca como UTC toda fecha leída.
  Pruebas: `FechasLeidasDeLaBase_SiguenEnUtcConLaMismaHora` y `FechasOpcionales_TambienSeLeenEnUtc`.
  Commit: `H-07: lee en UTC las fechas de la base (RD-11)`.
- **Qué cambias:** criterio G-05. En `CLAUDE.md`: probar las fechas después de leerlas de la base.

## H-08. Cuerpo vacío en preferencias (baja): no corregido

- **Qué se pidió:** RD-07 y RD-08.
- **Qué entregó el agente:** `PUT /api/notificaciones/preferencias` sin cuerpo responde 415 con el formato
  por defecto de ASP.NET Core, en inglés y con `traceId` (auditoría, bloque 3).
- **Por qué pasó:** criterio ausente: ningún criterio probaba una petición sin cuerpo.
- **Por qué no se corrige:** gravedad baja. No expone trazas, rutas ni consultas (el `traceId` es un número
  sin información interna), así que no incumple RD-08. La respuesta la arma el framework para todos los
  endpoints, y cambiarla tocaría todos los controladores, fuera del alcance de esta asignación.
- **Qué cambias:** en `CLAUDE.md`, la lista «Antes de dar algo por terminado» incluye ahora probar una
  petición sin cuerpo.

## Qué cambia en la forma de delegar

- Los criterios se escribían para el caso normal y una repetición. Ahora incluyen siempre los casos que la
  auditoría encontró: peticiones simultáneas, entradas mal escritas, configuración inválida y datos leídos de
  vuelta de la base.
- Se agregó el criterio N-01a (ningún Administrador activo), que faltaba; se probó y el sistema ya lo cumplía.
- La lista «Antes de dar algo por terminado» de `CLAUDE.md` obliga a probar esos casos antes de entregar.
