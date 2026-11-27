namespace SistemaSolicitudesCore.Entidades.Auditoria
{
    // Hasta qué registro de la bitácora ya se mandaron (o se descartaron) los avisos por correo. Es una sola fila: así, si la API se reinicia,
    // retoma desde ahí y no pierde los avisos pendientes (la bitácora es la cola). Los setters son internal (EF y las pruebas)
    public class ProgresoDeAvisos
    {
        public const int IdUnico = 1;

        // EF Core la usa al leer de la base; el código la crea con Crear
        internal ProgresoDeAvisos() { }

        public static ProgresoDeAvisos Crear(int ultimoRegistroId)
        {
            if (ultimoRegistroId < 0) throw new ArgumentOutOfRangeException(nameof(ultimoRegistroId));
            return new ProgresoDeAvisos { Id = IdUnico, UltimoRegistroId = ultimoRegistroId };
        }

        public int Id { get; internal set; }
        public int UltimoRegistroId { get; internal set; }

        // Solo hacia adelante: el progreso nunca retrocede
        public void Avanzar(int registroId)
        {
            if (registroId > UltimoRegistroId) UltimoRegistroId = registroId;
        }
    }
}
