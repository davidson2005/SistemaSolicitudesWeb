using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SistemaSolicitudesWeb.Controllers.Admin
{
    [Authorize(Roles = "ADMINISTRADOR")]
    public class AdminController : Controller
    {
        [HttpGet]
        public IActionResult DashBoardPrincipal()
        {
            return View();
        }
    }
}
