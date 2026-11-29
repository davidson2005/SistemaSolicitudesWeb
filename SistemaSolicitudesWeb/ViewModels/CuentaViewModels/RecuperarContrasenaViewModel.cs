using System.ComponentModel.DataAnnotations;

namespace SistemaSolicitudesWeb.ViewModels.CuentaViewModels
{
    // Formulario "Olvidé mi contraseña"
    public class RecuperarContrasenaViewModel
    {
        [Required(ErrorMessage = "Escribe tu correo.")]
        [EmailAddress(ErrorMessage = "Escribe un correo electrónico válido.")]
        [StringLength(256, ErrorMessage = "El correo es demasiado largo.")]
        public string Correo { get; set; } = string.Empty;
    }

    // Cuerpo JSON que manda restablecer.js: el token viaja aquí, nunca en la URL de la Web
    public class RestablecerContrasenaPeticion
    {
        [Required, StringLength(512)]
        public string Token { get; set; } = string.Empty;

        [Required, StringLength(CambiarContrasenaViewModel.Maximo, MinimumLength = CambiarContrasenaViewModel.Minimo)]
        public string ContrasenaNueva { get; set; } = string.Empty;
    }
}
