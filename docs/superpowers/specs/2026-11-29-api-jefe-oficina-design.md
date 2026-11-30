# API para las pantallas del jefe de oficina: diseño corto

Fecha: 2026-11-29. Primer paso del tramo "pantallas del jefe de oficina" (`JEFE_OFICINA`). David aprobó el 2026-11-29 hacer tres cambios pequeños en la API; las pantallas se diseñan después, con la API ya hecha.

## Intención

Un jefe de oficina asigna técnico a las órdenes internas (`PUT api/Ordenes/{n}/Tecnico`, ya existe). Hoy no puede decidir bien: `GET api/Ordenes` lista todas las órdenes sin filtro por estado, no trae el trabajo a realizar, el lugar ni el folio, y nada dice cuánto trabajo tiene cada técnico. Se agregan tres consultas, todas de solo lectura y sin migraciones.

## Metas

1. **Filtro por estado** en `GET api/Ordenes`: `?estado=PorAsignar,Asignada`. Nombres de `EstadoOrden` separados por coma, sin distinguir mayúsculas; sin valor, todas (como hoy). Un nombre que no existe (también un número) responde 400 `Estado no válido: X.`. Aplica a todos los roles que ya listan, sobre lo que cada rol ya ve.
2. **Detalle de una orden**: `GET api/Ordenes/{numControl}` con `OrdenDetalleDto`:
   `NumControl`, `FolioSolicitud`, `Estado`, `TipoGestion`, `Programa` (null si no es programada), `Prioridad`, `Ejecucion` (`Interno`/`Externo`), `TipoServicio`, `TrabajoARealizar`, `TrabajoRealizado` (null), `TecnicoId` (null), `Tecnico` (nombre; null), `ProveedorExterno` (null), `FechaRealizacion`, `DiasEstimados` (null), `Solicitante` (nombre), `Area` (la de la solicitud), `Edificio` (null), `LugarFalla` (null), `DescripcionSolicitud`.
   Lo ve quien ya ve esa orden (`OrdenesVisibles`); una orden que no existe o que el rol no ve responde 404 `No existe la orden N.` (no se confirma que exista). Roles del controlador: los de `VenOrdenes`.
3. **Carga de los técnicos**: `GET api/Ordenes/CargaTecnicos` → lista de `{ TecnicoId, Nombre, OrdenesAbiertas }` de todos los técnicos activos (también los de cero), por nombre. "Abierta" = orden del técnico en `Asignada`, `EnDiagnostico`, `EnProceso` o `EnPausa` (`FinalizadaTecnico` ya espera el cierre del jefe ejecutor: no es carga). Roles: `AsignanTecnico` (SUPER_ADMIN, JEFE_EJECUTOR, JEFE_OFICINA); el servicio también comprueba el rol y responde Prohibido a otro.

## No metas

- Un campo de fecha de visita en `AsignarTecnicoDto`, el área o la "oficina" de cada técnico, herramientas prestadas por técnico, ni reportes para el jefe de oficina.
- Filtros por técnico, prioridad o fecha de cierre.
- Cambiar quién ve qué órdenes (`OrdenesVisibles` no se toca).

## Antimetas

- Que un rol vea el detalle de una orden que no ve en la lista, o descubra por el 404 qué folios existen.
- Que el detalle exponga lo que otros endpoints protegen con más cuidado: contacto del proveedor, partida, monto autorizado, cotización, decisiones.
- Que un `estado` raro cause un error 500.

## Restricciones

- Application/Infrastructure como hoy: lógica en `OrdenService` (`SistemaSolicitudesApplication\Ordenes\OrdenService.cs`), DTOs en `OrdenDtos.cs`, rutas en `OrdenesController.cs` (`SolicitudesApiWeb\Controllers\`). Resultados con `ResultadoServicio` y `ComoRespuesta()`.
- La tabla de permisos `SistemaSolicitudes.Tests\Controladores\PermisosDeControladoresTests.cs` debe quedar al día: `Ordenes.Detalle` = `VenOrdenes`, `Ordenes.CargaTecnicos` = SUPER_ADMIN, JEFE_EJECUTOR, JEFE_OFICINA; y la prueba del subdirector y Finanzas suma `Ordenes.Detalle` a sus consultas.
- Las pruebas del servicio usan la base en memoria (`OrdenServiceTests`); las consultas deben traducirse también a SQL Server (se comprueba con la API real).

## Opciones

- **A. Tres consultas nuevas en `OrdenService`** (elegida): cambios mínimos, mismas reglas de visibilidad, cada una con su prueba.
- **B. Ampliar `OrdenListaDto` con lugar, trabajo y folio:** engorda cada fila de la tabla de `Admin` y hace JOINs en todas las listas. No conviene.
- **C. Usar el PDF de la orden como detalle:** no es JSON y no se puede mostrar en una pantalla de asignar. No conviene.

## Llamadas que hizo Claude (David puede corregirlas)

- `estado` acepta varios nombres separados por coma (el jefe de oficina necesita `PorAsignar` y `Asignada` juntos).
- `FinalizadaTecnico` no cuenta como carga.
- La carga incluye a los técnicos con cero órdenes.
- El detalle no incluye al proveedor de contacto ni datos de autorización.
