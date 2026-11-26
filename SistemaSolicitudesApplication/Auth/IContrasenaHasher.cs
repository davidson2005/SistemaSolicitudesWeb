namespace SistemaSolicitudesApplication.Auth
{
    // Lo implementa ContrasenaHasher (Infrastructure). Application solo sabe que las contraseñas
    // se guardan como hash; el algoritmo y su formato son detalle de Infrastructure
    public interface IContrasenaHasher
    {
        string Hashear(string contrasena);

        VerificacionContrasena Verificar(string hash, string contrasena);

        // Indica si el valor guardado ya es un hash (y no una contraseña en texto plano)
        bool EsHash(string valor);
    }

    public enum VerificacionContrasena
    {
        Incorrecta,
        Correcta,
        CorrectaRequiereRehash // Es correcta, pero se guardó con un algoritmo anterior y hay que volver a hashearla
    }
}
