using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SistemaSolicitudesWeb.Controllers.Proxy
{
    // El proxy reenvía el cuerpo de la petición tal cual. Si MVC lo lee antes para llenar los proveedores de valores (formulario y
    // archivos), el flujo ya está consumido y la API recibe el cuerpo vacío ("Unexpected end of Stream"). Con este filtro MVC no
    // toca el formulario y el cuerpo llega entero a la acción.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class SinLecturaDelFormularioAttribute : Attribute, IResourceFilter
    {
        public void OnResourceExecuting(ResourceExecutingContext context)
        {
            context.ValueProviderFactories.RemoveType<FormValueProviderFactory>();
            context.ValueProviderFactories.RemoveType<FormFileValueProviderFactory>();
            context.ValueProviderFactories.RemoveType<JQueryFormValueProviderFactory>();
        }

        public void OnResourceExecuted(ResourceExecutedContext context) { }
    }
}
