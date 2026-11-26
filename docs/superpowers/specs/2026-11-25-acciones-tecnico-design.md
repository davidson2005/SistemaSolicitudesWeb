# Tramo 3c: acciones del técnico sobre la orden (diseño corto)

Fecha: 2026-11-25. Rama `mejoras-arquitectura`.

## Intención

Cuando el técnico ya está trabajando en una orden, necesita poder detenerla, retomarla y declararla terminada. Hoy la orden llega a `EnProceso` (camino A: al emitir el dictamen sin compra) y de ahí no se mueve; `TrabajoRealizado` existe en la entidad y nadie lo llena. Sin esto no se puede llegar a `FinalizadaTecnico`, que es la puerta del tramo 5 (cierre por el jefe ejecutor).

## Metas

- El técnico asignado pausa, reanuda y finaliza su orden.
- Cada acción deja registro en la bitácora y respeta el control de concurrencia, igual que `IniciarDiagnosticoAsync`.
- Una migración pequeña, `AmpliarTrabajoRealizado`: la columna `TrabajoRealizado` era `nvarchar(200)` y el informe puede medir hasta 1000 (decisión de David, 2026-11-25). No se aplica hasta que él lo pida.

## No metas

- No hay acción "iniciar reparación". El camino A entra a `EnProceso` al emitir el dictamen y el camino B entra cuando la autorización llegue a `Autorizada` (tramo 4). Un botón aparte crearía dos entradas al mismo estado.
- ~~No se registra consumo de material~~ Actualización 2026-11-25 (decisión de David): al finalizar, el técnico declara los materiales usados y el sistema los descuenta del almacén (saldo, `MovimientoInventario` de salida y `OrdenMaterial`, en un solo guardado; rechaza si no alcanza el stock; el saldo es token de concurrencia). Sigue fuera el préstamo de herramientas (`OrdenHerramienta`).
- ~~No se atienden las órdenes externas~~ Actualización 2026-11-25 (decisión de David): en una orden externa pausa, reanuda y finaliza el jefe ejecutor (o SUPER_ADMIN), sin descontar material. Sigue pendiente la ENTRADA de una externa a `EnProceso`: nace `Asignada` sin técnico y no pasa por diagnóstico; cotización, autorización y arranque son del tramo 4. Hasta entonces esas tres acciones no alcanzan a una orden externa real.
- La bitácora queda inmutable por trigger (`TR_Bitacora_Inmutable`, migración `BitacoraInmutable`).
- El jefe no pausa ni finaliza en nombre del técnico.

## Enfoques considerados

- **A. Los tres métodos dentro de `DictamenService`.** Lo más corto, pero ese servicio ya junta diagnóstico, dictamen y fotos.
- **B. Servicio nuevo `EjecucionService` (elegido por David).** Una clase pequeña por tema, como `OrdenService` y `DictamenService`.
- **C. Método genérico `CambiarEstado` con tabla de transiciones.** Demasiada maquinaria para tres transiciones; se reconsidera si el tramo 4 agrega muchas más.

## Diseño

`IEjecucionService` / `EjecucionService` en `SistemaSolicitudesApplication/Ordenes/`, registrado en la inyección de dependencias junto a los otros servicios. Cada método: exige sesión con `Id` y rol `Tecnico`, busca la orden con `OrdenesVisibles.Para`, comprueba que `TecnicoIdAsignado` sea el usuario, valida el estado, cambia el estado, agrega el registro de bitácora y guarda; un `DbUpdateConcurrencyException` devuelve conflicto.

| Acción | Estado de origen | Estado destino | Datos | Bitácora |
|---|---|---|---|---|
| Pausar | `EnProceso` | `EnPausa` | `motivo` obligatorio, máx. 500 caracteres | "Reparación pausada" (el motivo va en el detalle) |
| Reanudar | `EnPausa` | `EnProceso` | ninguno | "Reparación reanudada" |
| Finalizar | `EnProceso` | `FinalizadaTecnico` | `trabajoRealizado` obligatorio, máx. 1000 caracteres, se guarda en `OrdenDeTrabajo.TrabajoRealizado` | "Trabajo finalizado" |

Rutas en `OrdenesController`, todas `[Authorize(Roles = Rol.Tecnico)]`:

- `PUT api/Ordenes/{numControl}/Pausa` con `{ motivo }`
- `PUT api/Ordenes/{numControl}/Reanudar`
- `PUT api/Ordenes/{numControl}/Finalizar` con `{ trabajoRealizado }`

Constantes nuevas en `AccionBitacora`: `ReparacionPausada`, `ReparacionReanudada`, `TrabajoFinalizado`.

## Lo que se deja al implementador

Nombres exactos de los DTO de entrada, el texto de los mensajes de error (en el estilo de los servicios existentes) y si el límite de longitud va como constante del servicio o de la entidad.

## Pruebas

Solo cuando David las pida (acuerdo vigente).
