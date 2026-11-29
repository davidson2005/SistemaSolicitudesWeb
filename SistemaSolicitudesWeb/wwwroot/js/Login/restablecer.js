// Restablecer contraseña: el token llega en el fragmento (#token=...) del enlace del correo.
// Se lee y se borra de la barra de inmediato; viaja solo en el cuerpo del POST, nunca en una URL de la Web.
(function () {
    // Antes que cualquier otra cosa: el token no debe quedar en la barra ni en el historial
    const token = new URLSearchParams(location.hash.slice(1)).get('token');
    history.replaceState(null, '', location.pathname);

    const formulario = document.getElementById('formRestablecer');
    const alerta = document.getElementById('alertaRestablecer');
    if (!formulario || !alerta) return;

    function mostrarError(texto) {
        alerta.textContent = texto;
        alerta.hidden = false;
    }

    if (!token) {
        mostrarError('El enlace no es válido. Pide uno nuevo.');
        formulario.querySelectorAll('input, button').forEach(control => { control.disabled = true; });
        return;
    }

    formulario.addEventListener('submit', async evento => {
        evento.preventDefault();
        alerta.hidden = true;

        const nueva = document.getElementById('contrasenaNueva').value;
        const confirmacion = document.getElementById('confirmacion').value;
        if (nueva.length < 8 || nueva.length > 256) return mostrarError('La contraseña debe tener de 8 a 256 caracteres.');
        if (nueva !== confirmacion) return mostrarError('La confirmación no coincide con la contraseña nueva.');

        const boton = formulario.querySelector('button[type="submit"]');
        boton.disabled = true;
        try {
            const resp = await fetch(formulario.dataset.urlEnviar, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'Accept': 'application/json',
                    'RequestVerificationToken': formulario.querySelector('input[name="__RequestVerificationToken"]').value
                },
                body: JSON.stringify({ token, contrasenaNueva: nueva })
            });

            if (resp.status === 204) {
                location.href = formulario.dataset.urlLogin;
                return;
            }

            // El límite de peticiones responde con una redirección al login
            if (resp.redirected) return mostrarError('Demasiados intentos. Espera un minuto e intenta de nuevo.');

            let mensaje = null;
            try { mensaje = (await resp.json()).mensaje; } catch { /* el cuerpo no era JSON */ }
            mostrarError(mensaje || 'No se pudo restablecer la contraseña.');
        } catch {
            mostrarError('Sin conexión con el servidor, intenta más tarde.');
        } finally {
            boton.disabled = false;
        }
    });
})();
