# Auditoría de la Asignación 3: notificaciones, cola de correos y reportes

Auditoría hecha el 2026-11-29 con Claude Code sobre `main` (commit `1f1b5fb`), levantando la aplicación
con una base de datos nueva y `SMTP_HOST=consola`.

## Cómo reproducir

Desde la raíz del repositorio, estando en el commit que se quiere comprobar (necesita el puerto 5077 libre):

```
powershell -ExecutionPolicy Bypass -File docs\auditoria-asignacion-3.ps1
```

Cada hallazgo indica el bloque del script (`=== N`) donde se ve. Los casos simultáneos dependen del
momento: la cantidad de duplicados cambia de una ejecución a otra.

Sobre el código corregido ningún hallazgo corregido se reproduce. Al final el script muestra líneas `fail` del
registro del servidor: son los conflictos de concurrencia que la aplicación detecta y repite (H-01 a H-03); no
llegan al cliente.

## Resumen

| N.º | Hallazgo | Requisito o criterio | Gravedad | Bloque | Estado |
|---|---|---|---|---|---|
| H-01 | Aprobar y rechazar a la vez: se aceptan las dos | RF-NOT-02, N-05, RD-06 | Alta | 2 | Corregido (`git log --grep "H-01"`) |
| H-02 | Un Bloqueo Suave se registra y se avisa varias veces | RF-NOT-03, N-07, N-07c | Media | 4 | Corregido (`git log --grep "H-02"`) |
| H-03 | Solicitudes simultáneas iguales se crean todas y avisan todas | RF-NOT-01, N-02 | Media | 1 | Corregido (`git log --grep "H-03"`) |
| H-04 | El reporte separa un mismo comercio por mayúsculas o espacios | RF-REP-02, R-02 | Media | 5 | Corregido (`git log --grep "H-04"`) |
| H-05 | Un remitente mal configurado gasta los intentos y deja correos Fallidos | RF-NOT-10, C-05 | Media | 8 | Corregido (`git log --grep "H-05"`) |
| H-06 | La cola acepta destinatarios inválidos y los marca Enviados | RD-07 | Media | 7 | Corregido (`git log --grep "H-06"`) |
| H-07 | Las fechas leídas de la base salen sin zona horaria | RD-11 | Baja | 1, 6 | Corregido (`git log --grep "H-07"`) |
| H-08 | `PUT preferencias` sin cuerpo responde en inglés con `traceId` | RD-07, RD-08 | Baja | 3 | No corregido (ver bitácora) |

## Hallazgos

### H-01. Aprobar y rechazar a la vez (alta)

- **Se ejecutó:** `POST .../solicitudes/7/aprobar` y `POST .../solicitudes/7/rechazar` al mismo tiempo.
- **Se esperaba:** una se acepta y la otra se rechaza, con una sola notificación (N-05).
- **Se obtuvo:** las dos responden 200. El solicitante recibe «fue aprobada» y «fue rechazada». En una
  ejecución la solicitud quedó `Rechazada` **con el permiso vigente**; en otra quedó `Aplicada` con
  `rechazadaPorId` y motivo de rechazo.
- **Causa probable:** `ServicioSolicitudesPermiso` lee el estado y guarda sin control de concurrencia.
- **Criterio:** N-05 solo cubre resolver «otra vez», no al mismo tiempo (criterio incompleto).

### H-02. Bloqueo Suave repetido (media)

- **Se ejecutó:** un agente reconoce la actividad de la tarjeta y luego llegan 10 transacciones declinadas a la vez.
- **Se esperaba:** un cambio a `BloqueoSuave` y una notificación para el agente (N-07c).
- **Se obtuvo:** 2 y 5 cambios `Activa → BloqueoSuave` seguidos en el historial (según la ejecución), y el
  agente recibió 2 y 5 notificaciones iguales.
- **Causa probable:** `ServicioTarjetas.RegistrarTransaccionAsync` no controla la concurrencia sobre la tarjeta.
- **Criterio:** N-07 y N-07c no contemplan transacciones simultáneas (criterio incompleto).

### H-03. Solicitudes duplicadas (media)

