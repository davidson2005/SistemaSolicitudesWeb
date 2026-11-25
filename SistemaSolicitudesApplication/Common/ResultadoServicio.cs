namespace SistemaSolicitudesApplication.Common
{
    public enum TipoError
    {
        Ninguno,
        NoEncontrado,   // 404
        Conflicto,      // 409: la regla de negocio no lo permite (ej. aceptar una ya rechazada)
        Invalido,       // 400: datos de entrada incorrectos
        NoAutorizado,   // 401: credenciales incorrectas
        DemasiadosIntentos, // 429: bloqueo temporal por intentos fallidos
        Prohibido           // 403: el usuario existe y ve el dato, pero su rol no puede hacer esa acción
    }

    // Los servicios no conocen HTTP: devuelven esto y el controlador lo convierte en respuesta
    public class ResultadoServicio
    {
        public TipoError Error { get; protected init; }
        public string? Mensaje { get; protected init; }
        public bool Exito => Error == TipoError.Ninguno;

        // Solo ResultadoServicio<T> trae un valor para devolver
        public virtual bool TieneValor => false;
        public virtual object? ValorObjeto => null;

        public static ResultadoServicio Ok() => new();
        public static ResultadoServicio NoEncontrado(string mensaje) => new() { Error = TipoError.NoEncontrado, Mensaje = mensaje };
        public static ResultadoServicio Conflicto(string mensaje) => new() { Error = TipoError.Conflicto, Mensaje = mensaje };
        public static ResultadoServicio Invalido(string mensaje) => new() { Error = TipoError.Invalido, Mensaje = mensaje };
        public static ResultadoServicio NoAutorizado(string mensaje) => new() { Error = TipoError.NoAutorizado, Mensaje = mensaje };
        public static ResultadoServicio DemasiadosIntentos(string mensaje) => new() { Error = TipoError.DemasiadosIntentos, Mensaje = mensaje };
        public static ResultadoServicio Prohibido(string mensaje) => new() { Error = TipoError.Prohibido, Mensaje = mensaje };
    }

    public class ResultadoServicio<T> : ResultadoServicio
    {
        public T? Valor { get; private init; }

        public override bool TieneValor => Exito;
        public override object? ValorObjeto => Valor;

        public static ResultadoServicio<T> Ok(T valor) => new() { Valor = valor };

        // Pasa un error de un resultado sin valor (por ejemplo una validación previa) a uno con valor
        public static ResultadoServicio<T> DesdeError(ResultadoServicio error) => new() { Error = error.Error, Mensaje = error.Mensaje };
        public static new ResultadoServicio<T> NoEncontrado(string mensaje) => new() { Error = TipoError.NoEncontrado, Mensaje = mensaje };
        public static new ResultadoServicio<T> Conflicto(string mensaje) => new() { Error = TipoError.Conflicto, Mensaje = mensaje };
        public static new ResultadoServicio<T> Invalido(string mensaje) => new() { Error = TipoError.Invalido, Mensaje = mensaje };
        public static new ResultadoServicio<T> NoAutorizado(string mensaje) => new() { Error = TipoError.NoAutorizado, Mensaje = mensaje };
        public static new ResultadoServicio<T> DemasiadosIntentos(string mensaje) => new() { Error = TipoError.DemasiadosIntentos, Mensaje = mensaje };
        public static new ResultadoServicio<T> Prohibido(string mensaje) => new() { Error = TipoError.Prohibido, Mensaje = mensaje };
    }
}
