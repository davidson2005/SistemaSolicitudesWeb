# Tramo 4: autorización de gastos (diseño)

Fecha: 2026-11-25. Rama `mejoras-arquitectura`. Proyecto del Instituto Tecnológico de Campeche.

## Intención

Cuando una reparación necesita comprar una refacción o contratar a un proveedor, el gasto debe pasar por tres revisiones antes de que el trabajo arranque: el jefe ejecutor valida el dictamen, el subdirector de Servicios Administrativos da el visto bueno y Recursos Financieros confirma que hay dinero en la partida y adjunta la cotización. Hoy el dictamen con compra deja la orden en `EnDiagnostico` con `Autorizacion = PorValidar` y nada la mueve; la orden externa nace `Asignada` sin pasar por ninguna revisión. Este tramo cierra ese hueco y deja un historial de auditoría de quién autorizó cada gasto.

## Metas

- La orden con compra recorre `PorValidar` → `PorVoBo` → `PorPresupuesto` → `Autorizada`, o termina en `Rechazada`.
- Al quedar `Autorizada`, la orden pasa sola a `EnProceso` (la interna desde `EnDiagnostico`, la externa desde `Asignada`). No hay acción "iniciar".
- Toda orden externa pasa por la autorización completa. Nace en `PorVoBo` (el jefe ejecutor que la crea cuenta como la validación) y no tiene dictamen.
- Finanzas captura la partida, confirma o cambia el monto y sube la cotización. Todo queda como evidencia que no se edita ni se borra.
- Cada decisión (aprobar, rechazar, reabrir, cancelar) queda en una tabla inmutable propia que la purga de la bitácora no toca.

## No metas

- Correos de aviso a quien debe actuar (fase 4 del plan). Aquí solo el backend y la bitácora.
- Catálogo de partidas ni validación del saldo de la partida: Finanzas lo comprueba fuera del sistema y el sistema solo guarda el número de 5 dígitos.
- Umbrales de monto: el camino B siempre pasa por el subdirector (decisión de David, 2026-11-18).
- Pantallas web de estos roles (fase 2).
- Separar al `JEFE_EJECUTOR` por ramo (Mantenimiento o Cómputo) y el cierre por el jefe ejecutor (tramo 5).
- Editar o reemplazar el dictamen. Sigue inmutable: un rechazo no se corrige editando, se corrige reabriendo con una nota.
- Una cancelación general de órdenes. `Cancelar` aquí solo existe para una orden con autorización `Rechazada`.

## Constraints

- Backend actual: capas `Core`, `Application`, `Infrastructure`, `ApiWeb`; servicios con `ResultadoServicio`, `IUsuarioActual`, `OrdenesVisibles`, bitácora con `RegistroBitacora.Crear` y `AccionBitacora`, almacén de archivos `IAlmacenEvidencias`, triggers de inmutabilidad en SQL Server (patrón de `Dictamen`, `EvidenciasDictamen` y `Bitacora`).
- La bitácora se purga a los 2 años (`dbo.usp_PurgarBitacora`); por eso el historial de autorización no puede depender de ella.
- `Detalle` de la bitácora mide 500 caracteres.
- Acuerdo de trabajo vigente: las pruebas xUnit se escriben solo cuando David las pida.

## Enfoques considerados

- **A. Campos en la orden más la bitácora.** La orden guarda partida, monto y quién y cuándo en cada paso; los rechazos viven solo en la bitácora. Es lo más chico, pero tras un rechazo y una reapertura las columnas solo guardan la última ronda y la purga de 2 años borraría quién autorizó el gasto.
- **B. Tabla inmutable de decisiones (elegido por David).** Una fila por decisión, con trigger de inmutabilidad, fuera de la purga. La orden guarda solo la partida y el monto vigentes. Cuesta una tabla y un trigger más y duplica un poco la bitácora, pero cada ronda queda completa y el PDF de auditoría del tramo 5 la lee directo.

