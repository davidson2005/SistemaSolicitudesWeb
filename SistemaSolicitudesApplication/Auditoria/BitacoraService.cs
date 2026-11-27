using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Auditoria
{
    public class PurgarBitacoraDto
    {
        public string Motivo { get; set; } = string.Empty;
    }

    public class PurgaBitacoraDto
    {
        public int Filas { get; set; }
    }

    public class RegistroBitacoraDto
    {
        public int Id { get; set; }
        public string Entidad { get; set; } = string.Empty;
        public string Clave { get; set; } = string.Empty;
        public string Accion { get; set; } = string.Empty;
        public int UsuarioId { get; set; }
        public string Usuario { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public string? Detalle { get; set; }
    }

    public class FiltroBitacora
    {
        public string? Entidad { get; set; }
        public string? Clave { get; set; }
        public string? Accion { get; set; }
        public int? UsuarioId { get; set; }
        public DateTime? Desde { get; set; }
        public DateTime? Hasta { get; set; }
        public int Pagina { get; set; } = 1;
        public int TamanoPagina { get; set; } = 50;
    }

    public interface IBitacoraService
    {
        Task<ResultadoServicio<PurgaBitacoraDto>> PurgarAsync(string? motivo);

        // Consulta de la bitácora con filtros (RF-027): del más reciente al más antiguo, en páginas de hasta 100
        Task<ResultadoServicio<PaginaDto<RegistroBitacoraDto>>> ConsultarAsync(FiltroBitacora filtro);
    }

    // La bitácora es inmutable (trigger TR_Bitacora_Inmutable). La única forma de borrarla es el procedimiento almacenado
    // usp_PurgarBitacora, que solo quita lo que pasa de 2 años, vuelve a activar el trigger y deja una constancia permanente
    // en PurgasBitacora. La cuenta de la API solo necesita EXECUTE sobre ese procedimiento, nunca ALTER sobre la tabla
    public class BitacoraService : IBitacoraService
    {
        private const int MaximoMotivo = 300;

        private readonly IAplicacionDbContext _context;
        private readonly IPurgaBitacora _purga;
        private readonly IUsuarioActual _usuario;
        private readonly ILogger<BitacoraService> _logger;

        public BitacoraService(IAplicacionDbContext context, IPurgaBitacora purga, IUsuarioActual usuario, ILogger<BitacoraService> logger)
        {
            _context = context;
            _purga = purga;
            _usuario = usuario;
            _logger = logger;
        }

        public async Task<ResultadoServicio<PaginaDto<RegistroBitacoraDto>>> ConsultarAsync(FiltroBitacora filtro)
        {
            var (error, _) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.SuperAdmin, "Solo el administrador consulta la bitácora.");
            if (error is not null) return ResultadoServicio<PaginaDto<RegistroBitacoraDto>>.DesdeError(error);
            if (filtro.Desde is { } d && filtro.Hasta is { } h && d.Date > h.Date)
                return ResultadoServicio<PaginaDto<RegistroBitacoraDto>>.Invalido("La fecha inicial no puede ser posterior a la final.");

            var consulta = _context.Bitacora.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(filtro.Entidad)) { var entidad = filtro.Entidad.Trim(); consulta = consulta.Where(b => b.Entidad == entidad); }
            if (!string.IsNullOrWhiteSpace(filtro.Clave)) { var clave = filtro.Clave.Trim(); consulta = consulta.Where(b => b.Clave == clave); }
            if (!string.IsNullOrWhiteSpace(filtro.Accion)) { var accion = filtro.Accion.Trim(); consulta = consulta.Where(b => b.Accion == accion); }
            if (filtro.UsuarioId is { } usuarioId) consulta = consulta.Where(b => b.UsuarioId == usuarioId);
            if (filtro.Desde is { } desde) { var inicio = desde.Date; consulta = consulta.Where(b => b.Fecha >= inicio); }
            if (filtro.Hasta is { } hasta && hasta.Date < DateTime.MaxValue.Date.AddDays(-2)) { var fin = hasta.Date.AddDays(1); consulta = consulta.Where(b => b.Fecha < fin); }

            var pagina = Math.Clamp(filtro.Pagina, 1, 100_000);   // el tope evita que (pagina - 1) * tamano desborde un int
            var tamano = filtro.TamanoPagina is < 1 or > 100 ? 50 : filtro.TamanoPagina;
            var total = await consulta.CountAsync();
            var filas = await consulta.OrderByDescending(b => b.Fecha).ThenByDescending(b => b.Id)
                .Skip((pagina - 1) * tamano).Take(tamano)
                .Select(b => new RegistroBitacoraDto
                {
                    Id = b.Id, Entidad = b.Entidad, Clave = b.Clave, Accion = b.Accion, UsuarioId = b.UsuarioId,
                    Usuario = b.Usuario.Nombre + " " + b.Usuario.Apellido, Fecha = b.Fecha, Detalle = b.Detalle
                }).ToListAsync();
            return ResultadoServicio<PaginaDto<RegistroBitacoraDto>>.Ok(new PaginaDto<RegistroBitacoraDto> { Pagina = pagina, TamanoPagina = tamano, Total = total, Datos = filas });
        }

        // Solo SUPER_ADMIN. El corte de 2 años lo aplica el procedimiento, no el cliente
        public async Task<ResultadoServicio<PurgaBitacoraDto>> PurgarAsync(string? motivo)
        {
            if (_usuario.Id is not { } usuarioId)
                return ResultadoServicio<PurgaBitacoraDto>.NoAutorizado("Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.");
            if (_usuario.Rol != Rol.SuperAdmin)
                return ResultadoServicio<PurgaBitacoraDto>.Prohibido("Solo el administrador puede purgar la bitácora.");

            var texto = motivo?.Trim();
            if (string.IsNullOrEmpty(texto))
                return ResultadoServicio<PurgaBitacoraDto>.Invalido("Escribe el motivo de la purga.");
            if (texto.Length > MaximoMotivo)
                return ResultadoServicio<PurgaBitacoraDto>.Invalido($"El motivo no puede pasar de {MaximoMotivo} caracteres.");

            // El rol viene del token (dura 3 horas): un administrador desactivado o degradado no debe poder purgar con uno viejo
            if (!await _context.Usuarios.AnyAsync(u => u.Id == usuarioId && u.activo && u.Rol!.RolNombre == Rol.SuperAdmin))
                return ResultadoServicio<PurgaBitacoraDto>.Prohibido("Solo un administrador activo puede purgar la bitácora.");

            var purga = await _purga.PurgarBitacoraAsync(usuarioId, texto);
            if (!purga.Exito)
                return ResultadoServicio<PurgaBitacoraDto>.DesdeError(purga);

            _logger.LogWarning("El usuario {Usuario} purgó {Filas} registro(s) de la bitácora. Motivo: {Motivo}", usuarioId, purga.Valor, texto);
            return ResultadoServicio<PurgaBitacoraDto>.Ok(new PurgaBitacoraDto { Filas = purga.Valor });
        }
    }
}
