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

    public interface IBitacoraService
    {
        Task<ResultadoServicio<PurgaBitacoraDto>> PurgarAsync(string? motivo);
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
