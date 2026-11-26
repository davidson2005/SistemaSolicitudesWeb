using System;
using System.Collections.Generic;
using System.Text;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesCore.Entidades.Inventario
{
    // Una pieza del almacén. El saldo (CantidadDisponible) solo baja con Descontar, que no lo deja en negativo:
    // ningún servicio puede escribirlo directo ni dejarlo descuadrado de los movimientos
    public class Material
    {
        // EF Core la usa al leer de la base; el código crea materiales con Crear
        private Material() { }

        // Alta con el saldo con que arranca. Es una alta sin movimiento: sirve para la carga inicial del catálogo; el saldo solo
        // BAJA después, con Descontar, que siempre deja su movimiento de salida. Subir el saldo (entradas) no existe todavía
        public static Material Crear(string codigo, string nombre, string unidadMedida, int cantidadInicial, int cantidadMinima, int? categoriaId = null)
        {
            if (string.IsNullOrWhiteSpace(codigo)) throw new ArgumentException("El código es requerido.", nameof(codigo));
            if (string.IsNullOrWhiteSpace(nombre)) throw new ArgumentException("El nombre es requerido.", nameof(nombre));
            if (string.IsNullOrWhiteSpace(unidadMedida)) throw new ArgumentException("La unidad de medida es requerida.", nameof(unidadMedida));
            if (cantidadInicial < 0) throw new ArgumentOutOfRangeException(nameof(cantidadInicial), "La cantidad inicial no puede ser negativa.");
            if (cantidadMinima < 0) throw new ArgumentOutOfRangeException(nameof(cantidadMinima), "La cantidad mínima no puede ser negativa.");

            return new Material
            {
                Codigo = codigo.Trim(),
                Nombre = nombre.Trim(),
                UnidadMedida = unidadMedida.Trim(),
                CantidadDisponible = cantidadInicial,
                CantidadMinima = cantidadMinima,
                CategoriaId = categoriaId
            };
        }

        public int Id { get; private set; }

        public string Codigo { get; private set; } = string.Empty; // Clave única de almacén, ej. "MAT-001"

        public string Nombre { get; private set; } = string.Empty;

        public string UnidadMedida { get; private set; } = string.Empty; // Ej. "Pieza", "Metro", "Litro"

        // Desnormalizado a propósito: es el saldo de MovimientoInventario. Actualizarlo y registrar
        // el movimiento siempre en el mismo SaveChanges para que no se descuadren
        public int CantidadDisponible { get; private set; }

        public int CantidadMinima { get; private set; }

        // Opcional: los materiales anteriores a las categorías quedan sin clasificar
        public int? CategoriaId { get; private set; }
        public Categoria? Categoria { get; private set; }

        public ICollection<OrdenMaterial> OrdenMateriales { get; private set; } = new List<OrdenMaterial>();
        public ICollection<MovimientoInventario> Movimientos { get; private set; } = new List<MovimientoInventario>();

        // Estado calculado del inventario (no se guarda en la BD)
        public EstadoInventario EstadoInventario =>
            CantidadDisponible <= 0 ? EstadoInventario.Agotado
            : CantidadDisponible <= CantidadMinima ? EstadoInventario.PorAgotarse
            : EstadoInventario.Disponible;

        // Indica si se puede surtir la cantidad pedida sin quedar en negativo
        public bool PuedeSurtir(int cantidad) => cantidad > 0 && cantidad <= CantidadDisponible;

        // Descuenta del inventario y deja en el mismo acto el movimiento de salida (quién y cuándo): el saldo y su bitácora
        // no pueden descuadrarse porque no hay forma de bajar el saldo sin ella. Lanza excepción si se pide más de lo disponible
        public MovimientoInventario Descontar(int cantidad, DateTime fecha, int usuarioId)
        {
            if (cantidad <= 0)
                throw new ArgumentException("La cantidad debe ser mayor a cero.", nameof(cantidad));
            if (cantidad > CantidadDisponible)
                throw new InvalidOperationException(
                    $"No hay suficiente {Nombre}. Disponible: {CantidadDisponible} {UnidadMedida}, solicitado: {cantidad}.");

            CantidadDisponible -= cantidad;
            var movimiento = MovimientoInventario.ParaMaterial(Id, TipoMovimiento.Salida, cantidad, fecha, usuarioId);
            Movimientos.Add(movimiento);
            return movimiento;
        }
    }

    public enum EstadoInventario
    {
        Disponible = 1,   // Hay más que la cantidad mínima
        PorAgotarse = 2,  // Quedan igual o menos que la cantidad mínima
        Agotado = 3       // Ya no hay existencias
    }
}
