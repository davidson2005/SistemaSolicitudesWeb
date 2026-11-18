(function () {
  // Vista Órdenes: tabla paginada con orden y fecha, tarjetas de resumen, material de cada orden,
  // exportar a CSV y el modal "Nueva orden" (NuevaOrden.js).
  // Las URLs vienen de los data-attributes de #vistaOrdenes; las peticiones pasan por apiClient.
  const contenedor = document.getElementById("vistaOrdenes");
  const $ = (id) => document.getElementById(id);
  const urls = contenedor.dataset;
  const TAMANO_PAGINA = 10;
  const TAMANO_EXPORTACION = 50; // el máximo que acepta la API por página

  const tbody = $("tbodyOrdenes");
  const columnas = tbody.closest("table").querySelectorAll("thead th").length;
  const fechaCorta = (valor) => new Date(valor).toLocaleDateString("es-MX");

  // Filtros: "recientes" o "antiguas" y, opcional, un día (yyyy-MM-dd)
  let orden = "recientes";
  let fecha = "";
  let paginaActual = 1;
  let peticionActual = null;

  // ---------- Filtros ----------

  const textoFiltro = $("textoFiltroSeleccionado");
  const inputFecha = $("inputFechaFiltro");

  document.querySelectorAll("[data-filtro]").forEach((opcion) => {
    opcion.addEventListener("click", (e) => {
      e.preventDefault(); // evita que el # suba la página
      const filtro = opcion.dataset.filtro;
      textoFiltro.textContent = opcion.textContent;

      if (filtro === "fechas") {
        inputFecha.classList.remove("d-none");
        inputFecha.focus();
        return; // la tabla se recarga cuando eligen el día
      }

      inputFecha.classList.add("d-none");
      inputFecha.value = "";
      fecha = "";
      orden = filtro;
      cargar(1);
    });
  });

  inputFecha.addEventListener("change", () => {
    fecha = inputFecha.value;
    cargar(1);
  });

  // ---------- Celdas ----------

  function celda(contenido, { etiqueta, clase } = {}) {
    const td = document.createElement("td");
    if (etiqueta) td.dataset.etiqueta = etiqueta; // título del dato cuando la tabla se ve como tarjeta
    if (clase) td.className = clase;
    if (contenido instanceof Node) td.appendChild(contenido);
    else td.textContent = contenido ?? "";
    return td;
  }

  function elemento(etiqueta, clase, texto) {
    const el = document.createElement(etiqueta);
    if (clase) el.className = clase;
    if (texto !== undefined) el.textContent = texto;
    return el;
  }

  const estadosActivos = ["PorAsignar", "Asignada", "EnDiagnostico", "EnProceso", "EnPausa"];
  const insigniasPorEstado = {
    PorAsignar: ["insignia-asignada", "Por asignar"],
    Asignada: ["insignia-asignada", "Asignada"],
    EnDiagnostico: ["insignia-en-curso", "En diagnóstico"],
    EnProceso: ["insignia-en-curso", "En curso"],
    EnPausa: ["insignia-en-pausa", "En pausa"],
    FinalizadaTecnico: ["insignia-finalizado", "Finalizada"],
    Cerrada: ["insignia-finalizado", "Cerrada"],
    Cancelada: ["insignia-cancelada", "Cancelada"],
  };

  // Una insignia y debajo el tipo de mantenimiento. "Urgente" solo se marca mientras la orden sigue activa
  function celdaTipoMantenimiento(o) {
    const [clase, texto] =
      o.prioridad === "Urgente" && estadosActivos.includes(o.estado)
        ? ["insignia-urgente", "Urgente"]
        : insigniasPorEstado[o.estado] || ["insignia-finalizado", o.estado];

    const caja = document.createElement("div");
    caja.appendChild(elemento("span", "insignia " + clase, texto));
    caja.appendChild(elemento("div", null, o.tipoGestion));
    return celda(caja, { etiqueta: "Tipo de mantenimiento" });
  }

  function iniciales(nombre) {
    return nombre
      .split(" ")
      .filter(Boolean)
      .slice(0, 2)
      .map((p) => p[0].toUpperCase())
      .join("");
  }

  // Técnico con sus iniciales; si la orden es externa, el proveedor
  function celdaTecnico(o) {
    const caja = document.createElement("div");
    caja.className = "d-flex align-items-center gap-2";
    if (o.tecnico) {
      caja.appendChild(elemento("span", "avatar-tecnico", iniciales(o.tecnico)));
      caja.appendChild(elemento("span", null, o.tecnico));
    } else if (o.proveedorExterno) {
      const icono = elemento("span", "avatar-tecnico");
      icono.appendChild(elemento("i", "bi bi-building"));
      caja.appendChild(icono);
      caja.appendChild(elemento("span", null, o.proveedorExterno));
    } else {
      caja.appendChild(elemento("span", "text-muted", "Sin asignar"));
    }
    return celda(caja, { etiqueta: "Técnico asignado" });
  }

  function celdaTrabajo(o) {
    if (!o.trabajoRealizado) return celda(elemento("span", "text-muted", "—"), { etiqueta: "Trabajo realizado" });
    const texto = elemento("span", "trabajo-realizado", o.trabajoRealizado);
    texto.title = o.trabajoRealizado; // se lee completo al pasar el cursor
    return celda(texto, { etiqueta: "Trabajo realizado" });
  }

  function celdaVerificado(o) {
    let clase = "icono-pendiente";
    let icono = "bi-three-dots";
    let titulo = "Pendiente de verificar";
    if (o.estado === "Cancelada") {
      [clase, icono, titulo] = ["icono-cancelada", "bi-x-lg", "Cancelada"];
    } else if (o.fechaVerificacion) {
      [clase, icono, titulo] = ["icono-ok", "bi-check-circle-fill", "Verificada el " + fechaCorta(o.fechaVerificacion)];
    }
    const i = elemento("i", "bi " + icono + " " + clase);
    i.title = titulo;
    i.setAttribute("role", "img");
    i.setAttribute("aria-label", titulo);
    return celda(i, { etiqueta: "Verificado/Liberado", clase: "text-center" });
  }

  function celdaMaterial(o) {
    if (!o.cantidadMateriales) return celda(elemento("span", "text-muted", "—"), { etiqueta: "Material utilizado" });
    const boton = elemento("button", "btn-material", "Ver material (" + o.cantidadMateriales + ")");
    boton.type = "button";
    // El nombre accesible empieza con el texto visible (WCAG 2.5.3) y agrega a qué orden pertenece
    boton.setAttribute("aria-label", "Ver material (" + o.cantidadMateriales + ") de la orden OT-" + o.numControl);
    boton.addEventListener("click", () => verMaterial(o.numControl));
    return celda(boton, { etiqueta: "Material utilizado" });
  }

  function pintarFila(o) {
    const tr = document.createElement("tr");
    tr.appendChild(celda("OT-" + o.numControl, { etiqueta: "Número de control", clase: "numero-orden" }));
    tr.appendChild(celdaTipoMantenimiento(o));
    tr.appendChild(celda(o.tipoServicio, { etiqueta: "Tipo de servicio" }));
    tr.appendChild(celdaTecnico(o));
    tr.appendChild(celda(fechaCorta(o.fechaRealizacion), { etiqueta: "Fecha realización" }));
    tr.appendChild(celdaTrabajo(o));
    tr.appendChild(celda(o.programa || "—", { etiqueta: "Programa" }));
    tr.appendChild(celdaVerificado(o));
    tr.appendChild(celdaMaterial(o));
    tr.appendChild(celdaGestion(o));
    tbody.appendChild(tr);
  }

  // Gestión: por ahora solo asignar o cambiar el técnico de una orden interna que todavía no empieza.
  // Las demás acciones (diagnóstico, iniciar, pausar, finalizar) las hace cada rol en su pantalla
  function celdaGestion(o) {
    const td = celda("", { clase: "text-end" });
    const sePuedeAsignar = (o.estado === "PorAsignar" || o.estado === "Asignada") && !o.proveedorExterno;
    if (!sePuedeAsignar) return td;

    const texto = o.tecnico ? "Cambiar técnico" : "Asignar técnico";
    const boton = elemento("button", "btn btn-contorno btn-sm", texto);
    boton.type = "button";
    boton.setAttribute("aria-label", texto + " de la orden OT-" + o.numControl);
    boton.addEventListener("click", () => abrirAsignarTecnico(o));
    td.appendChild(boton);
    return td;
  }

  function mostrarMensaje(texto, clase) {
    tbody.innerHTML = "";
    const td = celda(texto, { clase: "text-center py-4 " + clase });
    td.colSpan = columnas;
    const tr = document.createElement("tr");
    tr.appendChild(td);
    tbody.appendChild(tr);
  }

  // ---------- Paginación ----------

  // 1 ... 4 5 6 ... 12: la primera, la última y la actual con sus vecinas
  function numerosDePagina(actual, ultima) {
    const lista = [...new Set([1, ultima, actual - 1, actual, actual + 1])]
      .filter((n) => n >= 1 && n <= ultima)
      .sort((a, b) => a - b);
    const salida = [];
    lista.forEach((n, i) => {
      if (i > 0 && n - lista[i - 1] > 1) salida.push("...");
      salida.push(n);
    });
    return salida;
  }

  function pintarPaginas(actual, ultima) {
    const caja = $("paginasOrdenes");
    caja.innerHTML = "";
    numerosDePagina(actual, ultima).forEach((n) => {
      if (n === "...") {
        caja.appendChild(elemento("span", "puntos-pagina", "…"));
        return;
      }
      const boton = elemento("button", "btn-pagina" + (n === actual ? " activa" : ""), String(n));
      boton.type = "button";
      boton.setAttribute("aria-label", "Página " + n);
      if (n === actual) boton.setAttribute("aria-current", "page");
      boton.addEventListener("click", () => cargar(n));
      caja.appendChild(boton);
    });
  }

  function pintarPie(d) {
    const ultima = Math.max(1, Math.ceil(d.total / d.tamanoPagina));
    const desde = d.total === 0 ? 0 : (d.pagina - 1) * d.tamanoPagina + 1;
    const hasta = Math.min(d.pagina * d.tamanoPagina, d.total);
    $("paginacionTexto").textContent = "Mostrando " + desde + "-" + hasta + " de " + d.total + " órdenes";
    $("btnPaginaAnterior").disabled = d.pagina <= 1;
    $("btnPaginaSiguiente").disabled = d.pagina >= ultima;
    pintarPaginas(d.pagina, ultima);
    $("paginacionOrdenes").classList.toggle("d-none", d.total === 0);
  }

  // ---------- Carga de la tabla ----------

  // filtro: los valores a usar; por defecto los activos. La exportación manda una copia para que
  // cambiar el filtro a la mitad no mezcle páginas de dos filtros
  function parametros(pagina, tamanoPagina, filtro = { orden, fecha }) {
    const p = { pagina, tamanoPagina, orden: filtro.orden };
    if (filtro.fecha) p.fecha = filtro.fecha;
    return p;
  }

  async function cargar(pagina = 1) {
    // Si cambian el filtro antes de que responda la petición anterior, se cancela
    if (peticionActual) peticionActual.abort();
    const controlador = new AbortController();
    peticionActual = controlador;

    try {
      const d = await apiClient.get(urls.urlOrdenes, parametros(pagina, TAMANO_PAGINA), { signal: controlador.signal });
      if (peticionActual !== controlador) return;
      paginaActual = d.pagina;

      // La página ya no existe (bajó el total mientras navegaban): se pasa a la última.
      // Solo si la pedida está más allá de la última, así cada salto baja de página y termina
      const ultimaPagina = Math.ceil(d.total / d.tamanoPagina);
      if ((!d.datos || d.datos.length === 0) && d.total > 0 && d.pagina > ultimaPagina) {
        peticionActual = null;
        return cargar(ultimaPagina);
      }

      if (!d.datos || d.datos.length === 0) {
        // total > 0 con la página vacía solo pasa si cambió algo entre las dos consultas de la API
        if (d.total > 0) mostrarMensaje("No se pudieron mostrar las órdenes. Vuelve a intentarlo.", "text-danger");
        else mostrarMensaje(fecha ? "No hay órdenes en esa fecha." : "Todavía no hay órdenes de trabajo.", "text-muted");
        $("paginacionOrdenes").classList.add("d-none");
        return;
      }
      tbody.innerHTML = "";
      d.datos.forEach(pintarFila);
      pintarPie(d);
    } catch (e) {
      if (e.name === "AbortError") return;
      mostrarMensaje("No se pudieron cargar las órdenes.", "text-danger");
      $("paginacionOrdenes").classList.add("d-none");
      console.error(e);
    } finally {
      if (peticionActual === controlador) peticionActual = null;
    }
  }

  $("btnPaginaAnterior").addEventListener("click", () => cargar(paginaActual - 1));
  $("btnPaginaSiguiente").addEventListener("click", () => cargar(paginaActual + 1));

  // ---------- Tarjetas ----------

  async function cargarResumen() {
    try {
      const d = await apiClient.get(urls.urlResumen);
      $("kpiTotalPendientes").textContent = d.ordenesPendientes;
      $("kpiEnProceso").textContent = d.ordenesEnProceso;
      $("kpiEficienciaResolucion").textContent = d.eficienciaMes + "%";
    } catch (e) {
      console.error(e); // las tarjetas se quedan en "--"; la tabla funciona igual
    }
  }

  // ---------- Material utilizado ----------

  let ordenDelModal = null; // si piden otra orden antes de que responda la anterior, se descarta la respuesta vieja

  async function verMaterial(numControl) {
    ordenDelModal = numControl;
    // Los elementos se toman una vez: si la vista se reemplaza mientras responde la API,
    // la respuesta se escribe en los nodos viejos y no en los de la vista nueva
    const mensaje = $("materialesMensaje");
    const tabla = $("tablaMateriales");
    const cuerpo = $("tbodyMateriales");
    $("materialesNumero").textContent = "OT-" + numControl;
    mensaje.textContent = "Cargando...";
    mensaje.classList.remove("d-none");
    tabla.classList.add("d-none");
    bootstrap.Modal.getOrCreateInstance($("modalMateriales")).show();

    try {
      const lista = await apiClient.get(urls.urlMateriales, { numControl });
      if (ordenDelModal !== numControl) return;
      if (!lista || lista.length === 0) {
        mensaje.textContent = "Esta orden no usó material.";
        return;
      }
      cuerpo.innerHTML = "";
      lista.forEach((m) => {
        const tr = document.createElement("tr");
        tr.appendChild(celda(m.nombre));
        tr.appendChild(celda(m.cantidad + " " + m.unidadMedida, { clase: "text-end" }));
        cuerpo.appendChild(tr);
      });
      mensaje.classList.add("d-none");
      tabla.classList.remove("d-none");
    } catch (e) {
      if (ordenDelModal !== numControl) return;
      mensaje.textContent = e.message || "No se pudo cargar el material.";
      console.error(e);
    }
  }

  // ---------- Asignar técnico ----------

  const selectTecnico = $("asignarTecnico");
  let ordenAsignando = null;
  let tecnicosCargados = false;

  async function cargarTecnicos() {
    if (tecnicosCargados) return;
    selectTecnico.disabled = true;
    selectTecnico.innerHTML = "";
    selectTecnico.add(new Option("Cargando...", ""));
    try {
      const lista = await apiClient.get(urls.urlTecnicos);
      selectTecnico.innerHTML = "";
      selectTecnico.add(new Option(lista.length ? "Selecciona el técnico" : "No hay técnicos activos", ""));
      lista.forEach((t) => selectTecnico.add(new Option(t.nombre, t.id)));
      tecnicosCargados = true;
    } catch (e) {
      selectTecnico.innerHTML = "";
      selectTecnico.add(new Option("No se pudieron cargar los técnicos", ""));
      mostrarErrorAsignar(e);
    } finally {
      selectTecnico.disabled = false;
    }
  }

  function mostrarErrorAsignar(e) {
    $("asignarError").textContent = e.message || "No se pudo completar la acción.";
    $("asignarError").classList.remove("d-none");
    console.error(e);
  }

  function abrirAsignarTecnico(o) {
    ordenAsignando = o.numControl;
    $("asignarNumero").textContent = "OT-" + o.numControl;
    $("asignarError").classList.add("d-none");
    selectTecnico.classList.remove("is-invalid");
    $("btnConfirmarAsignar").disabled = false;
    bootstrap.Modal.getOrCreateInstance($("modalAsignarTecnico")).show();
    cargarTecnicos();
  }

  selectTecnico.addEventListener("change", () => selectTecnico.classList.remove("is-invalid"));

  $("btnConfirmarAsignar").addEventListener("click", async () => {
    if (!selectTecnico.value) {
      selectTecnico.classList.add("is-invalid");
      selectTecnico.focus();
      return;
    }
    const boton = $("btnConfirmarAsignar");
    boton.disabled = true;
    try {
      await apiClient.put(urls.urlAsignarTecnico + "?" + new URLSearchParams({ numControl: ordenAsignando }), {
        tecnicoId: Number(selectTecnico.value),
      });
      bootstrap.Modal.getOrCreateInstance($("modalAsignarTecnico")).hide();
      cargar(paginaActual);
      cargarResumen();
    } catch (e) {
      mostrarErrorAsignar(e);
      boton.disabled = false;
    }
  });

  // ---------- Exportar CSV ----------

  // Las celdas que empiezan con = + - @ se tomarían como fórmula en Excel: se les antepone una comilla
  function csvCelda(valor) {
    let texto = valor === null || valor === undefined ? "" : String(valor);
    if (/^[=+\-@\t\r]/.test(texto)) texto = "'" + texto;
    return '"' + texto.replace(/"/g, '""') + '"';
  }

  const encabezadoCsv = [
    "Número de control", "Tipo de mantenimiento", "Prioridad", "Estado", "Tipo de servicio", "Técnico",
    "Proveedor externo", "Fecha de realización", "Trabajo realizado", "Programa", "Fecha de verificación", "Materiales",
  ];

  function filaCsv(o) {
    return [
      o.numControl, o.tipoGestion, o.prioridad, o.estado, o.tipoServicio, o.tecnico, o.proveedorExterno,
      fechaCorta(o.fechaRealizacion), o.trabajoRealizado, o.programa,
      o.fechaVerificacion ? fechaCorta(o.fechaVerificacion) : "", o.cantidadMateriales,
    ].map(csvCelda).join(",");
  }

  // Pide todas las páginas con los filtros que están activos
  async function exportarCsv() {
    const boton = $("btnExportarCsv");
    const contenidoBoton = boton.innerHTML;
    boton.disabled = true;
    boton.textContent = "Exportando...";
    try {
      const filtro = { orden, fecha };
      const filas = [encabezadoCsv.map(csvCelda).join(",")];
      let pagina = 1;
      let total = 0;
      do {
        const d = await apiClient.get(urls.urlOrdenes, parametros(pagina, TAMANO_EXPORTACION, filtro));
        total = d.total;
        (d.datos || []).forEach((o) => filas.push(filaCsv(o)));
        if (!d.datos || d.datos.length === 0) break;
        pagina++;
      } while (filas.length - 1 < total);

      // El BOM hace que Excel lea bien los acentos
      const archivo = new Blob(["﻿" + filas.join("\r\n")], { type: "text/csv;charset=utf-8" });
      const enlace = document.createElement("a");
      enlace.href = URL.createObjectURL(archivo);
      enlace.download = "ordenes-" + new Date().toISOString().slice(0, 10) + ".csv";
      document.body.appendChild(enlace);
      enlace.click();
      enlace.remove();
      URL.revokeObjectURL(enlace.href);
    } catch (e) {
      alert(e.message || "No se pudo exportar las órdenes.");
      console.error(e);
    } finally {
      boton.disabled = false;
      boton.innerHTML = contenidoBoton;
    }
  }

  $("btnExportarCsv").addEventListener("click", exportarCsv);

  // ---------- Nueva orden ----------

  function abrirNuevaOrden(folio) {
    if (!window.NuevaOrden) {
      console.error("NuevaOrden.js no se cargó.");
      return;
    }
    NuevaOrden.abrir(() => {
      cargar(1);
      cargarResumen();
    }, folio);
  }

  $("btnNuevaOrden").addEventListener("click", () => abrirNuevaOrden());

  cargar(1);
  cargarResumen();

  // "Generar OT" en Solicitudes abre esta vista con el folio: el modal arranca con esa solicitud elegida
  // Si la página se abrió directo (F5 o enlace), Bootstrap carga después de esta vista: se espera a que termine de leerse
  // el documento. Si la vista se reemplaza antes, el listener ya no hace nada
  const folioInicial = contenedor.dataset.folio;
  if (folioInicial) {
    if (document.readyState !== "loading") abrirNuevaOrden(folioInicial);
    else document.addEventListener("DOMContentLoaded", () => {
      if (contenedor.isConnected) abrirNuevaOrden(folioInicial);
    }, { once: true });
  }
})();
