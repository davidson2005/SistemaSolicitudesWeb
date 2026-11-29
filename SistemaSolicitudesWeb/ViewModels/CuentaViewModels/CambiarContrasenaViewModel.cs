using System.ComponentModel.DataAnnotations;

namespace SistemaSolicitudesWeb.ViewModels.CuentaViewModels
{
    public class CambiarContrasenaViewModel
    {
        // Mismos límites que valida la API (PoliticaContrasena): 8 a 256 caracteres
        public const int Minimo = 8;
        public const int Maximo = 256;

        [Required(ErrorMessage = "Escribe tu contraseña actual.")]
        [DataType(DataType.Password)]
        public string ContrasenaActual { get; set; } = string.Empty;

        [Required(ErrorMessage = "Escribe la contraseña nueva.")]
        [StringLength(Maximo, MinimumLength = Minimo, ErrorMessage = "La contraseña nueva debe tener de 8 a 256 caracteres.")]
        [DataType(DataType.Password)]
        public string ContrasenaNueva { get; set; } = string.Empty;

        [Required(ErrorMessage = "Confirma la contraseña nueva.")]
        [Compare(nameof(ContrasenaNueva), ErrorMessage = "La confirmación no coincide con la contraseña nueva.")]
        [DataType(DataType.Password)]
        public string Confirmacion { get; set; } = string.Empty;
    }
}
