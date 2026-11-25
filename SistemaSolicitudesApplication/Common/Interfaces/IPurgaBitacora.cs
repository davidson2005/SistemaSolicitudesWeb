namespace SistemaSolicitudesApplication.Common.Interfaces
{
    // Llama al procedimiento almacenado que borra los registros de la bitácora con más de 2 años (la bitácora es inmutable
    // para todo lo demás). Va aparte de IAplicacionDbContext, que reciben todos los servicios, para que solo BitacoraService
    // (que valida el rol) pueda purgar. El SQL vive en Infrastructure; la Aplicación no conoce el motor
    public interface IPurgaBitacora
    {
        // Devuelve cuántos registros borró. Una purga que se ejecuta y no encuentra nada que pase de 2 años también deja
        // constancia (0); un fallo o un rechazo de las validaciones del procedimiento no deja constancia en la base
        // (quedan en el log de la app). Si el procedimiento rechaza al usuario o el motivo, devuelve el error en vez de lanzar
        Task<ResultadoServicio<int>> PurgarBitacoraAsync(int usuarioId, string motivo);
    }
}
