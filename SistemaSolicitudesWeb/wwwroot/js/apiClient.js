(function () {
    // Cliente único para que las vistas pidan datos a los controladores MVC (que a su vez usan ApiService).
    // Encabezados, JSON, sesión expirada y errores se manejan aquí.

    // La URL del login la pone el layout en <body data-url-login="...">
    function urlLogin() {
        return document.body.dataset.urlLogin || '/Login/Index';
    }

    function construirUrl(url, parametros) {
        if (!parametros) return url;
        const query = new URLSearchParams(parametros).toString();
        return query ? url + (url.includes('?') ? '&' : '?') + query : url;
    }

    async function solicitar(metodo, url, { parametros, cuerpo, signal } = {}) {
        const opciones = { method: metodo, headers: { 'Accept': 'application/json' }, signal };

        if (cuerpo !== undefined) {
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
            if (e.name === 'AbortError') throw e; // la petición se canceló a propósito
            throw new Error('Sin conexión con el servidor, intenta más tarde.');
        }

        // Si la sesión expiró, el controlador responde 401 o la cookie redirige al login
        if (resp.status === 401 || resp.redirected) {
            window.location.href = urlLogin();
            throw new Error('Sesión expirada');
        }

        const texto = await resp.text();
        let datos = null;
        if (texto) {
            try { datos = JSON.parse(texto); } catch { datos = null; }
        }

        if (!resp.ok) {
            const error = new Error((datos && datos.mensaje) || 'Error ' + resp.status);
            error.status = resp.status;
            throw error;
        }

        return datos;
    }

    window.apiClient = {
        // opciones.signal permite cancelar la petición con un AbortController
        get: (url, parametros, opciones = {}) => solicitar('GET', url, { parametros, signal: opciones.signal }),
        post: (url, cuerpo) => solicitar('POST', url, { cuerpo }),
        put: (url, cuerpo) => solicitar('PUT', url, { cuerpo }),
        delete: (url, parametros) => solicitar('DELETE', url, { parametros }),
        // Compartidos por las vistas de administración (este archivo lo carga el layout)
        urlLogin,
        // "17 de octubre de 2026"; sin valor usa la fecha de hoy
        fechaLarga: valor => (valor ? new Date(valor) : new Date()).toLocaleDateString('es-MX', { day: 'numeric', month: 'long', year: 'numeric' })
    };
})();
