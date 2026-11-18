using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Common;

namespace SolicitudesApiWeb
{
    public static class ResultadoServicioExtensions
    {
        // Éxito con valor -> 200, éxito sin valor -> 204, errores -> 404/409/400/401/403/429 con { mensaje }
        public static IActionResult ComoRespuesta(this ResultadoServicio resultado)
        {
            var cuerpoError = new { mensaje = resultado.Mensaje };
            return resultado.Error switch
            {
                TipoError.NoEncontrado => new NotFoundObjectResult(cuerpoError),
                TipoError.Conflicto => new ConflictObjectResult(cuerpoError),
                TipoError.Invalido => new BadRequestObjectResult(cuerpoError),
                TipoError.NoAutorizado => new UnauthorizedObjectResult(cuerpoError),
                TipoError.DemasiadosIntentos => new ObjectResult(cuerpoError) { StatusCode = StatusCodes.Status429TooManyRequests },
                TipoError.Prohibido => new ObjectResult(cuerpoError) { StatusCode = StatusCodes.Status403Forbidden },
                _ => resultado.TieneValor ? new OkObjectResult(resultado.ValorObjeto) : new NoContentResult()
            };
        }
    }
}
