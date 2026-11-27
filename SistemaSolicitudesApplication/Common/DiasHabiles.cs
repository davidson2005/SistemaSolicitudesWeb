namespace SistemaSolicitudesApplication.Common
{
    // Los plazos en días hábiles (lunes a viernes) se cuentan desde la fecha y hora del evento que los inicia (SRS, definición de día hábil)
    public static class DiasHabiles
    {
        // La fecha y hora de hace N días hábiles: un evento anterior a ella ya tiene MÁS de N días hábiles. No considera días festivos
        // (shortcut: el calendario escolar no está en el sistema; agregarlo si el Instituto lo pide)
        public static DateTime HaceDiasHabiles(DateTime ahora, int dias)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(dias);

            var fecha = ahora;
            var contados = 0;
            while (contados < dias)
            {
                fecha = fecha.AddDays(-1);
                if (fecha.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                    contados++;
            }
            return fecha;
        }
    }
}
