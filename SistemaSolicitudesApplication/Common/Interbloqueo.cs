namespace SistemaSolicitudesApplication.Common
{
    public static class Interbloqueo
    {
        // SQL Server eligió esta petición como víctima de un interbloqueo (error 1205). Application no conoce SqlException: se lee su Number.
        // El interbloqueo también puede salir en una lectura dentro de una transacción serializable, que el contexto no envuelve
        public static bool Es(Exception ex) =>
            ex is Interfaces.InterbloqueoException || (ex is System.Data.Common.DbException && ex.GetType().GetProperty("Number")?.GetValue(ex) is 1205);
    }
}
