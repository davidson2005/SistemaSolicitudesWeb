(function () {
    // Maestro-detalle de órdenes del jefe ejecutor (Autorizaciones y Por cerrar), sobre Views\Encargado\_BandejaOrdenes.cshtml.
    // Cada pantalla lo configura con sus pestañas y sus acciones. Mismo patrón que el subdirector: enfriamiento contra el doble clic,
    // una acción a la vez, `conectado` (sin conectar nada cambia y se dice "Pendiente de conectar"). Todo texto con textContent.
    //
    // config = {
    //   raiz: 'vistaX', cancelar: '__xCancelar', fuente, pestanaInicial,
    //   pestanas: { clave: { cargar: () => Promise<OrdenListaDto[]>, vacio, resumen: n => texto, acciones: [accion...] } },
    //   extra: (n) => Promise<($, detalle) => contexto>   (opcional: datos de más para el detalle, p. ej. el cierre)
    // }
    // accion = { id, texto, clase, sinTexto, clave, etiqueta, ayuda, maximo, confirmar, validar: valor => mensaje|null,
    //            ejecutar: (n, valor) => Promise, bloqueo: (ctx) => razón|null (ctx lo deja `extra`), campoError: 'texto'|'clave' }
    function iniciar(config) {
        const raiz = document.getElementById(config.raiz);
        if (!raiz) return;
        window[config.cancelar]?.();
        let vigente = true;
        window[config.cancelar] = () => { vigente = false; };

        const $ = id => raiz.querySelector('#' + id);
        const VB = window.VistoBueno;
        const E = window.Encargado;
        const fuente = config.fuente;
        const pausa = VB.enfriamiento(VB.ESPERA_TRAS_CAMBIO_MS);
        const lista = raiz.querySelector('.JA-Lista');
        const detalle = raiz.querySelector('.JA-Detalle');
        const items = $('listaOrdenes');
        const estadoLista = $('estadoLista');
        const aviso = $('avisoError');
        const resultado = $('avisoResultado');
        const pestanas = [...raiz.querySelectorAll('[role="tab"]')];

        let pestana = config.pestanaInicial;
        let ordenes = [];
        let seleccionada = null;
        let seleccion = 0;
        let enviando = false;
        let abierta = null;        // la acción cuyo bloque está abierto
        let contexto = {};         // lo que dejó `extra` para la orden abierta

        const conf = () => config.pestanas[pestana];
        const poner = (id, texto) => { const el = $(id); if (el) el.textContent = texto || '—'; };
        const mostrar = (id, si) => $(id)?.classList.toggle('d-none', !si);
        const esAncho = () => lista.offsetParent !== null && detalle.offsetParent !== null;
        function bloquear(boton, si) {
            boton.setAttribute('aria-disabled', String(si));
            boton.classList.toggle('disabled', si);
        }
        const bloqueado = boton => boton.getAttribute('aria-disabled') === 'true';
        function anunciar(texto) { resultado.className = 'SD-Resultado alert alert-success'; resultado.textContent = texto; }
        function limpiarAnuncio() { resultado.className = 'SD-Resultado'; resultado.textContent = ''; }

        // ---- Bloque de la acción ----
        function errorCampo(campo, mensaje) {
            const [control, caja] = campo === 'clave' ? ['claveAccion', 'errClaveAccion'] : ['textoAccion', 'errTextoAccion'];
            if (!$(control)) return;
            $(caja).textContent = mensaje;
            if (mensaje) $(control).setAttribute('aria-invalid', 'true'); else $(control).removeAttribute('aria-invalid');
        }
        const pintarContador = () => {
            $('contadorAccion').textContent = abierta?.maximo ? $('textoAccion').value.trim().length + ' de ' + abierta.maximo + ' caracteres' : '';
        };
        $('textoAccion').addEventListener('input', () => { pintarContador(); errorCampo('texto', ''); });
        $('claveAccion')?.addEventListener('input', () => errorCampo('clave', ''));

        // Cierra el bloque y vacía lo escrito. La contraseña nunca se queda en la página
        function cerrarBloque() {
            abierta = null;
            $('formAccion').reset();
            if ($('claveAccion')) $('claveAccion').value = '';
            errorCampo('texto', '');
            errorCampo('clave', '');
            $('errAccion').replaceChildren();
            $('bloqueAccion').hidden = true;
            for (const b of $('accionesOrden').children) b.hidden = false;
            pintarBotones();
        }
        function abrirBloque(accion) {
            abierta = accion;
            $('bloqueAccion').hidden = false;
            for (const b of $('accionesOrden').children) b.hidden = true;
            $('campoTexto').hidden = !!accion.clave;
            if ($('campoClave')) $('campoClave').hidden = !accion.clave;
            $('etiquetaAccion').textContent = accion.etiqueta ?? '';
            $('ayudaAccion').textContent = accion.ayuda ?? '';
            $('btnConfirmarAccion').textContent = accion.confirmar;
            $('btnConfirmarAccion').className = 'btn Sol-Boton ' + (accion.claseConfirmar ?? 'btn-primary');
            pintarContador();
            (accion.clave ? $('claveAccion') : $('textoAccion')).focus();
            pausa.marcar();
        }
        $('btnVolverAccion').addEventListener('click', () => {
            if (enviando || pausa.activo() || !abierta) return;
            const id = abierta.id;
            cerrarBloque();
            $('accionesOrden').querySelector('[data-accion="' + id + '"]')?.focus();
            pausa.marcar();
        });

        // ---- Botones de acción de la pestaña ----
        function pintarBotones() {
            $('accionesOrden').replaceChildren(...conf().acciones.map(a => {
                const b = document.createElement('button');
                b.type = 'button';
                b.className = 'btn Sol-Boton ' + a.clase;
                b.dataset.accion = a.id;
                b.textContent = a.texto;
                const razon = a.bloqueo?.(contexto) ?? null;
                bloquear(b, enviando || razon !== null);
                b.hidden = abierta !== null;
                if (razon) b.title = razon;
                return b;
            }));
        }
        $('accionesOrden').addEventListener('click', e => {
            const b = e.target.closest('button[data-accion]');
            if (!b || enviando || pausa.activo() || bloqueado(b) || seleccionada === null) return;
            const accion = conf().acciones.find(a => a.id === b.dataset.accion);
            if (accion.sinTexto) lanzar(accion);
            else abrirBloque(accion);
        });

        // ---- Lista ----
        function pintarLista() {
            $('resumenPendientes').textContent = conf().resumen(ordenes.length);
            estadoLista.textContent = ordenes.length ? '' : conf().vacio;
            estadoLista.classList.toggle('d-none', ordenes.length > 0);
            items.replaceChildren(...ordenes.map(o => {
                const li = document.createElement('li');
                const boton = document.createElement('button');
                boton.type = 'button';
                boton.className = 'JA-Item';
                boton.dataset.numero = String(o.numControl);
                boton.setAttribute('aria-current', String(o.numControl === seleccionada));
                const titulo = document.createElement('span');
                titulo.className = 'JA-Item-Folio';
                titulo.textContent = 'Orden ' + o.numControl;
                if (o.prioridad === 'Urgente') {
                    const urgente = document.createElement('span');
                    urgente.className = 'SD-Urgente';
                    urgente.textContent = 'Urgente';
                    titulo.append(' ', urgente);
                }
                const servicio = document.createElement('span');
                servicio.className = 'JA-Item-Texto';
                servicio.textContent = o.tipoServicio;
                const meta = document.createElement('span');
                meta.className = 'JA-Item-Meta';
                const quien = VB.esExterna(o) ? 'Externa · ' + o.proveedorExterno : 'Interna · ' + (o.tecnico || 'sin técnico');
                meta.textContent = quien + ' · ' + VB.textoFecha(o.fechaRealizacion);
                boton.append(titulo, servicio, meta);
                boton.addEventListener('click', () => { if (!enviando) seleccionar(o.numControl, { enfocar: !esAncho() }); });
                li.appendChild(boton);
                return li;
            }));
        }

        let carga = 0;
        async function cargar() {
            const mia = ++carga;
            try {
                const datos = await conf().cargar();
                if (!vigente || mia !== carga) return;
                ordenes = VB.ordenarPendientes(datos);
                pintarLista();
                AvisoError.ocultarError(aviso, items.querySelector('.JA-Item') ?? estadoLista);
            } catch (e) {
                if (!vigente || mia !== carga) return;
                AvisoError.mostrarError(aviso, e.message || 'No se pudieron cargar las órdenes.', cargar);
            }
        }

        // ---- Detalle ----
        function vaciarDetalle(texto = 'Elige una orden de la lista para verla.') {
            seleccion++;
            seleccionada = null;
            contexto = {};
            cerrarBloque();
            raiz.dataset.vista = 'lista';
            mostrar('detalleContenido', false);
            mostrar('detCargando', false);
            $('detalleVacio').classList.remove('d-none');
            $('detalleVacio').textContent = texto;
            for (const b of items.querySelectorAll('.JA-Item')) b.setAttribute('aria-current', 'false');
        }

        function pintarDetalle(d, dictamen, autorizacion) {
            poner('detNumero', String(d.numControl));
            mostrar('detUrgente', d.prioridad === 'Urgente');
            poner('detFolio', d.folioSolicitud);
            poner('detSolicitante', d.solicitante);
            poner('detArea', d.area);
            poner('detLugar', [d.edificio, d.lugarFalla].filter(Boolean).join(', '));
            poner('detDescripcion', d.descripcionSolicitud);
            poner('detServicio', d.tipoServicio);
            poner('detTrabajo', d.trabajoARealizar);
            const externa = VB.esExterna(d);
            poner('detResponsable', externa ? d.proveedorExterno : d.tecnico || 'Sin técnico');
            mostrar('panelExterna', externa);
            if (externa) poner('extProveedor', d.proveedorExterno);
            mostrar('panelDictamen', dictamen != null);
            if (dictamen) {
                poner('dicTecnico', dictamen.tecnico);
                poner('dicFecha', VB.textoFecha(dictamen.fecha));
                poner('dicDescripcion', dictamen.descripcion);
                poner('dicCosto', VB.textoMoneda(dictamen.costoEstimado));
                poner('dicRefacciones', dictamen.refacciones);
            }
            const decisiones = autorizacion?.decisiones ?? [];
            mostrar('panelDecisiones', decisiones.length > 0);
            $('listaDecisiones').replaceChildren(...decisiones.map(x => {
                const li = document.createElement('li');
                const linea = document.createElement('span');
                linea.textContent = [VB.textoPaso(x.paso), VB.textoResolucion(x.resolucion), x.usuario, VB.textoFecha(x.fecha)].filter(Boolean).join(' · ');
                li.appendChild(linea);
                if (x.motivo) {
                    const m = document.createElement('span');
                    m.className = 'SD-Motivo';
                    m.textContent = x.motivo;
                    li.appendChild(m);
                }
                return li;
            }));
        }

        async function seleccionar(n, { enfocar = true } = {}) {
            const mia = ++seleccion;
            seleccionada = n;
            contexto = {};
            cerrarBloque();
            // El aviso de la orden anterior se va: queda pegado arriba (Subdirector.css) y taparía la orden nueva
            limpiarAnuncio();
            AvisoError.ocultarError(aviso, detalle);
            for (const b of items.querySelectorAll('.JA-Item')) b.setAttribute('aria-current', String(b.dataset.numero === String(n)));
            raiz.dataset.vista = 'detalle';
            $('detalleVacio').classList.add('d-none');
            mostrar('detalleContenido', false);
            mostrar('detCargando', true);
            try {
                const [d, dictamen, autorizacion, pintarExtra] = await Promise.all([
                    fuente.detalleOrden(n), fuente.dictamen(n), fuente.autorizacion(n), config.extra ? config.extra(n) : null]);
                if (!vigente || mia !== seleccion) return;
                pintarDetalle(d, dictamen, autorizacion);
                contexto = pintarExtra ? pintarExtra($, d) ?? {} : {};
                pintarBotones();
                mostrar('detCargando', false);
                mostrar('detalleContenido', true);
                if (enfocar) $('detTitulo').focus();
                pausa.marcar();
            } catch (e) {
                if (!vigente || mia !== seleccion) return;
                vaciarDetalle();
                AvisoError.mostrarError(aviso, e.message || 'No se pudo abrir la orden.', () => seleccionar(n), { enfocar: true });
            }
        }

        $('btnVolverLista').addEventListener('click', () => {
            if (enviando) return;
            const n = seleccionada;
            limpiarAnuncio();
            vaciarDetalle();
            items.querySelector('.JA-Item[data-numero="' + n + '"]')?.focus();
            pausa.marcar();
        });

        // ---- Pestañas (el texto escrito no viaja de una a otra) ----
        function elegir(nueva) {
            if (enviando) return;
            pestana = nueva;
            for (const tab of pestanas) {
                const si = tab.dataset.pestana === pestana;
                tab.setAttribute('aria-selected', String(si));
                tab.toggleAttribute('focusgroupstart', si);
                if (si) $('panelBandeja').setAttribute('aria-labelledby', tab.id);
            }
            limpiarAnuncio();
            vaciarDetalle();
            ordenes = [];
            items.replaceChildren();
            estadoLista.classList.remove('d-none');
            estadoLista.textContent = 'Cargando órdenes...';
            cargar();
        }
        pestanas.forEach(tab => tab.addEventListener('click', () => { if (tab.getAttribute('aria-selected') !== 'true') elegir(tab.dataset.pestana); }));

        // ---- Ejecutar una acción ----
        let pedida = null;
        async function ejecutar() {
            const accion = pedida;
            const n = seleccionada;
            if (!accion || n === null || enviando) return;
            const valor = accion.sinTexto ? null : accion.clave ? $('claveAccion').value : $('textoAccion').value;
            if (!accion.sinTexto) {
                const falla = accion.validar(valor);
                if (falla) {
                    errorCampo(accion.clave ? 'clave' : 'texto', falla);
                    (accion.clave ? $('claveAccion') : $('textoAccion')).focus();
                    return;
                }
            }
            limpiarAnuncio();
            AvisoError.ocultarError(aviso, detalle);
            enviando = true;
            for (const b of $('accionesOrden').children) bloquear(b, true);
            bloquear($('btnConfirmarAccion'), true);
            try {
                await accion.ejecutar(n, valor);
            } catch (e) {
                if (!vigente) return;
                enviando = false;
                bloquear($('btnConfirmarAccion'), false);
                if ($('claveAccion')) $('claveAccion').value = '';
                pintarBotones();
                if (e.status === 400 && !accion.sinTexto) {
                    errorCampo(accion.clave ? 'clave' : 'texto', e.message);
                    (accion.clave ? $('claveAccion') : $('textoAccion')).focus();
                    return;
                }
                // CONECTAR: con 404 o 409 (otra persona ya la movió) se recargan la lista y el detalle (reglas de pantallas-web-por-rol)
                cerrarBloque();
                AvisoError.mostrarError(aviso, e.message || 'No se pudo completar la acción.');
                aviso.focus();
                pausa.marcar();
                return;
            }
            if (!vigente) return;
            enviando = false;
            bloquear($('btnConfirmarAccion'), false);
            cerrarBloque();
            if (fuente.conectado) {
                anunciar(accion.hecho?.(n) ?? 'Listo.');
                ordenes = ordenes.filter(o => o.numControl !== n);
                pintarLista();
                vaciarDetalle(ordenes.length ? 'Elige una orden de la lista.' : conf().vacio);
                (esAncho() ? $('detalleVacio') : (items.querySelector('.JA-Item') ?? estadoLista)).focus();
                cargar();
            } else {
                anunciar(E.textoResultado(accion.id, n, false));
                $('accionesOrden').querySelector('[data-accion="' + accion.id + '"]')?.focus();
            }
            pausa.marcar();
        }
        const unaVez = Resolucion.unaALaVez(ejecutar);
        const lanzar = accion => { pedida = accion; return unaVez(); };
        $('formAccion').addEventListener('submit', e => {
            e.preventDefault();
            if (!pausa.activo() && abierta && !bloqueado($('btnConfirmarAccion'))) lanzar(abierta);
        });

        pintarBotones();
        cargar();
    }

    window.BandejaEncargado = { iniciar };
})();
