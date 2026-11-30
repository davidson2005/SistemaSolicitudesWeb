(function () {
    // Panel del dictamen: el formulario (descripción, cómo se resuelve, costo, días y fotos) y su envío multipart. Todo se revisa en el
    // navegador con Trabajo (la API vuelve a validar) y, si algo falla al enviar, el formulario conserva el texto y las fotos elegidas.
    function montar(ctx) {
        const $ = ctx.$;
        const formulario = $('formDictamen');
        const descripcion = $('dicDescripcion');
        const grupoCompra = $('grupoCompra');
        const costo = $('dicCosto');
        const refacciones = $('dicRefacciones');
        const dias = $('dicDias');
        const fotos = $('dicFotos');
        const listaElegidas = $('listaFotosElegidas');
        const errorFotos = $('errDicFotos');
        const errorFormulario = $('errDicFormulario');

        let idMostrado = null; // la orden cuyo formulario está en pantalla: al cambiar de orden se limpia

        const conCompra = () => formulario.elements.dicCamino.value === 'compra';
        const tamano = bytes => (bytes >= 1024 * 1024 ? (bytes / (1024 * 1024)).toFixed(1) + ' MB' : Math.max(1, Math.round(bytes / 1024)) + ' KB');

        function mostrar(caja, texto) {
            caja.textContent = texto;
            caja.classList.remove('d-none');
        }

        function ocultarErrores() {
            for (const caja of [errorFotos, errorFormulario]) {
                caja.textContent = '';
                caja.classList.add('d-none');
            }
        }

        // Con compra o proveedor el costo es obligatorio; sin él no estorba
        function actualizarCamino() {
            const compra = conCompra();
            grupoCompra.hidden = !compra;
            costo.required = compra;
        }

        function pintarElegidas() {
            listaElegidas.replaceChildren(...[...fotos.files].map(archivo => {
                const li = document.createElement('li');
                li.textContent = archivo.name + ' (' + tamano(archivo.size) + ')';
                return li;
            }));
        }

        function limpiar() {
            formulario.reset();
            actualizarCamino();
            pintarElegidas();
            ocultarErrores();
        }

        formulario.addEventListener('change', evento => {
            if (evento.target.name === 'dicCamino') actualizarCamino();
        });

        fotos.addEventListener('change', () => {
            pintarElegidas();
            // El mensaje sale al elegir (no hasta enviar) para que se cambie la foto a tiempo
            const problema = fotos.files.length ? Trabajo.validarFotos([...fotos.files]) : null;
            if (problema) mostrar(errorFotos, problema);
            else { errorFotos.textContent = ''; errorFotos.classList.add('d-none'); }
        });

        // A qué campo lleva el foco un mensaje de validarDictamen
        function campoDe(mensaje) {
            if (/diagnóstico|descripción/i.test(mensaje)) return descripcion;
            if (/tiempo/i.test(mensaje)) return dias;
            if (/costo/i.test(mensaje)) return costo;
            return refacciones;
        }

        formulario.addEventListener('submit', evento => {
            evento.preventDefault();
            ocultarErrores();

            const datos = { descripcion: descripcion.value, requiereCompra: conCompra(), costo: costo.value, refacciones: refacciones.value, dias: dias.value };
            const problemaDatos = Trabajo.validarDictamen(datos);
            if (problemaDatos) {
                mostrar(errorFormulario, problemaDatos);
                campoDe(problemaDatos).focus();
                return;
            }
            const elegidas = [...fotos.files];
            const problemaFotos = Trabajo.validarFotos(elegidas);
            if (problemaFotos) {
                mostrar(errorFotos, problemaFotos);
                fotos.focus();
                return;
            }

            const orden = ctx.orden();
            if (!orden) return;
            // El formulario solo se limpia si salió bien: con un error de red o un conflicto conserva lo escrito y las fotos
            ctx.enviar(
                () => apiClient.postForm('/Proxy/Ordenes/' + encodeURIComponent(orden.id) + '/Dictamen', Trabajo.formularioDictamen(datos, elegidas)),
                'Dictamen enviado en la orden ' + orden.id + '.'
            ).then(salioBien => { if (salioBien) limpiar(); });
        });

        ctx.alMostrar(orden => {
            if (orden.id !== idMostrado) {
                idMostrado = orden.id;
                limpiar();
            }
        });

        actualizarCamino();
    }

    window.PanelDictamen = { montar };
})();
