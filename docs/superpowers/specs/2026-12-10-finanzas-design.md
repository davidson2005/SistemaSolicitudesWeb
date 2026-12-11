# Finanzas, vistas sin conectar — Diseño

Fecha: 2026-12-10. Encargo de David: terminar todas las vistas que faltan, sin conectar.

## Para qué

Finanzas es el último paso de la autorización del gasto (jefe ejecutor valida, subdirector da visto bueno, Finanzas autoriza con partida, monto y cotización). La API ya lo tiene (`POST api/Ordenes/{n}/Autorizacion/Autorizar`, `PUT .../Rechazar`); el rol FINANZAS no tiene pantallas y hoy no puede iniciar sesión en la Web.

## Qué hace

Se habilita el rol en la Web (`Roles.Destinos`): FINANZAS entra a "Por autorizar". Dos pantallas, con el mismo patrón y la misma franja "Datos de ejemplo" que las del subdirector:

1. **Por autorizar** (`Finanzas/PorAutorizar`): lista de órdenes en `PorPresupuesto` (urgentes primero, luego la que más espera) y detalle: la solicitud, el dictamen con su costo estimado (o el proveedor si es externa) y las decisiones anteriores. Acciones:
   - **Autorizar el gasto**: partida (5 dígitos), monto (se propone el costo estimado), motivo del cambio (aparece solo si el monto es distinto del costo estimado) y la cotización (PDF, JPG o PNG, hasta 5 MB). Extra: el texto dice cuánto cambia el monto frente al estimado ("$300.00 más que lo estimado").
   - **Rechazar** con motivo (hasta 500), con la ranura "Rechazar / No rechazar" del subdirector.
   Sin conectar, las acciones validan y terminan en "Pendiente de conectar: aquí se autorizaría…", sin cambiar nada (como el subdirector).
2. **Historial** (`Finanzas/Historial`): una fila por orden con la última decisión de Finanzas: autorizada o rechazada, partida, monto, fecha, quién y en qué va la orden. Filtro Todas / Autorizadas / Rechazadas, orden recientes / antiguas. Extra: total autorizado de lo que se ve y búsqueda por partida.

## Reglas copiadas de la API (orden del controlador y luego del servicio)

1. "Adjunta la cotización (PDF, JPG o PNG)."
2. Más de 5 MB: "La cotización debe pesar como máximo 5 MB."
3. Monto escrito que no es número con punto decimal: "El monto autorizado no es un número válido (usa punto decimal, por ejemplo 1500.50)."
4. "La partida debe tener exactamente 5 dígitos, por ejemplo 35101."
5. Monto vacío, ≤ 0, > 99,999,999.99 o con más de 2 decimales: "Escribe el monto autorizado (mayor a cero y con máximo 2 decimales)."
6. Con costo estimado y monto distinto: "El monto es distinto al costo estimado ({0.00}). Escribe el motivo del cambio."; más de 500: "El motivo no puede pasar de 500 caracteres."
7. Cotización vacía: "La cotización debe pesar entre 1 byte y 5 MB."; tipo distinto de PDF, JPG o PNG: "La cotización no es un PDF, JPG o PNG válido." (en la Web solo con los datos del archivo: nombre, tipo y tamaño; no se lee ni se guarda).
8. Rechazo: "Escribe el motivo del rechazo." / "El motivo no puede pasar de 500 caracteres."

## Fuera

Conectar a la API; ver la cotización ya subida (llega al conectar: `GET .../Autorizacion/Cotizacion`).

## Hecho a mi criterio

Reusar `vistoBueno.js` del subdirector para fechas, moneda, pasos, decisiones y la espera contra el doble clic, en lugar de copiarlo; la lógica propia de Finanzas va en `wwwroot\js\Finanzas\autorizacionGasto.js`.
