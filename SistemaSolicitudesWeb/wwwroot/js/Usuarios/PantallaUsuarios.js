(function () {
    // "Usuarios" del SUPER_ADMIN: lista y detalle, alta y edición en un modal, baja con motivo, reactivación y contraseña temporal.
    // Sin conectar todavía: los datos vienen de FuenteUsuarios (fuenteEjemplo.js), que tiene la forma del cliente de la API.
    // Todo texto se escribe con textContent.
    const raiz = document.getElementById('vistaUsuarios');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__usuariosCancelar?.();
    let vigente = true;
    window.__usuariosCancelar = () => { vigente = false; };
    const sigue = () => vigente && raiz.isConnected;

    const $ = id => raiz.querySelector('#' + id);
    const U = window.Usuarios;
    const fuente = window.FuenteUsuarios.crear();

    let usuarios = [];
    let areas = [];
    const filtros = { texto: '', rolId: null, estado: 'activos' };
    let seleccionado = null;

    const lista = $('listaUsuarios');
    const estadoLista = $('estadoLista');
    const avisoResultado = $('avisoResultado');
    const fecha = valor => new Date(valor).toLocaleDateString('es-MX', { day: 'numeric', month: 'long', year: 'numeric' });
    const usuarioActual = () => usuarios.find(u => u.id === seleccionado) ?? null;

    // aria-disabled y no `disabled`: un botón deshabilitado con el foco lo suelta a <body>
    function disponible(boton, si) {
        boton.setAttribute('aria-disabled', String(!si));
        boton.classList.toggle('disabled', !si);
    }
    const estaDisponible = boton => boton.getAttribute('aria-disabled') !== 'true';

    function anunciar(texto) {
        avisoResultado.className = 'alert alert-success';
        avisoResultado.textContent = texto;
    }

    // Al empezar otra acción, un éxito anterior en verde no debe quedar junto a un error nuevo
    function limpiarAviso() {
        avisoResultado.className = '';
        avisoResultado.textContent = '';
    }

    // Regiones role=alert presentes desde el inicio: el recuadro rojo se pone y se quita dentro
    function mostrarError(region, texto) {
        const caja = document.createElement('div');
        caja.className = 'alert alert-danger small mb-2';
        caja.textContent = texto;
        region.replaceChildren(caja);
    }
    const limpiarError = region => region.replaceChildren();

    function opcion(valor, texto) {
        const o = document.createElement('option');
        o.value = valor;
        o.textContent = texto;
        return o;
    }

    // ---- Lista ----
    function botonDe(id) {
        return lista.querySelector('.JA-Item[data-id="' + id + '"]');
    }

    function item(u) {
        const li = document.createElement('li');
        const boton = document.createElement('button');
        boton.type = 'button';
        boton.className = 'JA-Item';
        boton.dataset.id = String(u.id);
        boton.setAttribute('aria-current', String(u.id === seleccionado));

        const nombre = document.createElement('span');
        nombre.className = 'JA-Item-Folio';
        nombre.textContent = U.nombreCompleto(u);

        const meta = document.createElement('span');
        meta.className = 'JA-Item-Meta';
        // La API manda la clave del rol (TECNICO): el texto para la persona sale de rolId
        meta.textContent = U.textoRol(u.rolId) + ' · ' + (u.area ?? 'Sin área');

        boton.append(nombre, meta);
        if (!u.activo) {
            const baja = document.createElement('span');
            baja.className = 'Usu-Inactivo';
            baja.textContent = 'Dado de baja';
            boton.append(baja);
        }
        boton.addEventListener('click', () => seleccionar(u.id));
        li.append(boton);
        return li;
    }

    function pintarLista() {
        const visibles = U.filtrar(usuarios, filtros);
        lista.replaceChildren(...visibles.map(item));
        estadoLista.textContent = 'No hay usuarios con estos filtros.';
        estadoLista.classList.toggle('d-none', visibles.length > 0);
        $('resumenUsuarios').textContent = visibles.length === 1 ? '1 usuario' : visibles.length + ' usuarios';
    }

    // ---- Detalle ----
    function ocultarConfirmaciones() {
        $('confirmarBaja').hidden = true;
        $('confirmarRestablecer').hidden = true;
        $('btnNoBaja').classList.add('Sol-Oculto');
        $('btnDarDeBaja').classList.remove('Sol-Oculto');
        $('motivoBaja').value = '';
        $('motivoBaja').removeAttribute('aria-invalid');
        $('motivoBaja').classList.remove('is-invalid');
        $('errMotivo').textContent = '';
    }

    function pintarDetalle() {
        const u = usuarioActual();
        $('detalleVacio').classList.toggle('d-none', !!u);
        $('detalleContenido').classList.toggle('d-none', !u);
        ocultarConfirmaciones();
        limpiarError($('errAccion'));
        $('contrasenaNueva').hidden = true;
        $('textoContrasena').textContent = '';
        if (!u) return;

        $('detTitulo').textContent = U.nombreCompleto(u);
        $('detCorreo').textContent = u.correo;
        $('detRol').textContent = U.textoRol(u.rolId);
        $('detArea').textContent = u.area ?? 'Sin área';
        $('detAlta').textContent = fecha(u.fechaCreacion);
        $('detEstado').textContent = u.activo ? 'Activo' : 'Dado de baja';
        // La ranura guarda las tres cajas: activo → "Dar de baja"; dado de baja → "Reactivar" (las otras conservan su ancho, invisibles)
        $('btnReactivar').hidden = u.activo;
        $('btnDarDeBaja').classList.toggle('Sol-Oculto', !u.activo);
    }

    function seleccionar(id, { enfocar = true } = {}) {
        seleccionado = id;
        lista.querySelectorAll('.JA-Item').forEach(b => b.setAttribute('aria-current', String(b.dataset.id === String(id))));
        pintarDetalle();
        raiz.dataset.vista = 'detalle';
        if (enfocar) $('detTitulo').focus();
    }

    $('btnVolverLista').addEventListener('click', () => {
        raiz.dataset.vista = 'lista';
        // Si la persona ya no pasa el filtro (por ejemplo, recién dada de baja), el foco va al primero de la lista o al buscador
        U.primeroVisible(botonDe(seleccionado), lista.querySelector('.JA-Item'), estadoLista, $('buscarUsuario'))?.focus();
    });

    async function recargar() {
        usuarios = await fuente.listar();
    }

    // ---- Filtros (en el cliente: la lista completa ya está aquí) ----
    $('buscarUsuario').addEventListener('input', e => { filtros.texto = e.target.value; pintarLista(); });
    $('filtroRol').addEventListener('change', e => { filtros.rolId = e.target.value ? Number(e.target.value) : null; pintarLista(); });
    raiz.querySelectorAll('.Sol-Filtro').forEach(boton => boton.addEventListener('click', () => {
        raiz.querySelectorAll('.Sol-Filtro').forEach(b => b.setAttribute('aria-pressed', String(b === boton)));
        filtros.estado = boton.dataset.estado;
        pintarLista();
    }));

    // ---- Modal de alta y edición ----
    const modalEl = $('modalUsuario');
    const modal = () => bootstrap.Modal.getOrCreateInstance(modalEl); // bootstrap se carga al final del layout
    const form = $('formUsuario');
    const campos = { nombre: 'uNombre', apellido: 'uApellido', correo: 'uCorreo', rolId: 'uRol', areaId: 'uArea', contrasena: 'uContrasena' };
    const errores = { nombre: 'errNombre', apellido: 'errApellido', correo: 'errCorreo', rolId: 'errRol', areaId: 'errArea', contrasena: 'errContrasena' };
    let modo = 'nuevo';
    let disparadorModal = null;
    let guardando = false;
    // M-3: hasta shown.bs.modal Bootstrap ignora hide(); M-2: tras guardar, el cierre animado no acepta otro envío
    let modalListo = false;

    function limpiarErroresFormulario() {
        limpiarError($('errFormulario'));
        for (const campo of Object.keys(campos)) {
            $(campos[campo]).removeAttribute('aria-invalid');
            $(campos[campo]).classList.remove('is-invalid');
            $(errores[campo]).textContent = '';
        }
    }

    function marcarCampo(campo, mensaje) {
        const control = $(campos[campo]);
        if (!control) { mostrarError($('errFormulario'), mensaje); $('errFormulario').focus(); return; }
        control.setAttribute('aria-invalid', 'true');
        control.classList.add('is-invalid');
        $(errores[campo]).textContent = mensaje;
        control.focus();
    }

    // Al escribir se borra el error de ese campo (no se valida a cada tecla)
    for (const campo of Object.keys(campos)) {
        $(campos[campo]).addEventListener('input', () => {
            $(campos[campo]).removeAttribute('aria-invalid');
            $(campos[campo]).classList.remove('is-invalid');
            $(errores[campo]).textContent = '';
        });
    }

    function verContrasena(si) {
        $('uContrasena').type = si ? 'text' : 'password';
        $('btnVerContrasena').setAttribute('aria-pressed', String(si));
        $('btnVerContrasena').textContent = si ? 'Ocultar' : 'Mostrar';
    }

    $('btnVerContrasena').addEventListener('click', () => verContrasena($('uContrasena').type === 'password'));
    $('btnGenerar').addEventListener('click', () => {
        $('uContrasena').value = U.generarContrasena();
        $('uContrasena').dispatchEvent(new Event('input'));
        verContrasena(true); // a la vista, para copiarla o dictarla antes de guardar
        $('uContrasena').focus();
    });

    function abrirModal(nuevoModo, boton) {
        limpiarAviso();
        modo = nuevoModo;
        disparadorModal = boton;
        form.reset();
        limpiarErroresFormulario();
        verContrasena(false);
        const u = modo === 'editar' ? usuarioActual() : null;

        $('modalUsuarioTitulo').textContent = u ? 'Editar a ' + U.nombreCompleto(u) : 'Nuevo usuario';
        $('btnGuardar').textContent = u ? 'Guardar cambios' : 'Crear usuario';
        // La contraseña solo se pide en el alta; en la edición se cambia con "Restablecer contraseña"
        $('bloqueContrasena').hidden = !!u;
        $('uContrasena').disabled = !!u;

        $('uNombre').value = u?.nombre ?? '';
        $('uApellido').value = u?.apellido ?? '';
        $('uCorreo').value = u?.correo ?? '';
        $('uRol').value = String(u?.rolId ?? 2); // un alta nueva sugiere Técnico: es lo que más se agrega
        $('uArea').value = u?.areaId != null ? String(u.areaId) : '';
        modalListo = false;
        modal().show();
    }

    modalEl.addEventListener('shown.bs.modal', () => { modalListo = true; $('uNombre').focus(); });
    // Mientras se guarda, el modal no se cierra (Esc, la X o el fondo): el resultado se ve aquí
    modalEl.addEventListener('hide.bs.modal', e => { if (guardando) e.preventDefault(); });
    modalEl.addEventListener('hide.bs.modal', e => { if (!e.defaultPrevented) modalListo = false; });
    modalEl.addEventListener('hidden.bs.modal', () => {
        // Bootstrap no devuelve el foco cuando el modal se abrió desde código; la lista pudo volver a dibujarse y, en angosto,
        // estar oculta: se busca el primer destino visible
        U.primeroVisible(disparadorModal, botonDe(seleccionado), $('detTitulo'), $('btnNuevo'))?.focus();
        disparadorModal = null;
    });

    // Hasta que carguen roles y áreas, "Nuevo usuario" no abre el modal (sus listas estarían vacías)
    disponible($('btnNuevo'), false);
    $('btnNuevo').addEventListener('click', e => { if (estaDisponible($('btnNuevo'))) abrirModal('nuevo', e.currentTarget); });
    $('btnEditar').addEventListener('click', e => abrirModal('editar', e.currentTarget));

    function leerFormulario() {
        return {
            nombre: $('uNombre').value,
            apellido: $('uApellido').value,
            correo: $('uCorreo').value,
            rolId: Number($('uRol').value),
            areaId: $('uArea').value ? Number($('uArea').value) : null,
            contrasena: $('uContrasena').value
        };
    }

    async function guardar() {
        limpiarErroresFormulario();
        const datos = leerFormulario();
        const idActual = modo === 'editar' ? seleccionado : null;
        const error = U.validarUsuario(datos, { lista: usuarios, idActual, conContrasena: modo === 'nuevo', areas });
        if (error) { marcarCampo(error.campo, error.mensaje); return; }

        guardando = true;
        disponible($('btnGuardar'), false);
        try {
            // CONECTAR: en la fuente real, POST api/Usuarios o PUT api/Usuarios/{id}
            const guardado = modo === 'nuevo' ? await fuente.crear(datos) : await fuente.actualizar(idActual, datos);
            if (!sigue()) return;
            await recargar();
            if (!sigue()) return;
            guardando = false;
            modalListo = false; // M-2: un segundo clic durante el cierre ya no vuelve a enviar
            seleccionado = guardado.id;
            pintarLista();
            pintarDetalle();
            anunciar(modo === 'nuevo'
                ? 'Se dio de alta a ' + U.nombreCompleto(guardado) + ' como ' + U.textoRol(guardado.rolId) + '.'
                : 'Se guardaron los cambios de ' + U.nombreCompleto(guardado) + '.');
            // Si los filtros lo esconden, el detalle sigue mostrándolo: el foco va a su nombre
            disparadorModal = botonDe(guardado.id) ?? $('detTitulo');
            raiz.dataset.vista = 'detalle';
            modal().hide();
        } catch (e) {
            if (!sigue()) return;
            if (e.campo) marcarCampo(e.campo, e.message);
            else {
                mostrarError($('errFormulario'), e.message || 'No se pudo guardar.');
                $('errFormulario').focus();
            }
        } finally {
            guardando = false;
            disponible($('btnGuardar'), true);
        }
    }

    const guardarUnaVez = Resolucion.unaALaVez(guardar);
    form.addEventListener('submit', e => {
        e.preventDefault();
        if (modalListo && estaDisponible($('btnGuardar'))) guardarUnaVez();
    });

    // ---- Dar de baja (confirmación debajo de la fila; "No" ocupa la caja de "Dar de baja") ----
    function abrirBaja(si) {
        ocultarConfirmaciones();
        $('confirmarBaja').hidden = !si;
        $('btnNoBaja').classList.toggle('Sol-Oculto', !si);
        $('btnDarDeBaja').classList.toggle('Sol-Oculto', si);
    }

    $('btnDarDeBaja').addEventListener('click', e => {
        const u = usuarioActual();
        if (!u || !estaDisponible($('btnDarDeBaja')) || !U.esClicSimple(e)) return;
        limpiarAviso();
        limpiarError($('errAccion'));
        $('contrasenaNueva').hidden = true;
        // Lo que la API rechazaría sin importar el motivo se dice de una vez (propia cuenta, último administrador)
        const motivo = U.motivoParaNoDarDeBaja(u, { lista: usuarios, miId: fuente.miId });
        if (motivo) { mostrarError($('errAccion'), motivo); $('errAccion').focus(); return; }
        $('textoConfirmarBaja').textContent = '¿Dar de baja a ' + U.nombreCompleto(u) + '? Ya no podrá entrar; puedes reactivarlo después.';
        abrirBaja(true);
        $('motivoBaja').focus();
    });

    $('btnNoBaja').addEventListener('click', () => {
        abrirBaja(false);
        $('btnDarDeBaja').focus();
    });

    $('motivoBaja').addEventListener('input', () => {
        $('motivoBaja').removeAttribute('aria-invalid');
        $('motivoBaja').classList.remove('is-invalid');
        $('errMotivo').textContent = '';
    });

    async function darDeBaja() {
        const u = usuarioActual();
        if (!u) return;
        const errorMotivo = U.validarMotivo($('motivoBaja').value);
        if (errorMotivo) {
            $('motivoBaja').setAttribute('aria-invalid', 'true');
            $('motivoBaja').classList.add('is-invalid');
            $('errMotivo').textContent = errorMotivo;
            $('motivoBaja').focus();
            return;
        }
        disponible($('btnSiBaja'), false);
        try {
            // CONECTAR: en la fuente real, PUT api/Usuarios/{id}/Desactivacion
            await fuente.desactivar(u.id, $('motivoBaja').value.trim());
            if (!sigue()) return;
            await recargar();
            if (!sigue()) return;
            pintarLista();
            pintarDetalle();
            anunciar('Se dio de baja a ' + U.nombreCompleto(u) + '. Ya no puede entrar al sistema.');
            if (seleccionado === u.id) $('btnReactivar').focus(); // la persona pudo elegir a otra mientras tanto
        } catch (e) {
            if (!sigue()) return;
            abrirBaja(false);
            mostrarError($('errAccion'), e.message || 'No se pudo dar de baja.');
            $('errAccion').focus();
        } finally {
            disponible($('btnSiBaja'), true);
        }
    }

    const darDeBajaUnaVez = Resolucion.unaALaVez(darDeBaja);
    $('btnSiBaja').addEventListener('click', () => { if (estaDisponible($('btnSiBaja'))) darDeBajaUnaVez(); });

    // Reactivar se puede deshacer (dar de baja otra vez): no pide confirmación
    async function reactivar() {
        const u = usuarioActual();
        if (!u) return;
        limpiarAviso();
        limpiarError($('errAccion'));
        disponible($('btnReactivar'), false);
        try {
            // CONECTAR: en la fuente real, PUT api/Usuarios/{id}/Reactivacion
            await fuente.reactivar(u.id);
            if (!sigue()) return;
            await recargar();
            if (!sigue()) return;
            pintarLista();
            pintarDetalle();
            anunciar(U.nombreCompleto(u) + ' está activo otra vez y puede entrar al sistema.');
            if (seleccionado === u.id) $('btnDarDeBaja').focus();
        } catch (e) {
            if (!sigue()) return;
            mostrarError($('errAccion'), e.message || 'No se pudo reactivar.');
            $('errAccion').focus();
        } finally {
            disponible($('btnReactivar'), true);
        }
    }

    const reactivarUnaVez = Resolucion.unaALaVez(reactivar);
    $('btnReactivar').addEventListener('click', () => { if (estaDisponible($('btnReactivar'))) reactivarUnaVez(); });

    // ---- Restablecer contraseña ----
    $('btnRestablecer').addEventListener('click', () => {
        const u = usuarioActual();
        if (!u) return;
        limpiarAviso();
        ocultarConfirmaciones();
        limpiarError($('errAccion'));
        $('contrasenaNueva').hidden = true;
        $('textoConfirmarRestablecer').textContent = '¿Generar una contraseña temporal para ' + U.nombreCompleto(u) + '? La que tiene ahora dejará de servir.';
        $('confirmarRestablecer').hidden = false;
        $('btnNoRestablecer').focus();
    });

    $('btnNoRestablecer').addEventListener('click', () => {
        $('confirmarRestablecer').hidden = true;
        $('btnRestablecer').focus();
    });

    async function restablecer() {
        const u = usuarioActual();
        if (!u) return;
        disponible($('btnSiRestablecer'), false);
        try {
            // CONECTAR: en la fuente real, PUT api/Usuarios/{id}/Contrasena → { contrasenaTemporal }
            const { contrasenaTemporal } = await fuente.restablecer(u.id);
            if (!sigue()) return;
            // Se muestra una sola vez: si mientras tanto se eligió a otra persona, se vuelve a su dueño en lugar de perderla
            // o de pintarla bajo el detalle de otro
            if (seleccionado !== u.id) seleccionar(u.id, { enfocar: false });
            $('confirmarRestablecer').hidden = true;
            $('tituloContrasena').textContent = 'Contraseña temporal de ' + U.nombreCompleto(u) + '.';
            $('textoContrasena').textContent = contrasenaTemporal;
            $('copiado').textContent = '';
            $('contrasenaNueva').hidden = false;
            anunciar('Se generó una contraseña temporal para ' + U.nombreCompleto(u) + '.');
            $('btnCopiar').focus();
        } catch (e) {
            if (!sigue()) return;
            $('confirmarRestablecer').hidden = true;
            mostrarError($('errAccion'), e.message || 'No se pudo restablecer la contraseña.');
            $('errAccion').focus();
        } finally {
            disponible($('btnSiRestablecer'), true);
        }
    }

    const restablecerUnaVez = Resolucion.unaALaVez(restablecer);
    $('btnSiRestablecer').addEventListener('click', () => { if (estaDisponible($('btnSiRestablecer'))) restablecerUnaVez(); });

    // Copiar: la burbuja (role=status, fuera del botón) es el aviso para todos; el botón nunca se deshabilita
    let temporizadorCopia = null;
    let ultimoMensaje = '';
    $('btnCopiar').addEventListener('click', async () => {
        const texto = $('textoContrasena').textContent;
        if (!texto) return;
        let mensaje;
        try {
            await navigator.clipboard.writeText(texto);
            mensaje = 'Copiada';
        } catch {
            mensaje = 'No se pudo copiar. Selecciónala y cópiala a mano.';
        }
        if (!sigue()) return;
        // VoiceOver no repite un mensaje idéntico al anterior: un espacio duro lo hace distinto sin leerse
        if (mensaje === ultimoMensaje) mensaje += ' ';
        ultimoMensaje = mensaje;
        clearTimeout(temporizadorCopia);
        $('copiado').textContent = mensaje;
        temporizadorCopia = setTimeout(() => { if (sigue()) $('copiado').textContent = ''; }, 4000);
    });

    // ---- Inicio ----
    async function iniciar() {
        try {
            // CONECTAR: en la fuente real, GET api/Usuarios y GET api/Catalogos/Areas
            [usuarios, areas] = await Promise.all([fuente.listar(), fuente.areas()]);
            if (!sigue()) return;
            $('filtroRol').append(...U.ROLES.map(r => opcion(r.id, r.texto)));
            $('uRol').replaceChildren(...U.ROLES.map(r => opcion(r.id, r.texto)));
            $('uArea').replaceChildren(opcion('', 'Sin área'), ...areas.map(a => opcion(a.id, a.nombre)));
            pintarLista();
            pintarDetalle();
            disponible($('btnNuevo'), true);
            AvisoError.ocultarError($('avisoError'), $('buscarUsuario'));
        } catch (e) {
            if (!sigue()) return;
            estadoLista.classList.add('d-none');
            AvisoError.mostrarError($('avisoError'), e.message || 'No se pudieron cargar los usuarios.', iniciar);
        }
    }

    iniciar();
})();