- **Se ejecutó:** 6 `POST /api/permisos/solicitudes` iguales y simultáneos.
- **Se esperaba:** una creada; las demás rechazadas por «ya pendiente», sin notificación (N-02).
- **Se obtuvo:** las 6 responden 201 y el Administrador recibe 6 notificaciones.
- **Causa probable:** `CrearAsync` comprueba «ya pendiente» y guarda después; la base no lo impide.
- **Criterio:** N-02 no contempla dos solicitudes simultáneas (criterio incompleto).

### H-04. Comercios partidos en el reporte (media)

- **Se ejecutó:** transacciones con `Tienda Uno`, `tienda uno`, `TIENDA UNO`, `Tienda  Uno` y
  `  Tienda Uno  `, y luego `GET /api/reportes/tarjetas/riesgo-por-comercio`.
- **Se esperaba:** una fila para el comercio.
- **Se obtuvo:** 4 filas (solo se unen los espacios de los extremos). El monto declinado se reparte y el
  orden por monto deja de señalar bien dónde se concentra el riesgo.
- **Criterio:** R-02 dice «A aparece en una sola fila», pero nunca definió cuándo dos nombres son el mismo
  comercio (criterio incompleto).

### H-05. Error de configuración que quema los intentos (media)

- **Se ejecutó:** un correo pendiente y `enviar-correos` 3 veces con `SMTP_REMITENTE=mal remitente`.
- **Se esperaba:** informa el problema sin sumar intentos, como con las variables faltantes (C-05).
- **Se obtuvo:** suma un intento cada vez y el correo queda `Fallido` con 3 intentos. No hay forma de
  reenviarlo. Con Docker el procesador corre cada 15 segundos: se pierden en unos 45 segundos.
- **Criterio:** C-05 solo habla de variables faltantes, no de variables mal escritas (criterio incompleto).

### H-06. Destinatario inválido (media)

- **Se ejecutó:** `encolar-prueba` con `no-es-un-correo`, `a@`, `@@@` y `uno@x.test, dos@x.test`;
  luego `enviar-correos`.
- **Se esperaba:** rechazo controlado al encolar (RD-07).
- **Se obtuvo:** «El correo quedó en la cola» las 4 veces, y en modo consola quedan como enviados.
- **Alcance:** `ColaCorreo` solo comprueba que no esté vacío. El registro de usuarios sí valida el correo;
  el caso se provocó con el comando de prueba.
- **Criterio:** ningún criterio C-xx cubre destinatarios inválidos (criterio ausente).

### H-07. Fechas sin zona horaria (baja)

- **Se ejecutó:** crear solicitudes y tarjetas, y consultar solicitudes, notificaciones y correos.
- **Se obtuvo:** `"fecha":"2026-11-29T22:59:57.6287464"` (sin `Z`) al leer de la base, mientras que una
  tarjeta recién emitida sale `"fechaEmision":"2026-11-29T22:59:58.0084955Z"`.
- **Causa probable:** SQLite guarda la fecha como texto sin zona; al leerla EF Core la devuelve con `Kind=Unspecified`.

### H-08. Cuerpo vacío en preferencias (baja)

- **Se ejecutó:** `PUT /api/notificaciones/preferencias` sin cuerpo.
- **Se obtuvo:** 415 con `"title":"Unsupported Media Type"` y `traceId`, distinto de los demás errores
  del sistema. No expone trazas, rutas ni consultas.

## Casos probados sin hallazgo

- Marcar la notificación de otro usuario: 403. Id inexistente o negativo: 404.
- `?leida=abc`, `?estado=7`, fecha mal formada y `desde` posterior a `hasta`: 400 con mensaje.
- Usuario Estándar en la cola de correos o en el reporte de comercios: 403. En el reporte de solicitudes,
  agregar `?usuarioId=1` no muestra datos de otros.
- Rango sin datos y fecha `9999-12-31`: lista vacía.
- El registro del servidor no mostró excepciones durante la ejecución.

## No probado

- Un sistema sin ningún Administrador activo: se agregó el criterio N-01a y su prueba después de la auditoría.
- Servidor SMTP real, y dos procesadores de correo al mismo tiempo.
- Registros a las 23:59:59 del día `hasta` (lo cubren las pruebas existentes, no se repitió a mano).
