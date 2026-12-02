# Tracking Tiger

Sistema antifraude para tarjetas de débito y crédito. API web en ASP.NET Core (.NET 10) con EF Core + SQLite.

- **Core** (`src/TrackingTiger/Core/`): Control de acceso (registro, activación por correo, sesión, roles, administración de usuarios, recuperación de contraseña), Gestión de permisos, Documentos, Notificaciones, la cola de correos y Reportes.
- **Negocio** (`src/TrackingTiger/Negocio/Tarjetas/`): tarjetas de crédito vigiladas por el sistema antifraude, con su máquina de estados Activa / BloqueoSuave / BloqueoTotal / Cancelada (ver `docs/maquina-de-estados.md`). El Core no depende del Negocio (RD-03).

Todos los casos de prueba manuales, con la petición y el resultado esperado, están en **`docs/pruebas.http`** (se ejecuta con la extensión REST Client de VS Code o copiando las peticiones a cualquier cliente HTTP).

## Interfaz web

Con la aplicación levantada, abrir **http://localhost:5000/**: una página para probar todas las funciones desde el navegador. Cómo usarla y un recorrido completo: [docs/guia-frontend.md](docs/guia-frontend.md).

## Requisitos

- [Git](https://git-scm.com/downloads)
- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) (el proyecto usa `net10.0`; .NET 8 no sirve). Comprobar con `dotnet --list-sdks`: debe aparecer una línea que empiece con `10.0`.
- Opcional: [DB Browser for SQLite](https://sqlitebrowser.org/) para leer la base de datos `trackingtiger.db`.
- Una cuenta SMTP para que el correo llegue de verdad (por ejemplo Gmail con una *contraseña de aplicación*).

## Clonar

```
git clone https://github.com/greilenny26/Tracking-Tiger.git
cd Tracking-Tiger
git checkout proyecto-final
```

## Contenedor

Es la forma recomendada de levantar el proyecto. Solo necesita [Docker](https://www.docker.com/products/docker-desktop/) (no hace falta instalar .NET).

**1. Copiar el archivo de ejemplo** (es el único paso previo), desde la raíz del repositorio:

```
cp .env.example .env
```

En CMD de Windows: `copy .env.example .env`.

**2. Levantar el proyecto:**

```
docker compose up --build
```

La API responde en **http://localhost:5000**. Sin sesión, `http://localhost:5000/api/documentos` debe responder 401 con `{"mensaje":"Sesión no válida o vencida."}`.

**3. Detenerlo:** `Ctrl+C` en esa terminal, o desde otra:

```
docker compose down
```

Los datos sobreviven a `docker compose down` y a volver a levantar. `docker compose down -v` borra los volúmenes y con ellos **todos** los datos.

### Qué se levanta

| Servicio | Qué hace | Puerto en el equipo |
|---|---|---|
| `app` | La API. Al arrancar aplica las migraciones y crea el Administrador inicial si no existe. | 5000 |
| `correo` | Proceso aparte que envía la cola de correos cada 15 segundos (RF-NOT-09). | Ninguno |
| `seaweedfs` | Almacén de los archivos de los documentos (RF-DOC-05). | Ninguno |

| Volumen | Qué guarda |
|---|---|
| `basedatos` | La base de datos SQLite: usuarios, solicitudes, tarjetas y registros de documentos (RD-09). |
| `documentos` | Los archivos de los documentos (RF-DOC-05). |

### Usuario Administrador

Se crea solo, con los valores de `.env`. Con el `.env.example` sin cambios: correo `admin@ejemplo.test`, contraseña `CambiaEsta123`.

### Correos: enlace de activación y código de recuperación

Con el `.env.example` sin cambios, `SMTP_HOST=consola`: los correos **no se envían**, se escriben en el registro del servicio `correo` (solo para pruebas). Unos segundos después de registrar un usuario o de pedir la recuperación de contraseña, ejecutar:

```
docker compose logs correo
```

Ahí aparecen el enlace de activación y el código de recuperación. Para enviar correos de verdad, poner los datos de un servidor SMTP en `.env` y reiniciar.

Con el proyecto en contenedores, en las secciones siguientes no hacen falta `.env.cmd`, `dotnet run`, `crear-admin` ni `enviar-correos`.

### Documentos (RF-DOC-01 a 05)

Todas las operaciones exigen sesión. Con `TOKEN` igual al `token` que devuelve `POST /api/auth/login`:

```
curl -H "Authorization: Bearer TOKEN" -F "archivo=@nota.txt;type=text/plain" http://localhost:5000/api/documentos
curl -H "Authorization: Bearer TOKEN" http://localhost:5000/api/documentos
curl -H "Authorization: Bearer TOKEN" http://localhost:5000/api/documentos/1/descargar
curl -X DELETE -H "Authorization: Bearer TOKEN" http://localhost:5000/api/documentos/1
```

Otro usuario Estándar recibe 403 al descargar o eliminar ese documento, y no lo ve en su listado. El Administrador ve, descarga y elimina los de todos. La eliminación es lógica: la fila sigue en la tabla `Documentos` con `Eliminado = 1`. Casos completos en `docs/pruebas.http`.

**Persistencia:** subir un documento, ejecutar `docker compose down` (sin `-v`) y `docker compose up`: el documento sigue en el listado, se descarga y el usuario inicia sesión.

## Notificaciones

Cada notificación llega por dos canales (RF-NOT-06): la bandeja dentro del sistema y un correo que se **encola** (nunca se envía dentro de la operación). Con el proyecto en contenedores y el `.env.example` sin cambios, el correo se ve con `docker compose logs correo`.

### Preparar los usuarios

Los comandos `curl` de estas secciones están escritos para Git Bash, Linux o macOS. En PowerShell usar `docs/pruebas.http` o cualquier cliente HTTP.

1. Administrador: `admin@ejemplo.test` / `CambiaEsta123` (se crea solo).
2. Segundo usuario, que será el Estándar (agente):

```
docker compose exec -e ADMIN_CORREO_INICIAL=agente@ejemplo.test -e ADMIN_CLAVE_INICIAL=Clave12345 app dotnet TrackingTiger.dll crear-admin
```

3. Iniciar sesión con cada uno (`POST /api/auth/login`) y guardar los tokens como `ADMIN` y `AGENTE`:

```
curl -X POST http://localhost:5000/api/auth/login -H "Content-Type: application/json" -d '{"correo":"admin@ejemplo.test","contrasena":"CambiaEsta123"}'
curl -X POST http://localhost:5000/api/auth/login -H "Content-Type: application/json" -d '{"correo":"agente@ejemplo.test","contrasena":"Clave12345"}'
```

4. Convertir al segundo en Estándar (con una base limpia su id es 2; se comprueba con `GET /api/usuarios`):

```
curl -X PUT http://localhost:5000/api/usuarios/2/rol -H "Authorization: Bearer ADMIN" -H "Content-Type: application/json" -d '{"rol":"Estandar"}'
```

### Cómo provocar cada evento

| Evento | Cómo provocarlo | Quién la recibe |
|---|---|---|
| Solicitud de permiso creada (RF-NOT-01) | El agente: `POST /api/permisos/solicitudes` `{"permiso":"listar-usuarios"}` | Los Administradores activos |
| Solicitud aprobada (RF-NOT-02) | El Administrador: `POST /api/permisos/solicitudes/{id}/aprobar` `{"minutosVigencia":30}` | El solicitante |
| Solicitud rechazada (RF-NOT-02) | El Administrador: `POST /api/permisos/solicitudes/{id}/rechazar` `{"motivo":"No lo necesitas."}` | El solicitante, con el motivo |
| Tarjeta en Bloqueo Suave (RF-NOT-03) | Ver abajo | Los agentes que trabajaron con esa tarjeta en las últimas 48 horas |

**Evento del negocio (RF-NOT-03):** cuando una ráfaga de declinaciones pone una tarjeta en BloqueoSuave, reciben el aviso los agentes (usuarios Estándar activos) que ejecutaron alguna acción sobre **esa** tarjeta (reconocer, no reconocer, levantar el bloqueo o cancelar) en los últimos 2 días. Registrar transacciones no cuenta, porque simulan la red de pago. Si nadie trabajó con ella, no se avisa a nadie. Para provocarlo:

1. El agente emite una tarjeta: `POST /api/tarjetas` `{"titular":"Ana Pérez","ultimosCuatro":"4321","limiteCredito":100}` (anotar su `id`).
2. Registrar **tres veces** `POST /api/tarjetas/{id}/transacciones` `{"monto":500,"comercio":"Tienda en linea"}`: pasa a BloqueoSuave. Esta primera vez no avisa a nadie.
3. El agente trabaja con la tarjeta: `POST /api/tarjetas/{id}/reconocer`: vuelve a Activa.
4. Repetir las **tres** transacciones del paso 2: el agente recibe la notificación (`GET /api/notificaciones`).

### Consultar, marcar y desactivar el correo (RF-NOT-04, 05, 07)

```
curl -H "Authorization: Bearer ADMIN" http://localhost:5000/api/notificaciones
curl -H "Authorization: Bearer ADMIN" "http://localhost:5000/api/notificaciones?leida=false"
curl -X POST -H "Authorization: Bearer ADMIN" http://localhost:5000/api/notificaciones/1/leer
curl -X PUT http://localhost:5000/api/notificaciones/preferencias -H "Authorization: Bearer ADMIN" -H "Content-Type: application/json" -d '{"correo": false}'
```

Marcar la notificación de otro usuario responde **403**. Con `{"correo": false}` las notificaciones siguen apareciendo en la bandeja y no se encola ningún correo para ese usuario; se vuelve a activar con `{"correo": true}`.

### Cola de correos

- **Máximo de intentos: 3.** Un correo que falla queda `Pendiente` hasta el tercer intento y entonces pasa a `Fallido`, con su último error. Un correo `Fallido` o `Enviado` no se vuelve a intentar.
- **Consulta (solo Administrador):** `GET /api/correos`, o filtrada con `?estado=Pendiente`, `Enviado` o `Fallido`. Un Estándar recibe **403**. No muestra el cuerpo de los correos.

```
curl -H "Authorization: Bearer ADMIN" http://localhost:5000/api/correos
curl -H "Authorization: Bearer ADMIN" "http://localhost:5000/api/correos?estado=Fallido"
```

**Ejecutar el procesador:** el servicio `correo` lo ejecuta solo cada 15 segundos. A mano:

```
docker compose exec correo dotnet TrackingTiger.dll enviar-correos
```

Ejecutarlo dos veces seguidas no duplica envíos: la segunda responde «No hay correos pendientes.» Si coincide con la ejecución automática responde «Ya hay otro envío de correos en curso.» y basta repetirlo. Sin Docker: `dotnet run --project src/TrackingTiger -- enviar-correos`.

**Provocar un fallo de envío** (sin editar `.env`):

1. Detener el envío automático: `docker compose stop correo`.
2. Generar un correo, por ejemplo creando una solicitud de permiso.
3. Ejecutar **tres veces** el procesador apuntando a un servidor apagado:

```
docker compose run --rm -e SMTP_HOST=localhost -e SMTP_PORT=2599 --entrypoint dotnet correo TrackingTiger.dll enviar-correos
```

4. `GET /api/correos` muestra `intentos` 1, 2 y 3, y después del tercero `"estado":"Fallido"` con `ultimoError`. La solicitud del paso 2 se creó bien aunque el servidor no respondiera (RF-NOT-08).
5. Volver a encender el envío: `docker compose start correo`. El correo fallido no se reintenta.

## Reportes

Ambos aceptan `desde` y `hasta` (opcionales, formato `aaaa-mm-dd`, en UTC, los dos días incluidos). Una fecha mal escrita o `desde` posterior a `hasta` responde **400**. Cambiar las fechas de los ejemplos por las del día de la prueba.

### Core: solicitudes de permiso por día y estado (RF-REP-01)

```
curl -H "Authorization: Bearer ADMIN" "http://localhost:5000/api/reportes/solicitudes-permiso?desde=2026-11-01&hasta=2026-11-30"
```

Devuelve una fila por día y estado: `[{"periodo":"2026-11-26","estado":"Pendiente","total":3}]`. El Administrador ve el total de todos; un Estándar, con la misma petición y su token, **solo cuenta las suyas** (RF-REP-04).

### Negocio: declinaciones por comercio (RF-REP-02)

**Pregunta que responde:** ¿en qué comercios se concentran las compras declinadas y cuánto dinero representan? Sirve para decidir qué comercios revisar por posible fraude.

```
curl -H "Authorization: Bearer ADMIN" "http://localhost:5000/api/reportes/tarjetas/riesgo-por-comercio?desde=2026-11-01&hasta=2026-11-30"
```

Devuelve una fila por comercio con `transacciones`, `declinadas`, `porcentajeDeclinacion`, `montoDeclinado` y `montoAprobado` (en DOP), del mayor monto declinado al menor. Resume las transacciones de todas las tarjetas, así que es **solo del Administrador**: un Estándar recibe **403**.

**Comprobar el filtro:** pedir cada reporte con el día de hoy (`desde` = `hasta` = hoy) y con un rango anterior, por ejemplo `desde=2026-01-01&hasta=2026-01-31`: el primero trae los datos y el segundo devuelve `[]`.

## Auditoría

Criterios completos en `docs/criterios-auditoria.md`. Cada acción de la tabla deja un registro con usuario que actuó, acción, entidad, id, fecha (UTC), valor anterior y valor nuevo (RF-AUD-01). El registro se guarda en la misma operación: si la acción se rechaza, no queda registro.

### Cómo provocar cada acción auditada

| Acción | Cómo provocarla | Valor anterior → nuevo |
|---|---|---|
| `AprobarSolicitud` (RF-AUD-02) | `POST /api/permisos/solicitudes/{id}/aprobar` | `Pendiente` → `Aplicada` |
| `RechazarSolicitud` (RF-AUD-02) | `POST /api/permisos/solicitudes/{id}/rechazar` con `{"motivo"}` | `Pendiente` → `Rechazada: <motivo>` |
| `SubirDocumento` (RF-AUD-03, RF-DOC-06) | `POST /api/documentos` | `No existía` → `Activo: <nombre>` |
| `EliminarDocumento` (RF-AUD-03, RF-DOC-06) | `DELETE /api/documentos/{id}` | `Activo` → `Eliminado` |
| `CambiarRol` (RF-AUD-04) | `PUT /api/usuarios/{id}/rol` | rol anterior → rol nuevo |
| `RestablecerContrasena` (RF-AUD-05) | `POST /api/auth/restablecer` con un código válido | `Iniciado por: Usuario` → `Contraseña reemplazada` |
| `ForzarRestablecimiento` (RF-AUD-05) | `POST /api/usuarios/{id}/forzar-restablecimiento` | `Iniciado por: Administrador` → `Restablecimiento obligatorio` |
| `CambiarContrasenaPropia` (RF-AUD-05) | `POST /api/auth/cambiar-contrasena` | `Iniciado por: Usuario` → `Contraseña reemplazada` |
| `DesactivarUsuario` (RF-AUD-04, RF-CA-20) | `POST /api/usuarios/{id}/desactivar` | `Activo` → `Desactivado` |
| `ReactivarUsuario` (RF-AUD-04, RF-CA-20) | `POST /api/usuarios/{id}/reactivar` | `Desactivado` → `Activo` |

Nunca se guardan contraseñas, hashes ni códigos (RF-AUD-05).

Una operación que no cambia nada (el mismo rol, desactivar a alguien ya desactivado, reactivar a alguien activo) responde 200 y **no** deja registro. Si dos peticiones cambian a la vez el mismo usuario o documento, queda un solo registro con el valor anterior real.

### Paso a paso: provocar cada evento

Con `docker compose up --build` en marcha y el Administrador de `.env`. Las peticiones exactas están en `docs/pruebas.http`, sección «Asignación 4». Los correos (activación y código de recuperación) se leen con `docker compose logs correo`.

1. **Registrar y activar dos usuarios Estándar** (`ana` y `luis`): `POST /api/auth/registro` y el enlace de activación de `docker compose logs correo`.
2. **Aprobar y rechazar:** como `ana`, `POST /api/permisos/solicitudes` con `{"permiso":"levantar-bloqueo-total"}` y otra con `{"permiso":"listar-usuarios"}`. Como Administrador, `POST .../{id}/aprobar` con `{"minutosVigencia":60}` y `POST .../{id}/rechazar` con `{"motivo":"No corresponde"}`.
3. **Subir y eliminar un documento:** como `ana`, `curl -F "archivo=@archivo.txt" -H "Authorization: Bearer ANA" http://localhost:5000/api/documentos` y luego `DELETE /api/documentos/{id}`.
4. **Cambiar rol, desactivar y reactivar:** como Administrador, `PUT /api/usuarios/{idLuis}/rol` con `{"rol":"Administrador"}`, `POST /api/usuarios/{idLuis}/desactivar` y `POST /api/usuarios/{idLuis}/reactivar`.
5. **Restablecimiento forzado por el Administrador:** `POST /api/usuarios/{idAna}/forzar-restablecimiento`.
6. **Restablecimiento iniciado por el propio usuario:** `POST /api/auth/recuperar` con `{"correo":"ana@ejemplo.test"}`, copiar el código de `docker compose logs correo` y `POST /api/auth/restablecer` con `{"codigo":"...","nuevaContrasena":"..."}`.
7. **Consultar:** `GET /api/auditoria` como Administrador muestra los 9 registros, del más reciente al más antiguo. Ninguno contiene la contraseña ni el código.

### El historial sobrevive a reiniciar (RD-09)

```
docker compose down
docker compose up -d
```

Sin `-v`, el volumen `basedatos` conserva la base: `GET /api/auditoria` devuelve los mismos registros. Al arrancar, la aplicación libera el candado de migraciones de EF Core si un proceso quedó cortado a la mitad (ver `Core/Persistencia/PreparacionBaseDatos.cs`); los procesos auxiliares (`enviar-correos`) no migran.

### Decisiones de diseño

- **Dónde se escribe el registro:** en el mismo servicio de Aplicacion que hace el cambio, y en el **mismo guardado** (`SaveChanges`, una transacción). Si el cambio falla no queda registro, y si el registro no se puede guardar el cambio tampoco. Así no puede quedar un cambio sin su registro.
- **Valor anterior y nuevo:** texto legible, el mismo que vería una persona (`Pendiente` → `Aplicada`, `Estándar` → `Administrador`, `Activo` → `Desactivado`). Para contraseñas solo se guarda quién lo inició (`Iniciado por: Usuario` o `Administrador`), nunca el valor. Una operación sin cambio no deja registro.
- **Inmutable:** `RegistroAuditoria` no tiene métodos para cambiarse, `/api/auditoria` solo tiene `GET` y `ContextoDatos` rechaza al guardar cualquier registro modificado o borrado.
- **El Core no depende del negocio (RD-03):** la auditoría es una pieza del Core (`Core/Auditoria`). Las acciones auditadas son del Core (permisos, documentos, usuarios); la entidad es un texto (`EntidadesAuditadas`), así que el negocio podría auditar sus propias entidades sin que el Core lo conozca.

### Consultar (RF-AUD-07)

```
curl -H "Authorization: Bearer ADMIN" "http://localhost:5000/api/auditoria?usuarioId=1&entidad=Documento&desde=2026-11-01&hasta=2026-11-30"
```

Todos los filtros son opcionales y se combinan. `usuarioId` es quien actuó; `entidad` admite `SolicitudPermiso`, `Documento` o `Usuario`; las fechas siguen las mismas reglas que los reportes. El resultado va del más reciente al más antiguo. Un filtro no válido responde **400**; un Estándar recibe **403** y sin sesión **401**.

### Solo inserción (RF-AUD-06)

`/api/auditoria` solo tiene `GET`: no existe ninguna ruta para editar ni borrar (`DELETE /api/auditoria/1` responde 404). `RegistroAuditoria` no tiene métodos para cambiarse, y `ContextoDatos` rechaza al guardar cualquier registro modificado o borrado.

## API externa

**Qué API:** [ExchangeRate-API](https://www.exchangerate-api.com), que da la tasa de cambio del día y exige una clave.

**Qué operación la usa:** registrar una transacción (`POST /api/tarjetas/{id}/transacciones`). El crédito de la tarjeta está en pesos dominicanos; si la compra viene en `USD` o `EUR`, el monto se convierte a `DOP` con esa tasa y **ese resultado decide si la compra se aprueba o se declina**. Sin el campo `moneda`, la compra es en `DOP` y no se llama a la API.

**Variable de entorno:** `TASA_CAMBIO_API_KEY`, en el archivo `.env`, que no se versiona. Para usar una clave propia: crear una cuenta gratuita en ExchangeRate-API, copiar la clave a `.env` y ejecutar `docker compose up -d` para que la aplicación la tome. La clave no está en el código, en el `Dockerfile`, en el `docker-compose.yml` ni en la imagen, y se envía en la cabecera `Authorization`, de modo que tampoco aparece en los logs.

**Probarla** (con `TOKEN` y una tarjeta con `id` 1):

```
curl -X POST http://localhost:5000/api/tarjetas/1/transacciones -H "Authorization: Bearer TOKEN" -H "Content-Type: application/json" -d "{\"monto\": 10, \"comercio\": \"Tienda en línea\", \"moneda\": \"USD\"}"
```

Respuesta real (tarjeta con 10 000 DOP de límite): 100 USD a 60.7489 son 6 074.89 DOP, y eso es lo que se descuenta del crédito:

```json
{"mensaje":"Transacción aprobada.","tarjeta":{"id":1,"titular":"Ana","numeroEnmascarado":"**** 1234","limiteCredito":10000.0,"disponible":3925.11,"estado":"Activa",...},"transaccion":{"id":1,"monto":6074.89,"comercio":"Tienda en linea","aprobada":true,"motivoDeclinacion":null,"montoOriginal":100,"monedaOriginal":"USD","tasaCambio":60.7489}}
```

Después de gastar casi todo el crédito, otra compra de 100 USD se **declina**: en pesos son 6 074.89, más que los 521.07 disponibles.

**Ejemplo real de respuesta de la API** (`GET https://v6.exchangerate-api.com/v6/latest/USD` con la cabecera `Authorization: Bearer <clave>`, 11 de noviembre de 2026; de las 166 monedas de `conversion_rates` se muestran las 3 que usa el proyecto). La aplicación solo lee `result` y la tasa de `DOP`:

```json
{
 "result":"success",
 "documentation":"https://www.exchangerate-api.com/docs",
 "terms_of_use":"https://www.exchangerate-api.com/terms",
 "time_last_update_unix":1794355202,
 "time_last_update_utc":"Wed, 11 Nov 2026 00:00:02 +0000",
 "time_next_update_unix":1794441602,
 "time_next_update_utc":"Thu, 12 Nov 2026 00:00:02 +0000",
 "base_code":"USD",
 "conversion_rates":{
  "USD":1,
  "DOP":60.7489,
  "EUR":0.8939
 }
}
```

**Sin clave o con la API caída**, la compra en otra moneda se rechaza con 503 y un mensaje claro, no se registra nada y el crédito no cambia. Todo lo demás, incluidas las compras en `DOP`, sigue funcionando:

| Situación | Respuesta |
|---|---|
| Falta `TASA_CAMBIO_API_KEY` | 503 `La conversión de moneda no está configurada: falta la variable de entorno TASA_CAMBIO_API_KEY. Las compras en DOP siguen funcionando.` |
| Clave no válida, cuota agotada o API caída | 503 `El servicio de tasa de cambio no está disponible. Las compras en DOP siguen funcionando; intenta de nuevo más tarde.` |
| Moneda distinta de `DOP`, `USD`, `EUR` | 400 `moneda debe ser una de estas: DOP, USD, EUR.` |

## Variables de entorno

Las credenciales **nunca** están en el repositorio (RD-10): se leen de variables de entorno. `.env.example` lista todas con un valor de ejemplo; los valores reales van en un archivo local que está ignorado por Git: `.env` con Docker (ver «Contenedor»), o `.env.cmd` para ejecutar sin Docker, como se explica a continuación.

| Variable | Para qué sirve | ¿Obligatoria? |
|---|---|---|
| `SMTP_HOST` | Servidor SMTP que usa el enviador de la cola (por ejemplo `smtp.gmail.com`). | Para `enviar-correos` |
| `SMTP_PORT` | Puerto SMTP (587 STARTTLS o 465 SSL). Vacío → 587. | No |
| `SMTP_USUARIO` | Usuario de la cuenta SMTP. | Para `enviar-correos` |
| `SMTP_CLAVE` | Contraseña de aplicación de la cuenta SMTP. | Para `enviar-correos` |
| `SMTP_REMITENTE` | Dirección que aparece como remitente. Vacío → `SMTP_USUARIO`. | No |
| `APP_URL_BASE` | URL base de la API para armar el enlace de activación, por ejemplo `http://localhost:5000`. | Para registrar usuarios |
| `ADMIN_CORREO_INICIAL` | Correo del primer Administrador (comando `crear-admin`). | Para `crear-admin` |
| `ADMIN_CLAVE_INICIAL` | Contraseña del primer Administrador (mínimo 8 caracteres, con letras y números). | Para `crear-admin` |
| `DB_RUTA` | Ruta del archivo de la base de datos SQLite. Vacío → `src\TrackingTiger\trackingtiger.db`. | No |
| `SEAWEEDFS_URL` | URL del Filer de SeaweedFS, donde se guardan los archivos de los documentos. | Para subir y descargar documentos |
| `TASA_CAMBIO_API_KEY` | Clave de ExchangeRate-API (ver «API externa»). | Para compras en `USD` o `EUR` |

Crear `.env.cmd` en la raíz del proyecto (formato CMD, sin espacios alrededor del `=`):

```
set SMTP_HOST=smtp.gmail.com
set SMTP_PORT=587
set SMTP_USUARIO=tu-cuenta@gmail.com
set SMTP_CLAVE=tu-contraseña-de-aplicación
set SMTP_REMITENTE=tu-cuenta@gmail.com
set APP_URL_BASE=http://localhost:5000
set ADMIN_CORREO_INICIAL=admin@tu-dominio.com
set ADMIN_CLAVE_INICIAL=UnaClaveSegura1
```

En **cada terminal CMD** donde se ejecute el proyecto, cargarlas primero:

```
call .env.cmd
```

(En PowerShell `call` no existe: usar una terminal CMD.)

## Ejecutar

```
call .env.cmd
dotnet run --project src/TrackingTiger
```

- Al iniciar se aplican automáticamente todas las migraciones pendientes (RD-09): un clon nuevo crea `trackingtiger.db` desde cero, sin pasos manuales.
- La API queda en `http://localhost:5000` (la consola muestra `Now listening on: http://localhost:5000`). Para detenerla: `Ctrl+C`.
- Los datos persisten en `src\TrackingTiger\trackingtiger.db`, o en la ruta indicada en `DB_RUTA`. La ruta no depende de la carpeta desde donde se ejecute el comando: reiniciar la aplicación no pierde datos (RD-09).

### Comandos aparte (no levantan el servidor web)

| Comando | Qué hace |
|---|---|
| `dotnet run --project src/TrackingTiger -- crear-admin` | Crea el primer Administrador (activo) con `ADMIN_CORREO_INICIAL` / `ADMIN_CLAVE_INICIAL`. Si el correo ya existe no cambia nada. |
| `dotnet run --project src/TrackingTiger -- enviar-correos` | Proceso independiente que envía por SMTP los correos pendientes de la cola y los marca como enviados (RF-NOT-09). Ejecutarlo dos veces no duplica envíos (RF-NOT-12). |
| `dotnet run --project src/TrackingTiger -- encolar-prueba <correo>` | Encola un correo de prueba (solo para probar la cola). |

**Importante:** la API nunca envía correos dentro de la operación (RF-NOT-08). Después de registrarse, pedir recuperación o forzar un restablecimiento, ejecutar `dotnet run --project src/TrackingTiger -- enviar-correos` en **otra** terminal CMD (con `call .env.cmd`) para que el correo llegue.

## Endpoints

Quién puede ejecutar cada operación está declarado en un solo lugar: `src/TrackingTiger/Core/ControlAcceso/Aplicacion/CatalogoOperaciones.cs` (RF-CA-05). La verificación ocurre en el servidor en cada petición (RD-06). La credencial de sesión se envía como `Authorization: Bearer <token>`.

| Método y ruta | Acceso | Cuerpo |
|---|---|---|
| `POST /api/auth/registro` | Pública | `{"nombre","correo","contrasena"}` |
| `GET /api/auth/activar?token=...` | Pública | — |
| `POST /api/auth/reenviar-activacion` | Pública | `{"correo"}` |
| `POST /api/auth/login` | Pública | `{"correo","contrasena"}` → `{"token","venceEn"}` |
| `GET /api/auth/yo` | Con sesión | — |
| `POST /api/auth/logout` | Con sesión | — |
| `POST /api/auth/cambiar-contrasena` | Con sesión | `{"contrasenaActual","nuevaContrasena"}` |
| `POST /api/auth/recuperar` | Pública | `{"correo"}` |
| `POST /api/auth/restablecer` | Pública | `{"codigo","nuevaContrasena"}` |
| `GET /api/usuarios` | Administrador | — |
| `PUT /api/usuarios/{id}/rol` | Administrador | `{"rol"}` (`Administrador` o `Estandar`) |
| `POST /api/usuarios/{id}/desactivar` | Administrador | — |
| `POST /api/usuarios/{id}/reactivar` | Administrador | — |
| `POST /api/usuarios/{id}/forzar-restablecimiento` | Administrador | — |
| `POST /api/permisos/solicitudes` | Estándar | `{"permiso"}` (valores permitidos: `listar-usuarios`, `levantar-bloqueo-total`) |
| `GET /api/permisos/solicitudes/pendientes` | Administrador | — |
| `GET /api/permisos/solicitudes/mias` | Con sesión | — |
| `POST /api/permisos/solicitudes/{id}/aprobar` | Administrador | `{"minutosVigencia"}` (1 a 43200) |
| `POST /api/permisos/solicitudes/{id}/rechazar` | Administrador | `{"motivo"}` |
| `POST /api/tarjetas` | Con sesión | `{"titular","ultimosCuatro","limiteCredito"}` |
| `POST /api/tarjetas/{id}/transacciones` | Con sesión | `{"monto","comercio","moneda"}` (`moneda` es opcional: `DOP` por defecto, o `USD`, `EUR`) |
| `GET /api/tarjetas/{id}` | Con sesión | — |
| `POST /api/tarjetas/{id}/reconocer` | Estándar | — |
| `POST /api/tarjetas/{id}/no-reconocer` | Estándar | `{"nota"}` |
| `POST /api/tarjetas/{id}/levantar-bloqueo-total` | Estándar + permiso `levantar-bloqueo-total` | `{"nota"}` |
| `POST /api/tarjetas/{id}/cancelar` | Estándar | `{"nota"}` |
| `GET /api/tarjetas/{id}/historial` | Administrador | — |
| `GET /api/notificaciones?leida=` | Con sesión (solo las propias) | — |
| `POST /api/notificaciones/{id}/leer` | Con sesión (solo las propias) | — |
| `GET /api/notificaciones/preferencias` | Con sesión | — |
| `PUT /api/notificaciones/preferencias` | Con sesión | `{"correo"}` (`true` o `false`) |
| `GET /api/correos?estado=` | Administrador | — |
| `GET /api/reportes/solicitudes-permiso?desde=&hasta=` | Con sesión (un Estándar, solo las suyas) | — |
| `GET /api/reportes/tarjetas/riesgo-por-comercio?desde=&hasta=` | Administrador | — |
| `GET /api/auditoria?usuarioId=&entidad=&desde=&hasta=` | Administrador | — |

`GET /api/usuarios` también lo puede ejecutar un usuario Estándar con un permiso `listar-usuarios` aprobado y vigente (RF-GP-05).

## Cómo verificar cada criterio

Pasos en el orden de la revisión. Las peticiones exactas y los resultados esperados están en `docs/pruebas.http` (sección indicada entre paréntesis).

**Con Docker** (ver «Contenedor»), cada paso de abajo que pide una terminal CMD se hace así, desde la carpeta del proyecto y con la composición levantada:

| Donde el paso dice… | Con Docker |
|---|---|
| `call .env.cmd` y `dotnet run --project src/TrackingTiger` | Nada: la API ya corre en `http://localhost:5000` |
| `dotnet run --project src/TrackingTiger -- crear-admin` (primer Administrador) | Nada: se crea solo al arrancar con `admin@ejemplo.test` / `CambiaEsta123`. Donde los pasos usan `admin@ejemplo.com` / `Clave12345`, usar estos |
| `set ADMIN_CORREO_INICIAL=agente@ejemplo.com` y `crear-admin` (segundo usuario) | `docker compose exec -e ADMIN_CORREO_INICIAL=agente@ejemplo.com -e ADMIN_CLAVE_INICIAL=Clave12345 app dotnet TrackingTiger.dll crear-admin` (cambiar el correo por `ana@ejemplo.com` en «Gestión de permisos») |
| `set DB_RUTA=...` (base limpia) | `docker compose down -v` y `docker compose up -d`: borra los datos y empieza de cero |
| `dotnet run --project src/TrackingTiger -- enviar-correos` | Esperar unos 15 segundos y ejecutar `docker compose logs correo`: ahí salen el enlace y el código |
| Detener la API (`Ctrl+C`) y volver a ejecutarla | `docker compose down` (sin `-v`) y `docker compose up -d` |
| Abrir la base en DB Browser | `docker compose cp app:/datos/trackingtiger.db .` copia el archivo a la carpeta actual para abrirlo |

### Preparación

1. Terminal A (CMD): `call .env.cmd` y `dotnet run --project src/TrackingTiger`.
2. Terminal B (CMD): `call .env.cmd` y `dotnet run --project src/TrackingTiger -- crear-admin` → "Se creó el Administrador inicial…". Este usuario es el Administrador.

### Registro y activación (RF-CA-01, 02, 14, 15, 16, 17)

1. Registrarse con un correo propio: `POST /api/auth/registro` → **201** "La cuenta se creó, pero todavía no está activa…" (RF-CA-01).
2. Iniciar sesión antes de activar: `POST /api/auth/login` con la contraseña correcta → **403** "La cuenta no está activa. Revisa tu correo para activarla." (RF-CA-15).
3. Terminal B: `dotnet run --project src/TrackingTiger -- enviar-correos` → llega el correo "Activa tu cuenta de Tracking Tiger" con el enlace.
4. Abrir el enlace → **200** "Tu cuenta se activó correctamente…". Ahora el login funciona (RF-CA-16).
5. Abrir el enlace por segunda vez → **400** "Este enlace de activación ya fue usado." y nada cambia (RF-CA-16). Un enlace vencido → "El enlace de activación ya venció."
6. Registrar el mismo correo otra vez (con mayúsculas o espacios también) → **409** "Ya existe una cuenta registrada con ese correo." (RF-CA-01).
7. Contraseña de 5 caracteres → **400** "La contraseña debe tener al menos 8 caracteres."; correo mal formado → **400** "El correo no tiene un formato válido." (RF-CA-14, RD-07).
8. Reenvío del enlace: `POST /api/auth/reenviar-activacion` con un correo existente y con uno inexistente → la **misma** respuesta 200. El reenvío invalida el enlace anterior (RF-CA-17).
9. Leer el almacenamiento en DB Browser (`Usuarios.HashContrasena`): la contraseña no aparece (`PBKDF2-SHA256$600000$sal$hash`) y dos usuarios con la misma contraseña tienen valores distintos (RF-CA-02, RD-05).

### Sesión (RF-CA-03, 07, 18, 19)

1. Login con contraseña incorrecta y con correo inexistente → **mismo** 401 "Credenciales inválidas." y tiempos parecidos (RF-CA-03).
2. `GET /api/auth/yo` con el token → **200** con id, nombre, correo y rol; sin token o con uno inválido → **401** "Sesión no válida o vencida." (RF-CA-07).
3. `POST /api/auth/logout` y volver a usar ese token → **401** (RF-CA-18).
4. Fallar el login 5 veces seguidas y luego usar la contraseña correcta → **429** "Cuenta bloqueada temporalmente…" durante 15 minutos. Un login correcto antes del 5.º fallo pone el contador en cero (RF-CA-19). En DB Browser: `Usuarios.IntentosFallidos` y `BloqueadoHasta`.

### Roles y administración (RF-CA-04, 05, 06, 08, 20, 21)

1. Todo usuario tiene exactamente un rol (`Usuarios.Rol`: `Administrador` o `Estandar`); el registro siempre asigna Estándar (RF-CA-04).
2. Con sesión de Estándar, construir a mano `GET /api/usuarios` (también con `X-Rol: Administrador` o `?rol=Administrador`) → **403** "No tienes permiso para ejecutar esta operación. Se requiere el rol Administrador o un permiso aprobado y vigente." (RF-CA-06, RD-06).
3. Con sesión de Estándar, intentar cambiar el propio rol: `PUT /api/usuarios/{mi-id}/rol` → **403** (RF-CA-08).
4. Como Administrador:
   - `GET /api/usuarios` → lista con id, nombre, correo, rol y activo; nunca hashes ni tokens (RF-CA-21).
   - `PUT /api/usuarios/{id}/rol` con `{"rol":"Administrador"}` → **200**; surte efecto en la siguiente petición de ese usuario (RF-CA-08). Cambiar el propio rol → **400**.
   - Desactivar un usuario con sesión abierta: `POST /api/usuarios/{id}/desactivar` → **200**; su token deja de servir (**401**) y no puede iniciar sesión (**403** "Tu cuenta fue desactivada por un Administrador."). No puede reactivarse solo con un enlace de activación (RF-CA-20).
   - Intentar desactivarse a sí mismo → **400** "No puedes desactivar tu propia cuenta." (RF-CA-20).
   - `POST /api/usuarios/{id}/reactivar` → **200**; sus sesiones viejas siguen revocadas.

### Contraseñas (RF-CA-09, 10, 11, 12, 13, 22)

1. `POST /api/auth/recuperar` con un correo inexistente y con uno existente → **misma** respuesta 200 "Si el correo está registrado…" (RF-CA-09).
2. Terminal B: `dotnet run --project src/TrackingTiger -- enviar-correos` → llega el correo con el código (vence en 1 hora, un solo uso) (RF-CA-10).
3. `POST /api/auth/restablecer` con `{"codigo","nuevaContrasena"}` → **200**. Usar el mismo código otra vez → **400** "El código no es válido, ya fue usado o venció." y la contraseña no cambia (RF-CA-10, 11).
4. Login con la contraseña vieja → **401**; con la nueva → **200** (RF-CA-11).
5. Un token emitido antes del restablecimiento → **401** en `GET /api/auth/yo` (RF-CA-12).
6. Como Administrador: `POST /api/usuarios/{id}/forzar-restablecimiento` → **200**; la contraseña anterior deja de servir, sus sesiones se cierran y le llega por la cola el correo con el código (RF-CA-13).
7. Con sesión: `POST /api/auth/cambiar-contrasena` con una contraseña actual incorrecta → **400** "La contraseña actual no es correcta."; con la correcta → **200** y todas las sesiones se cierran (RF-CA-22, 14, 12).

### Correo por cola (RF-NOT-08, 09, 12, 13)

1. Apagar el acceso a SMTP (por ejemplo, terminal sin `call .env.cmd` o con `set SMTP_HOST=localhost` y `set SMTP_PORT=2599`) y registrar un usuario → **201** de inmediato; en DB Browser el correo queda en `CorreosEnCola` con `Estado = Pendiente` (RF-NOT-08).
2. Con las variables correctas: `dotnet run --project src/TrackingTiger -- enviar-correos` → el correo llega y pasa a `Enviado` (RF-NOT-09). Ejecutarlo otra vez → "No hay correos pendientes." y no se duplica nada (RF-NOT-12).
3. Las credenciales SMTP solo vienen de variables de entorno; no hay ninguna en el repositorio ni en el historial (RF-NOT-13, RD-10).

### Persistencia (RD-09)

Detener la API (`Ctrl+C`) y volver a ejecutar `dotnet run --project src/TrackingTiger`: los usuarios, las solicitudes de permiso y las tarjetas siguen ahí.

### Módulo de negocio: Tarjetas (RF-NEG-02 a 06, RF-NEG-09, RD-04, RD-07, RD-09)

Una tarjeta nace **Activa**. Si acumula 3 transacciones declinadas en 60 minutos, el sistema la pasa a **BloqueoSuave**. Un agente de fraude (usuario Estándar) registra la respuesta del cliente: si la reconoce vuelve a Activa; si no, pasa a **BloqueoTotal**, que solo se levanta con un permiso aprobado por un Administrador. **Cancelada** (pérdida o robo) es terminal.

- Estados en un solo lugar (RF-NEG-03): `src/TrackingTiger/Negocio/Tarjetas/Dominio/EstadoTarjeta.cs`.
- Transiciones en un solo punto (RD-04), con las prohibidas explícitas (RF-NEG-04) y el estado terminal (RF-NEG-05): `src/TrackingTiger/Negocio/Tarjetas/Dominio/MaquinaEstadosTarjeta.cs`. Tablas: `docs/maquina-de-estados.md`.
- Quién ejecuta cada operación (RF-NEG-06): `src/TrackingTiger/Core/ControlAcceso/Aplicacion/CatalogoOperaciones.cs`. Sin sesión, todas responden **401**.
- RF-NEG-09: la tarjeta solo le pregunta a Gestión de permisos si el agente tiene un permiso vigente (`ServicioSolicitudesPermiso.TienePermisoVigenteAsync`); no usa los estados de la solicitud.

**Preparación** (no necesita SMTP). En una terminal CMD nueva:

1. `set DB_RUTA=%TEMP%\tt-tarjetas.db` (base de datos limpia para esta revisión).
2. `set ADMIN_CORREO_INICIAL=admin@ejemplo.com` · `set ADMIN_CLAVE_INICIAL=Clave12345` · `dotnet run --project src/TrackingTiger -- crear-admin` → usuario **1**, el Administrador.
3. `set ADMIN_CORREO_INICIAL=agente@ejemplo.com` · `dotnet run --project src/TrackingTiger -- crear-admin` → usuario **2**, el agente.
4. `dotnet run --project src/TrackingTiger` (dejar la API corriendo; las peticiones van en otra terminal o en `docs/pruebas.http`, sección «Tarjetas»).
5. Login de los dos: `POST /api/auth/login` con `{"correo":"admin@ejemplo.com","contrasena":"Clave12345"}` y con `agente@ejemplo.com`. Con el token del Administrador: `PUT /api/usuarios/2/rol` `{"rol":"Estandar"}` → **200**. El agente ahora es Estándar.

**Funcionalidades**, en orden (token del Administrador = *Admin*, token del agente = *Agente*):

1. **Emitir una tarjeta** — Agente: `POST /api/tarjetas` `{"titular":"Ana Pérez","ultimosCuatro":"4321","limiteCredito":100}` → **201** con `"id":1`, `"estado":"Activa"` y `"numeroEnmascarado":"**** 4321"`. Con `"ultimosCuatro":"12a4"` → **400** "ultimosCuatro debe tener exactamente 4 dígitos." (RD-07). Sin token → **401**.
2. **Registrar transacciones** — Agente: `POST /api/tarjetas/1/transacciones` `{"monto":40,"comercio":"Farmacia"}` → **200** "Transacción aprobada." y `"disponible":60`. Con `{"monto":500,"comercio":"Tienda en línea"}` tres veces → las dos primeras **200** "Transacción declinada: crédito disponible insuficiente."; la tercera agrega "La tarjeta pasó a BloqueoSuave por una ráfaga de declinaciones." Con la tarjeta bloqueada, una transacción se declina y el estado no cambia.
3. **Consultar la tarjeta** — Agente: `GET /api/tarjetas/1` → **200** con `"estado":"BloqueoSuave"`. `GET /api/tarjetas/999` → **404**.
4. **El cliente reconoce la actividad** — Admin: `POST /api/tarjetas/1/reconocer` → **403** "…Se requiere el rol Estándar." Agente: lo mismo → **200** `"estado":"Activa"`. (Para seguir, repetir las tres transacciones de 500 del paso 2: vuelve a BloqueoSuave.)
5. **El cliente no reconoce la actividad** — Agente: `POST /api/tarjetas/1/no-reconocer` `{"nota":""}` → **400** "Para pasar a BloqueoTotal se exige una nota." y no cambia. Con `{"nota":"El cliente no reconoce las compras."}` → **200** `"estado":"BloqueoTotal"`. Ahora `POST /api/tarjetas/1/reconocer` → **400** "Esta operación solo aplica a una tarjeta en BloqueoSuave…".
6. **Levantar el Bloqueo Total (con Gestión de permisos)** — Agente: `POST /api/tarjetas/1/levantar-bloqueo-total` `{"nota":"Validado por llamada."}` → **403** "Para levantar un Bloqueo Total necesitas el permiso levantar-bloqueo-total aprobado por un Administrador y vigente." Agente: `POST /api/permisos/solicitudes` `{"permiso":"levantar-bloqueo-total"}` → **201** Pendiente (anotar su `id`). Repetir el levantamiento → **403** otra vez (la solicitud no está aprobada). Admin: `POST /api/permisos/solicitudes/{id}/aprobar` `{"minutosVigencia":30}` → **200**. Agente: repetir el levantamiento → **200** `"estado":"Activa"`.
7. **Cancelar por pérdida o robo** — Agente: `POST /api/tarjetas/1/cancelar` `{"nota":"Robo reportado por el cliente."}` → **200** `"estado":"Cancelada"`. Estado terminal: `POST /api/tarjetas/1/reconocer`, `/no-reconocer` o `/levantar-bloqueo-total` → **400** y sigue Cancelada.
8. **Historial de transiciones** — Agente: `GET /api/tarjetas/1/historial` → **403** "…Se requiere el rol Administrador." Admin: lo mismo → **200** con cada transición: estado anterior y nuevo, `ejecutadoPor` ("Sistema" o el nombre del agente), nota y fecha.
9. **RD-09** — Detener la API (`Ctrl+C`) y ejecutar otra vez `dotnet run --project src/TrackingTiger` (misma terminal, mismo `DB_RUTA`): `GET /api/tarjetas/1` sigue en `Cancelada`.

### Gestión de permisos (RF-GP-01 a 07, RD-04, RD-06, RD-07, RD-09)

Un usuario Estándar pide permiso para ejecutar una operación concreta (por ahora `listar-usuarios`). Al aprobar, el Administrador elige cuántos minutos durará el permiso (`minutosVigencia`, de 1 a 43200 = 30 días); al vencer, el permiso deja de servir solo y el usuario puede pedirlo de nuevo.

- Transiciones en un solo lugar (RD-04): `src/TrackingTiger/Core/Permisos/Dominio/MaquinaEstadosSolicitud.cs`. Permitidas: Pendiente → Aprobada (Administrador), Aprobada → Aplicada (el sistema, automática), Pendiente → Rechazada (Administrador, con motivo). Cualquier otra se rechaza y el estado no cambia.
- Estados: `src/TrackingTiger/Core/Permisos/Dominio/EstadoSolicitud.cs`. La vigencia no es un estado de la solicitud: vive en el permiso otorgado (`PermisoOtorgado`, tabla `PermisosOtorgados`).
- Quién ejecuta cada operación: `src/TrackingTiger/Core/ControlAcceso/Aplicacion/CatalogoOperaciones.cs`, verificado en el servidor (RD-06).

**Preparación** (no necesita SMTP: los dos usuarios se crean con `crear-admin`). En una terminal CMD nueva:

1. `set DB_RUTA=%TEMP%\tt-permisos.db` (base de datos limpia para esta revisión).
2. `set ADMIN_CORREO_INICIAL=admin@ejemplo.com` · `set ADMIN_CLAVE_INICIAL=Clave12345` · `dotnet run --project src/TrackingTiger -- crear-admin` → usuario **1**, el Administrador.
3. `set ADMIN_CORREO_INICIAL=ana@ejemplo.com` · `dotnet run --project src/TrackingTiger -- crear-admin` → usuario **2** (Ana).
4. `dotnet run --project src/TrackingTiger` (dejar la API corriendo; las peticiones van en otra terminal o en `docs/pruebas.http`).
5. Login de los dos: `POST /api/auth/login` con `{"correo":"admin@ejemplo.com","contrasena":"Clave12345"}` y con `ana@ejemplo.com`. Con el token del Administrador: `PUT /api/usuarios/2/rol` `{"rol":"Estandar"}` → **200**. Ana ahora es Estándar.

**Criterios**, en orden (token del Administrador = *Admin*, token de Ana = *Ana*):

1. Ana: `GET /api/usuarios` → **403** "…Se requiere el rol Administrador o un permiso aprobado y vigente." (todavía no tiene el permiso).
2. **RF-GP-01** — Ana: `POST /api/permisos/solicitudes` `{"permiso":"listar-usuarios"}` → **201** con `"estado":"Pendiente"` e `"id":1`. Repetirlo → **409** "Ya tienes una solicitud pendiente para ese permiso." Con `{"permiso":"cambiar-rol"}` → **400** "Ese permiso no se puede solicitar…" (RD-07).
3. **RF-GP-02** — Admin: `GET /api/permisos/solicitudes/pendientes` → **200** con la solicitud 1. Ana: el mismo endpoint → **403**; Ana: `GET /api/permisos/solicitudes/mias` → **200** solo con las suyas.
4. **RF-GP-03 y RF-GP-05** — Admin: `POST /api/permisos/solicitudes/1/aprobar` `{"minutosVigencia":2}` → **200** con `"estado":"Aplicada"`, `"aprobadorId":1`, `fechaResolucion` (cuándo) y `permisoVigenteHasta`. Sin `minutosVigencia` → **400**.
5. **RF-GP-05** — Ana: `GET /api/usuarios` → **200** con la lista, sin ningún paso manual. Esperar 2 minutos y repetir → **403**: el permiso venció solo. Mientras está vigente, pedirlo otra vez → **409** "Ya tienes ese permiso vigente hasta…".
6. **RF-GP-06** — Admin: aprobar otra vez la solicitud 1 → **400** "La solicitud ya está en Aplicada: no puede cambiar de estado."; `GET /api/permisos/solicitudes/mias` (Ana) muestra que sigue en `Aplicada`.
7. **RF-GP-04** — Ana crea otra solicitud (id 2). Admin: `POST /api/permisos/solicitudes/2/rechazar` `{"motivo":"   "}` → **400** "Para pasar a Rechazada se exige un motivo escrito." y sigue Pendiente. Con `{"motivo":"No lo necesita."}` → **200** `"estado":"Rechazada"`, `rechazadaPorId`, `motivoRechazo` y `fechaResolucion`.
8. **RF-GP-06** — Admin: `POST /api/permisos/solicitudes/2/aprobar` `{"minutosVigencia":5}` → **400** "La solicitud ya está en Rechazada: no puede cambiar de estado." (de Rechazada no se pasa a Aplicada).
9. **RF-GP-07** — Ana crea otra solicitud (id 3). Admin: `PUT /api/usuarios/2/rol` `{"rol":"Administrador"}`. Ana (ahora Administradora): `POST /api/permisos/solicitudes/3/aprobar` `{"minutosVigencia":5}` → **400** "No puedes aprobar ni rechazar tu propia solicitud."; lo mismo con `/rechazar`. La solicitud 3 sigue en `Pendiente`.
10. **RD-09** — Detener la API (`Ctrl+C`) y ejecutar otra vez `dotnet run --project src/TrackingTiger` (misma terminal, mismo `DB_RUTA`): `GET /api/permisos/solicitudes/pendientes` sigue mostrando la solicitud 3.

## Pruebas

Desde la raíz del repositorio, en un clon limpio (no necesita variables de entorno ni levantar la aplicación):

```
dotnet test
```

Ejecuta toda la suite de `tests/TrackingTiger.Pruebas` (xUnit). Las pruebas de Gestión de permisos están en `tests/TrackingTiger.Pruebas/Permisos/` y no levantan la aplicación (RD-12):

- `MaquinaEstadosSolicitudPruebas.cs` ejercita `MaquinaEstadosSolicitud` directamente, sin base de datos.
- `ServicioSolicitudesPermisoPruebas.cs` ejercita `ServicioSolicitudesPermiso` con una base SQLite en memoria y un reloj fijo; cada prueba tiene su propia base vacía.

Las pruebas del módulo de negocio están en `tests/TrackingTiger.Pruebas/Tarjetas/` y tampoco levantan la aplicación:

- `MaquinaEstadosTarjetaPruebas.cs` ejercita `MaquinaEstadosTarjeta` directamente, sin base de datos: una prueba por cada fila de las tablas de `docs/maquina-de-estados.md`, el estado terminal y las condiciones.
- `IntegracionTarjetasPermisosPruebas.cs` es la prueba de integración: usa `ServicioTarjetas` y `ServicioSolicitudesPermiso` **reales** (sin dobles) sobre una base SQLite en memoria. Verifica las dos caras: levantar un Bloqueo Total se rechaza mientras la solicitud no está aprobada (pendiente o rechazada) y se permite después de que un Administrador la aprueba.

Las pruebas de Auditoría están en `tests/TrackingTiger.Pruebas/Auditoria/`: cada una lleva en su comentario el criterio de `docs/criterios-auditoria.md` que verifica.

| Asignación 4 | Pruebas |
|---|---|
| RF-AUD-02 — resolución de solicitudes | `Aprobar_RegistraQuienAproboConTodosLosDatos`, `Rechazar_RegistraElMotivo` |
| RF-AUD-03 — subida y eliminación de documentos | `SubirYEliminarDocumento_GeneranUnRegistroCadaUno`, `EliminarMientrasOtraPeticionLoElimina_NoDejaUnSegundoRegistro` |
| RF-AUD-04 — rol, desactivación y reactivación | `CambiarRol_RegistraElRolAnteriorYElNuevo`, `Desactivar_RegistraQuienLoHizoYElEstadoAnteriorYElNuevo`, `Reactivar_RegistraQuienLoHizoYElEstadoAnteriorYElNuevo`, `OperacionSinCambio_RespondeExitoSinCrearRegistro`, `CambioSimultaneoDelMismoUsuario_NoDejaUnSegundoRegistroConUnValorAnteriorFalso` |
| RF-AUD-05 — restablecimiento propio y forzado | `RestablecerConCodigo_LoRegistraComoIniciadoPorElUsuarioSinGuardarSecretos`, `ForzarRestablecimiento_LoRegistraComoIniciadoPorElAdministrador`, `CambiarContrasenaPropia_LoRegistraComoIniciadoPorElUsuario` |
| RF-AUD-06 — sin edición ni borrado | `LaAuditoriaSoloTieneOperacionesDeConsulta`, `ModificarOBorrarUnRegistro_SeRechazaYElRegistroNoCambia` |
| RF-AUD-07 — solo el Administrador consulta | `ConsultarHistorial_ComoEstandar_SeRechazaCon403`, `ConsultarHistorial_ComoAdministrador_PasaElFiltro`, `ConsultarHistorial_SinSesion_PideAutenticarse`, `Consulta_FiltraPorUsuarioYPorEntidad`, `Consulta_FiltraPorRangoDeDiasIncluyendoElUltimoSegundo` |
| RD-09 — arrancar tras un corte | `CandadoQueQuedoTomado_SeLiberaAlIniciarElServidor` |

Cada prueba crea sus propios datos, así que son independientes y pasan en cualquier orden; cada una marca sus fases `Preparar`, `Actuar` y `Verificar` y lleva un comentario con el requisito o la fila de la tabla que verifica.

**Máquina de estados de la Tarjeta** (filas de `docs/maquina-de-estados.md`):

| Fila | Prueba |
|---|---|
| Permitida 1 — Activa → BloqueoSuave (sistema) | `IntentarTransicion_ActivaABloqueoSuavePorElSistema_SePermiteYQuedaEnElHistorialSinUsuario` |
| Permitida 2 — BloqueoSuave → Activa | `IntentarTransicion_BloqueoSuaveAActivaPorUnAgente_SePermite` |
| Permitida 3 — BloqueoSuave → BloqueoTotal | `IntentarTransicion_BloqueoSuaveABloqueoTotalPorUnAgenteConNota_SePermite` |
| Permitida 4 — BloqueoTotal → Activa | `IntentarTransicion_BloqueoTotalAActivaPorUnAgenteConNota_SePermite` |
| Permitida 5 — Activa → Cancelada | `IntentarTransicion_ActivaACanceladaPorUnAgenteConNota_SePermite` |
| Permitida 6 — BloqueoSuave → Cancelada | `IntentarTransicion_BloqueoSuaveACanceladaPorUnAgenteConNota_SePermite` |
| Permitida 7 — BloqueoTotal → Cancelada | `IntentarTransicion_BloqueoTotalACanceladaPorUnAgenteConNota_SePermite` |
| Prohibida 1 — Activa → BloqueoTotal | `IntentarTransicion_ActivaABloqueoTotal_SeRechazaYElEstadoNoCambia` |
| Prohibida 2 — BloqueoTotal → BloqueoSuave | `IntentarTransicion_BloqueoTotalABloqueoSuave_SeRechazaYElEstadoNoCambia` |
| Prohibida 3 — Cancelada → Activa | `IntentarTransicion_CanceladaAActiva_SeRechazaYElEstadoNoCambia` |
| Estado terminal — de Cancelada no se sale | `IntentarTransicion_DesdeCancelada_NoSaleANingunEstado`, `EsTerminal_Cancelada_NingunaTransicionParteDeEse` |
| Condiciones | `IntentarTransicion_ActivaABloqueoSuavePorUnAgente_SeRechazaYElEstadoNoCambia`, `IntentarTransicion_BloqueoSuaveAActivaSinAgente_SeRechazaYElEstadoNoCambia`, `IntentarTransicion_BloqueoSuaveABloqueoTotalSinNota_SeRechazaYElEstadoNoCambia`, `IntentarTransicion_BloqueoTotalAActivaSinNota_SeRechazaYElEstadoNoCambia`, `IntentarTransicion_ConOrigenExigidoDistintoDelActual_SeRechazaYElEstadoNoCambia` |

**Integración con Gestión de permisos:** `LevantarBloqueoTotalAsync_ConLaSolicitudPendiente_SeRechazaYLaTarjetaSigueEnBloqueoTotal`, `LevantarBloqueoTotalAsync_ConLaSolicitudRechazada_SeRechazaYLaTarjetaSigueEnBloqueoTotal`, `LevantarBloqueoTotalAsync_DespuesDeQueUnAdministradorApruebaLaSolicitud_LaTarjetaVuelveAActiva`.

**Gestión de permisos:**

| Requisito | Pruebas |
|---|---|
| RF-GP-01 — la solicitud nace en Pendiente | `CrearAsync_EstandarPideUnPermiso_LaSolicitudNaceEnPendiente` |
| RF-GP-02 — un Estándar no ve las solicitudes de otros | `ListarDeUsuarioAsync_Estandar_NoVeLasSolicitudesDeOtrosUsuarios`, `ListarPendientesAsync_Administrador_VeLasPendientesDeTodosLosUsuarios` |
| RF-GP-03 — queda registrado quién aprobó y cuándo | `Aprobar_SolicitudPendiente_QuedaAprobadaConQuienAproboYCuando`, `AprobarAsync_Administrador_RegistraQuienAproboYCuando`, `AprobarAsync_UsuarioEstandar_SeRechazaYLaSolicitudSiguePendiente` |
| RF-GP-04 — sin motivo, el rechazo no se completa | `Rechazar_SinMotivoEscrito_SeRechazaYSigueEnPendiente`, `RechazarAsync_SinMotivo_SeRechazaYLaSolicitudSiguePendiente`, `Rechazar_SolicitudPendienteConMotivo_QuedaRechazadaConElMotivo`, `RechazarAsync_AdministradorConMotivo_QuedaRechazadaConElMotivo`, `RechazarAsync_UsuarioEstandar_SeRechazaYLaSolicitudSiguePendiente` |
| RF-GP-05 — tras aprobar llega a Aplicada y el permiso queda efectivo | `AprobarAsync_Pendiente_LlegaAAplicadaYElPermisoQuedaVigente`, `PermisoOtorgado_AlLlegarSuVencimiento_DejaDeEstarVigente` |
| RF-GP-06 — solo las transiciones de la tabla | `Permitidas_SoloContieneLasTransicionesDeLaTabla`, `Aprobar_SolicitudYaAplicada_SeRechazaYElEstadoNoCambia`, `AprobarAsync_DosVeces_LaSegundaSeRechazaYNadaCambia`, `Aplicar_SolicitudRechazada_SeRechazaYElEstadoNoCambia`, `Aplicar_SolicitudPendiente_SeRechazaYSigueEnPendiente`, `Rechazar_SolicitudAprobada_SeRechazaYElEstadoNoCambia`, `Rechazar_SolicitudAplicada_SeRechazaYElEstadoNoCambia`, `RechazarAsync_SolicitudAplicada_SeRechazaYSigueAplicada` |
| RF-GP-07 — nadie resuelve su propia solicitud | `Aprobar_PropiaSolicitud_SeRechazaYSigueEnPendiente`, `Rechazar_PropiaSolicitud_SeRechazaYSigueEnPendiente`, `AprobarAsync_AdministradorSobreSuPropiaSolicitud_SeRechazaYSiguePendiente`, `RechazarAsync_AdministradorSobreSuPropiaSolicitud_SeRechazaYSiguePendiente` |

**Regresión de la Asignación 3** (`docs/auditoria-asignacion-3.md`, `docs/bitacora-asignacion-3.md`). Cada prueba falla sobre el código anterior a la corrección de su hallazgo. Las peticiones simultáneas se simulan con `BaseEnMemoria.Simultaneo`, que guarda el cambio de «otra petición» justo antes que la operación probada.

| Hallazgo | Pruebas |
|---|---|
| H-01 — aprobar y rechazar a la vez | `Aprobar_MientrasOtraPeticionLaRechaza_NoOtorgaElPermisoNiAvisaLaAprobacion` |
| H-02 — Bloqueo Suave repetido | `Declinacion_MientrasOtraPeticionYaBloqueo_NoBloqueaNiAvisaOtraVez`, `Compra_MientrasOtraPeticionConsumioElCredito_SeDeclina` |
| H-03 — solicitudes repetidas simultáneas | `Crear_MientrasOtraPeticionCreaLaMisma_SeRechazaComoYaPendienteSinAvisar` |
| H-04 — comercio partido en el reporte | `Reporte_UneElMismoComercioConMayusculasOEspaciosDistintos` |
| H-05 — remitente mal escrito | `RemitenteInvalido_NoSumaIntentos_YElCorreoSiguePendiente` |
| H-06 — destinatario inválido | `Encolar_DestinatarioInvalido_SeRechazaSinCrearCorreo` |
| H-07 — fechas sin zona horaria | `FechasLeidasDeLaBase_SiguenEnUtcConLaMismaHora`, `FechasOpcionales_TambienSeLeenEnUtc` |

Para reproducir los hallazgos con la aplicación levantada (puerto 5077 libre, base de datos temporal):

```
powershell -ExecutionPolicy Bypass -File docs\auditoria-asignacion-3.ps1
```

## Defectos

### Práctica 3 (módulo de negocio)

Cada etiqueta `practica-3-defecto-N` planta un defecto sobre `practica-3` (solo código de producción); con él, `dotnet test` falla al menos en la prueba indicada.

1. `IntentarTransicion_ActivaABloqueoTotal_SeRechazaYElEstadoNoCambia`: una tarjeta Activa no puede pasar directo a BloqueoTotal; el intento se rechaza y sigue Activa.
2. `IntentarTransicion_DesdeCancelada_NoSaleANingunEstado` (también `EsTerminal_Cancelada_NingunaTransicionParteDeEse` e `IntentarTransicion_CanceladaAActiva_SeRechazaYElEstadoNoCambia`): de Cancelada no se sale hacia ningún estado.
3. `IntentarTransicion_ActivaABloqueoSuavePorUnAgente_SeRechazaYElEstadoNoCambia`: el Bloqueo Suave solo lo pone el sistema; si lo intenta un agente se rechaza y la tarjeta sigue Activa.
4. `LevantarBloqueoTotalAsync_ConLaSolicitudPendiente_SeRechazaYLaTarjetaSigueEnBloqueoTotal` (también `LevantarBloqueoTotalAsync_ConLaSolicitudRechazada_SeRechazaYLaTarjetaSigueEnBloqueoTotal`), prueba de integración: sin un permiso aprobado en Gestión de permisos, levantar el Bloqueo Total se rechaza y la tarjeta sigue en BloqueoTotal.

### Práctica 2 (Gestión de permisos)

Defectos de la variante B (Práctica 2). Cada etiqueta `practica-2-defecto-N` planta uno sobre `practica-2`; con él, `dotnet test` falla al menos en la prueba indicada.

1. **RF-GP-04** — `RechazarAsync_SinMotivo_SeRechazaYLaSolicitudSiguePendiente` (también `Rechazar_SinMotivoEscrito_SeRechazaYSigueEnPendiente`): un rechazo con motivo vacío o de solo espacios no se completa y la solicitud sigue Pendiente.
2. **RF-GP-06** — `Rechazar_SolicitudAprobada_SeRechazaYElEstadoNoCambia` (también `Permitidas_SoloContieneLasTransicionesDeLaTabla`): una solicitud Aprobada no puede pasar a Rechazada.
3. **RF-GP-03** — `AprobarAsync_UsuarioEstandar_SeRechazaYLaSolicitudSiguePendiente`: un usuario Estándar que intenta aprobar recibe un rechazo y no se otorga ningún permiso.
4. **RF-GP-07** — `AprobarAsync_AdministradorSobreSuPropiaSolicitud_SeRechazaYSiguePendiente` (también `AprobarAsync_Administrador_RegistraQuienAproboYCuando`): un Administrador no puede resolver su propia solicitud y sí puede resolver las de otros.
5. **RF-GP-06** — `RechazarAsync_SolicitudAplicada_SeRechazaYSigueAplicada` (también `Rechazar_SolicitudAplicada_SeRechazaYElEstadoNoCambia`): una solicitud ya Aplicada no puede rechazarse.
6. **RF-GP-03** — `AprobarAsync_Administrador_RegistraQuienAproboYCuando` (también `Aprobar_SolicitudPendiente_QuedaAprobadaConQuienAproboYCuando`): al aprobar queda registrado el id del Administrador que aprobó y la fecha de la aprobación.

## Estructura

Cada módulo del Core, y el módulo de negocio, tiene sus propias capas (RD-01, RD-02; ver
[ADR 0002](docs/adr/0002-capas-por-modulo.md)):

| Capa | Qué contiene | Puede usar |
|---|---|---|
| `Api/` | Controladores HTTP y cuerpos de las peticiones. Solo traducen HTTP ↔ servicio | Aplicacion, Dominio |
| `Aplicacion/` | Servicios con las reglas de cada caso de uso, sus resultados y las interfaces que necesita (puertos) | Dominio, `Persistencia` |
| `Dominio/` | Entidades, estados, máquinas de estados y reglas puras. No conoce la base de datos ni HTTP | Solo Dominio y `Comun` |
| `Infraestructura/` | Implementaciones técnicas: SMTP, SeaweedFS, API de tasas, hash de contraseñas, mapeos de EF Core | Aplicacion, Dominio |

`tests/TrackingTiger.Pruebas/Arquitectura/CapasPruebas.cs` comprueba estas reglas en cada `dotnet test`.

```
TrackingTiger.sln         Solución: agrupa la aplicación y sus pruebas (dotnet build / dotnet test)
src/TrackingTiger/        La aplicación
  Core/                   Piezas comunes (no depende de Negocio, RD-03)
    ControlAcceso/        Usuarios, sesiones, roles, catálogo de operaciones, recuperación
      Api/ Aplicacion/ Dominio/ Infraestructura/
    Correo/               Cola de correos, procesador, consulta y enviador SMTP
      Api/ Aplicacion/ Dominio/ Infraestructura/
    Documentos/           Manejador de documentos (archivos en SeaweedFS)
      Api/ Aplicacion/ Dominio/ Infraestructura/
    Notificaciones/       Bandeja interna y canal de correo
      Api/ Aplicacion/ Dominio/
    Permisos/             Gestión de permisos y su máquina de estados
      Api/ Aplicacion/ Dominio/
    Reportes/             Reporte de solicitudes y rango de fechas
      Api/ Aplicacion/
    Auditoria/            Registro de auditoría (solo inserción) y su consulta
      Api/ Aplicacion/ Dominio/
    Comun/                Compartido: reloj único (IReloj) y resultado de validación
    Persistencia/         Compartido: ContextoDatos (EF Core + SQLite) y reintento por concurrencia
    Web/                  Compartido: manejo global de errores (RD-08)
  Negocio/Tarjetas/       Tarjeta, transacciones, historial, su máquina de estados, servicio y endpoints
    Api/ Aplicacion/ Dominio/ Infraestructura/
  Migrations/             Migraciones de EF Core (se aplican solas al iniciar)
tests/TrackingTiger.Pruebas/  Pruebas automatizadas con xUnit (RD-12), una carpeta por pieza
docs/                     pruebas.http, maquina-de-estados.md, requisitos, ADR y bitácoras
```

## Notas

- `bin/`, `obj/`, `trackingtiger.db` y `.env.cmd` están ignorados por Git.
- Ningún mensaje al usuario expone trazas, rutas ni consultas (RD-08); los errores inesperados responden 500 con un mensaje genérico.
- Todas las fechas se guardan en UTC desde un único reloj (`IReloj`, RD-11).
