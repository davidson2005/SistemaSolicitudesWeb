(function () {
  // Modal "Nueva orden" (Views/Admin/_ModalNuevaOrden.cshtml): genera la orden de trabajo de una solicitud aceptada.
  // La vista Órdenes lo abre con NuevaOrden.abrir(alCrear, folio) para recargar la tabla al guardar.
  // Las URLs vienen de los data-attributes del modal; las peticiones pasan por apiClient.
  const modalEl = document.getElementById("modalNuevaOrden");
  if (!modalEl) return;

  const $ = (id) => document.getElementById(id);
  const urls = modalEl.dataset;
  const formulario = $("formNuevaOrden");
  const solicitud = $("ordenSolicitud");
  const tipoServicio = $("ordenTipoServicio");
  const tipoGestion = $("ordenTipoGestion");
  const programa = $("ordenPrograma");
  const ejecucion = $("ordenCampoEjecucion");
  const tecnico = $("ordenTecnico");
  const proveedor = $("ordenProveedor");
  const contactoProveedor = $("ordenProveedorContacto");
  const trabajo = $("ordenTrabajo");
  const botonCrear = $("btnCrearOrden");
  const textoBoton = botonCrear.innerHTML;

  let alCrear = null;
  let solicitudes = [];      // aceptadas sin orden: se piden cada vez que se abre (cambian al crear órdenes)
  let catalogosCargados = false;

  function llenarSelect(select, lista, textoVacio, texto = (o) => o.nombre, valor = (o) => o.id) {
    select.innerHTML = "";
    select.add(new Option(textoVacio, ""));
    lista.forEach((o) => select.add(new Option(texto(o), valor(o))));
  }

  const elegido = (nombre) => formulario.querySelector('input[name="' + nombre + '"]:checked')?.value || "";

  function mostrarError(e) {
    $("ordenError").textContent = e.message || "No se pudo completar la acción.";
    $("ordenError").classList.remove("d-none");
    console.error(e);
  }

  // ---------- Listas ----------

  async function cargarSolicitudes(folio) {
    solicitud.disabled = true;
    llenarSelect(solicitud, [], "Cargando...");
    try {
      solicitudes = await apiClient.get(urls.urlSolicitudes);
      llenarSelect(
        solicitud,
        solicitudes,
        solicitudes.length ? "Selecciona la solicitud" : "No hay solicitudes aceptadas sin orden",
        (s) => s.folio + " · " + s.area,
        (s) => s.folio
      );
      // Si vino de "Generar OT" en Solicitudes, se elige esa solicitud
      if (folio && solicitudes.some((s) => s.folio === folio)) {
        solicitud.value = folio;
        alElegirSolicitud();
      }
    } catch (e) {
      llenarSelect(solicitud, [], "No se pudieron cargar las solicitudes");
      mostrarError(e);
    } finally {
      solicitud.disabled = false;
    }
  }

  // Tipos de servicio y técnicos cambian poco: se piden una sola vez
  async function cargarCatalogos() {
    if (catalogosCargados) return;
    [tipoServicio, tecnico].forEach((s) => {
      s.disabled = true;
      llenarSelect(s, [], "Cargando...");
    });
    try {
      const [tipos, tecnicos] = await Promise.all([
        apiClient.get(urls.urlTiposServicio),
        apiClient.get(urls.urlTecnicos),
      ]);
      llenarSelect(tipoServicio, tipos, tipos.length ? "Selecciona el tipo de servicio" : "No hay tipos de servicio");
      llenarSelect(tecnico, tecnicos, "Sin asignar todavía");
      catalogosCargados = true;
    } catch (e) {
      llenarSelect(tipoServicio, [], "No se pudieron cargar");
      llenarSelect(tecnico, [], "No se pudieron cargar");
      mostrarError(e);
    } finally {
      tipoServicio.disabled = false;
      tecnico.disabled = false;
    }
  }

  // ---------- Campos que dependen de otros ----------

  // Muestra la descripción de la solicitud y toma su tipo (interna/externa) como valor inicial
  function alElegirSolicitud() {
    solicitud.classList.remove("is-invalid");
    const datos = solicitudes.find((s) => s.folio === solicitud.value);
    $("ordenResumenSolicitud").classList.toggle("d-none", !datos);
    if (!datos) return;

    $("ordenSolicitudArea").textContent = datos.area;
    $("ordenSolicitudDescripcion").textContent = datos.descripcion;
    if (datos.ejecucion) {
      const radio = formulario.querySelector('input[name="ordenEjecucion"][value="' + datos.ejecucion + '"]');
      if (radio) radio.checked = true;
      alCambiarEjecucion();
    }
  }

  // El programa solo aplica a las órdenes programadas
  function alCambiarGestion() {
    const esProgramada = tipoGestion.value === "Programada";
    $("ordenCampoPrograma").classList.toggle("d-none", !esProgramada);
    if (!esProgramada) {
      programa.value = "";
      programa.classList.remove("is-invalid");
    }
  }

  // Interna = se elige técnico; externa = se escribe el proveedor
  function alCambiarEjecucion() {
    ejecucion.classList.remove("is-invalid");
    const tipo = elegido("ordenEjecucion");
    $("ordenCampoTecnico").classList.toggle("d-none", tipo !== "Interno");
    $("ordenCampoProveedor").classList.toggle("d-none", tipo !== "Externo");
  }

  function actualizarContador() {
    $("ordenContador").textContent = trabajo.value.length + " / " + trabajo.maxLength;
  }

  // ---------- Validación y envío ----------

  function validar() {
    const tipo = elegido("ordenEjecucion");
    const campos = [
      [solicitud, !!solicitud.value],
      [tipoServicio, !!tipoServicio.value],
      [programa, tipoGestion.value !== "Programada" || !!programa.value],
      [ejecucion, !!tipo],
      [proveedor, tipo !== "Externo" || proveedor.value.trim().length > 0],
      [contactoProveedor, tipo !== "Externo" || contactoProveedor.value.trim().length > 0],
      [trabajo, trabajo.value.trim().length > 0],
    ];
    campos.forEach(([el, valido]) => el.classList.toggle("is-invalid", !valido));

    const primero = campos.find(([, valido]) => !valido);
    if (primero) {
      (primero[0] === ejecucion ? $("ordenInterna") : primero[0]).focus();
      return false;
    }
    return true;
  }

  // Deja el formulario vacío (los catálogos ya cargados se conservan)
  function reiniciar() {
    formulario.reset();
    formulario.querySelectorAll(".is-invalid").forEach((el) => el.classList.remove("is-invalid"));
    ejecucion.classList.remove("is-invalid");
    $("ordenError").classList.add("d-none");
    $("ordenResumenSolicitud").classList.add("d-none");
    alCambiarGestion();
    alCambiarEjecucion();
    actualizarContador();
    botonCrear.disabled = false;
    botonCrear.innerHTML = textoBoton;
    formulario.classList.remove("d-none");
    $("ordenExito").classList.add("d-none");
  }

  solicitud.addEventListener("change", alElegirSolicitud);
  tipoGestion.addEventListener("change", alCambiarGestion);
  formulario.querySelectorAll('input[name="ordenEjecucion"]').forEach((radio) =>
    radio.addEventListener("change", alCambiarEjecucion)
  );
  [tipoServicio, programa, tecnico].forEach((el) =>
    el.addEventListener("change", () => el.classList.remove("is-invalid"))
  );
  proveedor.addEventListener("input", () => proveedor.classList.remove("is-invalid"));
  contactoProveedor.addEventListener("input", () => contactoProveedor.classList.remove("is-invalid"));
  trabajo.addEventListener("input", () => {
    trabajo.classList.remove("is-invalid");
    actualizarContador();
  });

  formulario.addEventListener("submit", async (evento) => {
    evento.preventDefault();
    $("ordenError").classList.add("d-none");
    if (!validar()) return;

    const tipo = elegido("ordenEjecucion");
    botonCrear.disabled = true;
    botonCrear.textContent = "Creando...";
    try {
      const creada = await apiClient.post(urls.urlCrear, {
        folioSolicitud: solicitud.value,
        tipoServicioId: Number(tipoServicio.value),
        trabajoARealizar: trabajo.value.trim(),
        tipoGestion: tipoGestion.value,
        programa: programa.value || null,
        prioridad: elegido("ordenPrioridad"),
        ejecucion: tipo,
        // El técnico es opcional: sin él, la orden queda por asignar
        tecnicoId: tipo === "Interno" && tecnico.value ? Number(tecnico.value) : null,
        proveedorExterno: tipo === "Externo" ? proveedor.value.trim() : null,
        contactoProveedor: tipo === "Externo" ? contactoProveedor.value.trim() : null,
      });

      $("ordenNumero").textContent = creada.numControl;
      formulario.classList.add("d-none");
      $("ordenExito").classList.remove("d-none");
      if (alCrear) alCrear(creada.numControl);
    } catch (e) {
      mostrarError(e);
      botonCrear.disabled = false;
      botonCrear.innerHTML = textoBoton;
    }
  });

  $("btnCrearOtraOrden").addEventListener("click", () => {
    reiniciar();
    cargarSolicitudes(); // la que se usó ya no aparece
    solicitud.focus();
  });

  // Foco en el primer campo cuando termina la animación del modal
  modalEl.addEventListener("shown.bs.modal", () => solicitud.focus());

  window.NuevaOrden = {
    abrir(callbackAlCrear, folio) {
      alCrear = callbackAlCrear || null;
      reiniciar();
      bootstrap.Modal.getOrCreateInstance(modalEl).show();
      cargarSolicitudes(folio);
      cargarCatalogos();
    },
  };
})();
