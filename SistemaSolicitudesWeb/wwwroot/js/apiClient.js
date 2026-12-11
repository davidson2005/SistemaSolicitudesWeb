(function () {
    // Cliente único para que las vistas pidan datos a los controladores MVC y al proxy /Proxy/... (que usan ApiService).
    // Encabezados, JSON, sesión expirada, contraseña temporal y errores se manejan aquí.

    // La URL del login la pone el layout en <body data-url-login="...">
    function urlLogin() {
        return document.body.dataset.urlLogin || '/Login/Index';
    }

    // La URL de cambiar contraseña la pone el layout en <body data-url-cambiar-contrasena="...">
    function urlCambiarContrasena() {
        return document.body.dataset.urlCambiarContrasena || '/Cuenta/CambiarContraseña';
    }

    function construirUrl(url, parametros) {
        if (!parametros) return url;
        const query = new URLSearchParams(parametros).toString();
        return query ? url + (url.includes('?') ? '&' : '?') + query : url;
    }

    // Hace la petición y resuelve lo común: antiforgery, sesión vencida y contraseña temporal.
    // Devuelve la respuesta sin leer; lanza Error si no se pudo conectar o hay que salir de la página.
    async function pedir(metodo, url, { parametros, cuerpo, formulario, signal, aceptar = 'application/json' } = {}) {
        // X-Requested-With: la Web distingue las peticiones de JavaScript de las de navegador (ver ContrasenaTemporalWeb)
        const opciones = { method: metodo, headers: { 'Accept': aceptar, 'X-Requested-With': 'fetch' }, signal };

        if (formulario !== undefined) {
            // FormData (subida de archivos): el navegador pone el Content-Type con su boundary; no se fija a mano
            opciones.body = formulario;
        } else if (cuerpo !== undefined) {
            opciones.headers['Content-Type'] = 'application/json';
            opciones.body = JSON.stringify(cuerpo);
        }

        // Para acciones con [ValidateAntiForgeryToken], si la vista tiene @Html.AntiForgeryToken()
        const antiforgery = document.querySelector('input[name="__RequestVerificationToken"]');
        if (antiforgery) opciones.headers['RequestVerificationToken'] = antiforgery.value;

        let resp;
        try {
            resp = await fetch(construirUrl(url, parametros), opciones);
        } catch (e) {
            // Cancelada a propósito (AbortError) o vencido su tiempo límite (TimeoutError de AbortSignal.timeout): quien llamó decide
            if (e.name === 'AbortError' || e.name === 'TimeoutError') throw e;
            throw new Error('Sin conexión con el servidor, intenta más tarde.');
        }

        // Si la sesión expiró, el controlador responde 401 o la cookie redirige al login
        if (resp.status === 401 || resp.redirected) {
            window.location.href = urlLogin();
            throw new Error('Sesión expirada');
        }

        // Contraseña temporal: solo puede cambiarla
        if (resp.status === 403) {
            const datos = await resp.clone().json().catch(() => null);
            if (datos && datos.cambiarContrasena === true) {
                window.location.href = urlCambiarContrasena();
                throw new Error(datos.mensaje || 'Tu contraseña es temporal. Cámbiala para continuar.');
            }
        }

        return resp;
    }

    // El mensaje que ve la persona: el de la API ({ mensaje }), el primer error de un ProblemDetails de validación,
    // su título, o el código si no hay nada mejor
    function mensajeDeError(datos, status) {
        if (datos?.mensaje) return datos.mensaje;
        const primero = Object.values(datos?.errors ?? {}).flat().find(Boolean);
        return primero || datos?.title || 'Error ' + status;
    }

    // El mensaje con que la API (o la Web) explica el error, si lo trae
    async function errorDe(resp) {
        const texto = await resp.text();
        let datos = null;
        if (texto) {
            try { datos = JSON.parse(texto); } catch { datos = null; }
        }
        const error = new Error(mensajeDeError(datos, resp.status));
        error.status = resp.status;
        return error;
    }

    async function solicitar(metodo, url, opciones) {
        const resp = await pedir(metodo, url, opciones);

        const texto = await resp.text();
        let datos = null;
        if (texto) {
            try { datos = JSON.parse(texto); } catch { datos = null; }
        }

        if (!resp.ok) {
            const error = new Error(mensajeDeError(datos, resp.status));
            error.status = resp.status;
            throw error;
        }

        return datos;
    }

    // Nombre del archivo en Content-Disposition (filename*=UTF-8''... o filename="...")
    function nombreDeArchivo(resp) {
        const cabecera = resp.headers.get('Content-Disposition') || '';
        const codificado = /filename\*=UTF-8''([^;]+)/i.exec(cabecera);
        if (codificado) {
            try { return decodeURIComponent(codificado[1]); } catch { /* se usa el otro formato */ }
        }
        const simple = /filename="?([^";]+)"?/i.exec(cabecera);
        return simple ? simple[1] : null;
    }

    // Descarga un archivo (por ejemplo un PDF de /Proxy/...): devuelve { blob, nombre }; la vista decide si lo abre o lo guarda
    async function descargar(url, parametros) {
        const resp = await pedir('GET', url, { parametros, aceptar: '*/*' });
        if (!resp.ok) throw await errorDe(resp);
        return { blob: await resp.blob(), nombre: nombreDeArchivo(resp) };
    }

    if (typeof module !== 'undefined') module.exports = { mensajeDeError, pedir };
    if (typeof window === 'undefined') return;

    window.apiClient = {
        // opciones.signal permite cancelar la petición con un AbortController
        get: (url, parametros, opciones = {}) => solicitar('GET', url, { parametros, signal: opciones.signal }),
        post: (url, cuerpo) => solicitar('POST', url, { cuerpo }),
        put: (url, cuerpo, opciones = {}) => solicitar('PUT', url, { cuerpo, signal: opciones.signal }),
        delete: (url, parametros) => solicitar('DELETE', url, { parametros }),
        // Subida de archivos: formulario es un FormData
        postForm: (url, formulario) => solicitar('POST', url, { formulario }),
        descargar,
        // Compartidos por las vistas de administración (este archivo lo carga el layout)
        urlLogin,
        urlCambiarContrasena,
        // "17 de octubre de 2026"; sin valor usa la fecha de hoy
        fechaLarga: valor => (valor ? new Date(valor) : new Date()).toLocaleDateString('es-MX', { day: 'numeric', month: 'long', year: 'numeric' })
    };
})();
