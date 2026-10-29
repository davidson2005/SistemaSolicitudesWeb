namespace SistemaSolicitudesApplication.Common
{
    // Una página de resultados de una tabla (lista paginada)
    public class PaginaDto<T>
    {
        public int Pagina { get; set; }
        public int TamanoPagina { get; set; }
        public int Total { get; set; }
        public List<T> Datos { get; set; } = new();
    }
}