## Diseño

### Datos

En `OrdenDeTrabajo`: `Partida` (`nvarchar(5)`, nulo, solo dígitos) y `MontoAutorizado` (`decimal(18,2)`, nulo). Se llenan al autorizar. `Autorizacion` pasa a ser token de concurrencia, igual que `Estado` y `TecnicoIdAsignado`.

Tabla nueva `DecisionesAutorizacion` (solo se inserta): `Id`, `Num_Control`, `Paso` (el valor de `Autorizacion` en que estaba la orden: `PorValidar`, `PorVoBo`, `PorPresupuesto` o `Rechazada`), `Decision` (`Aprobada`, `Rechazada`, `Reabierta`, `Cancelada`), `UsuarioId`, `Fecha`, `Motivo` (500, nulo), `Partida` y `MontoAutorizado` (solo en la aprobación de Finanzas). Trigger `TR_DecisionesAutorizacion_Inmutable` que bloquea `UPDATE` y `DELETE`.

Tabla nueva `CotizacionesOrden` (solo se inserta, una por orden: índice único en `Num_Control`): `Id`, `Num_Control`, `UsuarioId`, `NombreArchivo`, `TipoContenido`, `Tamano`, `HashSha256`, `Fecha`. Mismo patrón y mismas reglas que `EvidenciaDictamen`, con trigger de inmutabilidad. Acepta PDF, JPG y PNG de hasta 5 MB. Se reconoce el tipo por el contenido real (el PDF empieza con `%PDF-` y trae `%%EOF` cerca del final), nunca por la extensión. El almacén de archivos hoy dice que solo genera `.jpg` y `.png`: hay que permitir `.pdf`. El archivo se sirve siempre con el tipo detectado y `X-Content-Type-Options: nosniff`.

Una migración nueva (`AutorizacionDeGastos`) con las dos tablas, las dos columnas de la orden, un `CHECK` de que `Partida` sean 5 dígitos y los dos triggers. `docs\permisos-cuenta-api.sql` se actualiza para que la cuenta de la API pueda insertar en las tablas nuevas y no actualizar ni borrar.

### Flujo y permisos

| Acción | Quién | Orden antes | Orden después | Datos |
|---|---|---|---|---|
| Validar | `JEFE_EJECUTOR`, `SUPER_ADMIN` | `PorValidar` | `PorVoBo` | ninguno |
| Dar visto bueno | `SUBDIR_ADMIN`, `SUPER_ADMIN` | `PorVoBo` | `PorPresupuesto` | ninguno |
| Autorizar | `FINANZAS`, `SUPER_ADMIN` | `PorPresupuesto` | `Autorizada` y `Estado = EnProceso` | partida, monto, cotización; motivo si el monto cambió |
| Rechazar | el rol del paso en que está (los tres de arriba) | `PorValidar`, `PorVoBo` o `PorPresupuesto` | `Rechazada`, el `Estado` no cambia | motivo obligatorio |
| Reabrir | `JEFE_EJECUTOR`, `SUPER_ADMIN` | `Rechazada` | `PorValidar` (interna) o `PorVoBo` (externa) | motivo obligatorio (la nota) |
| Cancelar | `JEFE_EJECUTOR`, `SUPER_ADMIN` | `Rechazada` | `Estado = Cancelada`; `Autorizacion` queda `Rechazada` | motivo obligatorio |

Reglas:

