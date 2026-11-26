// Botón "Limpiar" del login: deja el formulario vacío (también borra lo que regresó el servidor tras un error)
(function () {
    const formulario = document.getElementById('formLogin');
    const boton = document.getElementById('btnLimpiarLogin');
    if (!formulario || !boton) return;

    boton.addEventListener('click', () => {
        formulario.querySelectorAll('input[type="email"], input[type="text"], input[type="password"]')
            .forEach(campo => { campo.value = ''; });
        formulario.querySelectorAll('input[type="radio"], input[type="checkbox"]')
            .forEach(opcion => { opcion.checked = false; });

        // Mensajes de validación y alerta del intento anterior
        formulario.querySelectorAll('.Campo-Error').forEach(mensaje => { mensaje.textContent = ''; });
        document.getElementById('alertaLogin')?.remove();

        formulario.querySelector('input[type="email"], input[type="text"]')?.focus();
    });
})();
