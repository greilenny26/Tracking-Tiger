# Guía de uso: la interfaz web de Tracking Tiger

La interfaz es una sola página (`src/TrackingTiger/wwwroot/index.html`) que sirve la misma aplicación. No necesita
instalar nada más ni otro contenedor. Solo arma las peticiones a la API y muestra la respuesta: las reglas y los
permisos siguen en el servidor (RD-02, RD-06). Por eso un usuario Estándar ve todos los botones, pero el servidor
le responde 403 en lo que no le corresponde.

## 1. Levantar el proyecto

Desde la raíz del repositorio (la primera vez, copiar `.env.example` como `.env`):

```
docker compose up --build
```

Abrir en el navegador: **http://localhost:5000/**

Sin Docker: `dotnet run --project src/TrackingTiger` (ver «Ejecutar» en el README) y abrir la dirección que muestra.

## 2. Cómo se usa

- Arriba, las secciones: Sesión, Tarjetas, Permisos, Documentos, Notificaciones, Reportes, Administración y Auditoría.
- Cada acción es un formulario: se llenan los campos y se pulsa **Ejecutar**.
- A la derecha se ve la respuesta del servidor: código HTTP y datos. En rojo, si fue un error.
- Arriba a la derecha aparece quién inició sesión y su rol. **Cerrar sesión** la termina.

Los correos (enlace de activación y código de recuperación) se leen con `docker compose logs correo`, porque en
`.env.example` el correo está en modo consola (`SMTP_HOST=consola`).

## 3. Recorrido para probar todo

1. **Administrador.** En Sesión → Iniciar sesión, con `ADMIN_CORREO_INICIAL` y `ADMIN_CLAVE_INICIAL` de `.env`.
2. **Un agente.** Sesión → Registrarse (`ana`). Abrir el enlace de activación de `docker compose logs correo`.
3. **Tarjeta y Bloqueo Suave.** Como Administrador: Tarjetas → Emitir tarjeta (límite 100). Registrar transacción tres
   veces con monto 500: la tercera la pasa a BloqueoSuave. Como `ana`: Reconocer actividad.
4. **Permisos.** Como `ana`: Permisos → Solicitar permiso `levantar-bloqueo-total`. Como Administrador: Pendientes y
   Aprobar con `minutosVigencia` 60. Como `ana`: Notificaciones → Mis notificaciones (llega «fue aprobada»).
5. **Documentos.** Subir un archivo, Listar, Descargar y Eliminar.
6. **Reportes.** Solicitudes por día y estado; como Administrador, Riesgo por comercio.
7. **Administración.** Listar usuarios, Cambiar rol, Desactivar, Reactivar y Forzar restablecimiento.
8. **Auditoría.** Como Administrador: Historial de auditoría, con y sin filtros (`entidad=Usuario`, fechas de hoy).
   Como `ana`: la misma consulta responde **403**.

## 4. Cómo se entrega

La página está dentro del repositorio, así que se entrega igual que todo lo demás:

1. Commit en una rama `feat/frontend`, push y Pull Request a `main`; luego mezclarlo.
2. En `main`, después de mezclar: `git pull`, `git tag proyecto-final` (o el nombre que pida el profesor) y
   `git push origin proyecto-final`.
3. En Moodle: la URL del repositorio y el nombre de la etiqueta.

El profesor solo tiene que clonar, copiar `.env.example` como `.env`, ejecutar `docker compose up --build` y abrir
http://localhost:5000/.
