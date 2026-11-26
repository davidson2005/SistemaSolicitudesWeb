using System.ComponentModel.DataAnnotations;

namespace SistemaSolicitudesWeb.ViewModels.LoginViewModels
{
    public class ViewModelsLogin
    {
       
            [Required(ErrorMessage = "El campo {0} es obligatorio")]
            [EmailAddress(ErrorMessage = "El campo {0} debe ser un correo electrónico válido")]
            public string Email { get; set; } = string.Empty;

            [Required(ErrorMessage = "El campo {0} es obligatorio")]
            [DataType(DataType.Password)]
            public string Password { get; set; } = string.Empty;

            [Required(ErrorMessage = "Selecciona un {0}")]
            public string? Rol { get; set; } = string.Empty;

            public bool Recordarme { get; set; }
        
    }
}