- El monto autorizado llega precargado con `CostoEstimado` del dictamen. Si Finanzas manda uno distinto, el motivo es obligatorio. En una orden externa no hay costo estimado: el monto es obligatorio y no pide motivo.
- Monto mayor a cero, máximo 2 decimales y tope `99,999,999.99`, como el costo del dictamen. Partida de exactamente 5 dígitos.
- La orden externa nace con `Autorizacion = PorVoBo` y `Estado = Asignada`. Una orden con `Autorizacion` distinta de `NoRequiere` o `Autorizada` no puede pasar a `EnProceso` ni a ninguna acción de ejecución por ningún camino.
- Aprobar y rechazar graban en un solo guardado el cambio de la orden, la fila de decisión y el registro de bitácora. `DbUpdateConcurrencyException` devuelve conflicto, como en `EjecucionService`.
- Autorizar graba además la cotización: primero el archivo, luego una sola grabación; si falla la base se descarta el archivo solo si está comprobado que no quedó registrado (mismo cuidado que `DictamenService.DescartarSiNoSeGuardoAsync`).
- Una orden interna con compra no necesita nada más del técnico. El dictamen no cambia.

### Servicio y rutas

`IAutorizacionService` / `AutorizacionService` en `SistemaSolicitudesApplication\Ordenes\`, registrado junto a los otros servicios. Rutas en `OrdenesController`:

- `PUT api/Ordenes/{n}/Autorizacion/Validar`
- `PUT api/Ordenes/{n}/Autorizacion/VistoBueno`
- `POST api/Ordenes/{n}/Autorizacion/Autorizar` (multipart: `partida`, `montoAutorizado`, `motivoCambioMonto`, `cotizacion`). Comprueba permisos y estado antes de leer el archivo, como `PuedeEmitirDictamenAsync`.
- `PUT api/Ordenes/{n}/Autorizacion/Rechazar` con `{ motivo }`. El atributo admite los tres roles y el servicio decide según el paso.
- `PUT api/Ordenes/{n}/Autorizacion/Reabrir` y `.../Cancelar` con `{ motivo }`.
- `GET api/Ordenes/{n}/Autorizacion`: estado, partida, monto y la lista de decisiones.
- `GET api/Ordenes/{n}/Autorizacion/Cotizacion`: el archivo.

### Quién ve qué

`Rol.VenOrdenes` incluye `SUBDIR_ADMIN` y `FINANZAS`. En `OrdenesVisibles.Para`, el subdirector ve las órdenes en `PorVoBo` y las que tengan una decisión suya; Finanzas, las que estén en `PorPresupuesto` y las que tengan una decisión suya. Ambos pueden ver el dictamen y sus fotos de las órdenes que ven (los servicios del dictamen ya filtran con `OrdenesVisibles`). Revisar cada `[Authorize(Roles = Rol.VenOrdenes)]` existente para que agregar los dos roles no abra acciones que no les tocan.

### Bitácora

Constantes nuevas en `AccionBitacora`: autorización validada, visto bueno dado, orden autorizada, autorización rechazada, autorización reabierta y orden cancelada por rechazo. El motivo y el monto van en el `Detalle` recortado a 500 caracteres.

## Lo que se deja al implementador

Nombres exactos de las entidades, enums, DTO y columnas; el texto de los mensajes de error en el estilo de los servicios existentes; si los límites van como constantes del servicio o de la entidad; cómo se detecta el PDF (una función junto a `TipoImagen`); los datos de ejemplo: la orden externa 3 de la base local es `Asignada` con técnico y `NoRequiere`, dato que ya contradice las reglas. La migración no reescribe órdenes existentes.

## Calls que tomé yo (David puede cambiarlos)

1. `SUPER_ADMIN` puede actuar en cualquiera de los tres pasos, igual que en el resto del sistema, aunque en la vida real Finanzas es otra persona.
2. Cotización: PDF, JPG o PNG, 5 MB, una por orden, sin borrar ni reemplazar.
3. Motivo obligatorio solo al rechazar, reabrir, cancelar o cambiar el monto.
4. Partida: texto de 5 dígitos, sin catálogo.
5. La orden se reabre al paso donde nace según su tipo (`PorValidar` la interna, `PorVoBo` la externa), no al paso donde se rechazó.

## Pruebas

Solo cuando David las pida (acuerdo vigente).
