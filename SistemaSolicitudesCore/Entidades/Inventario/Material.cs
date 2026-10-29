using System;
using System.Collections.Generic;
using System.Text;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesCore.Entidades.Inventario
{
    public class Material
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = string.Empty;

        public string UnidadMedida { get; set; } = string.Empty; // Ej. "Pieza", "Metro", "Litro"

        public int CantidadDisponible { get; set; }

        public int CantidadMinima { get; set; }

        public ICollection<OrdenMaterial> OrdenMateriales { get; set; } = new List<OrdenMaterial>();

        // Estado calculado del inventario (no se guarda en la BD)
        public EstadoInventario EstadoInventario =>
            CantidadDisponible <= 0 ? EstadoInventario.Agotado
            : CantidadDisponible <= CantidadMinima ? EstadoInventario.PorAgotarse
            : EstadoInventario.Disponible;

        // Indica si se puede surtir la cantidad pedida sin quedar en negativo
        public bool PuedeSurtir(int cantidad) => cantidad > 0 && cantidad <= CantidadDisponible;

        // Descuenta del inventario. Lanza excepción si se pide más de lo disponible.
        public void Descontar(int cantidad)
        {
            if (cantidad <= 0)
                throw new ArgumentException("La cantidad debe ser mayor a cero.", nameof(cantidad));
            if (cantidad > CantidadDisponible)
                throw new InvalidOperationException(
                    $"No hay suficiente {Nombre}. Disponible: {CantidadDisponible} {UnidadMedida}, solicitado: {cantidad}.");

            CantidadDisponible -= cantidad;
        }
    }

    public enum EstadoInventario
    {
        Disponible = 1,   // Hay más que la cantidad mínima
        PorAgotarse = 2,  // Quedan igual o menos que la cantidad mínima
        Agotado = 3       // Ya no hay existencias
    }
}
