using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Services.Api;
using SistemaSolicitudesWeb.Services.Login;
using SistemaSolicitudesWeb.ViewModels.CuentaViewModels;

namespace SistemaSolicitudesWeb.Controllers.Cuenta
{
    // Lo propio de cada usuario con sesión, sea cual sea su rol
    [Authorize]
    public class CuentaController : ControladorPantalla
    {
        private readonly IApiService _apiService;
        private readonly ILoginService _loginService;

        public CuentaController(IApiService apiService, ILoginService loginService)
        {
            _apiService = apiService;
            _loginService = loginService;
        }

        [HttpGet]
        public IActionResult CambiarContraseña() => VistaPantalla(modelo: new CambiarContrasenaViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarContraseña(CambiarContrasenaViewModel modelo, CancellationToken cancellationToken)
        {
            // Las contraseñas nunca vuelven a la vista
            var vacio = new CambiarContrasenaViewModel();
            if (!ModelState.IsValid)
                return VistaPantalla(modelo: vacio);

            var resultado = await _apiService.PutAsync("api/Cuenta/Contrasena",
                new { contrasenaActual = modelo.ContrasenaActual, contrasenaNueva = modelo.ContrasenaNueva }, cancellationToken);

            if (resultado.SinConexion)
            {
                ModelState.AddModelError(string.Empty, "Sin conexión con el servidor, intenta más tarde.");
                return VistaPantalla(modelo: vacio);
            }

            if (resultado.NoAutorizado)
            {
                // El JWT venció: se vuelve a entrar
                await _loginService.CerrarSesionAsync();
                return RedirectToAction("Index", "Login");
            }

            if (!resultado.Exito)
            {
                ModelState.AddModelError(string.Empty, resultado.LeerMensaje() ?? "No se pudo cambiar la contraseña.");
                return VistaPantalla(modelo: vacio);
            }

            // La API invalida los tokens anteriores: se cierra la sesión y se pide entrar con la contraseña nueva
            await _loginService.CerrarSesionAsync();
            return RedirectToAction("Index", "Login", new { contrasenaCambiada = true });
        }
    }
}
