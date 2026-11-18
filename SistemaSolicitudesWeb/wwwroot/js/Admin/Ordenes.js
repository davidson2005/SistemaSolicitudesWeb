(function () {
  // esta variable busca al elemento con id vista ordenes
  const contenedor = document.getElementById("vistaOrdenes");
  const urlOrdenes = contenedor.dataset.urlOrdenes;
  const texto = document.getElementById("textoFiltroSeleccionado");
  const inputFecha = document.getElementById("inputFechaFiltro");

  document.querySelectorAll("[data-filtro]").forEach((opcion) => {
    opcion.addEventListener("click", (e) => {
      e.preventDefault();
      //evita que # suba la pagina
      const filtro = opcion.dataset.filtro;

      // "recientes", "antiguas" o "fechas"

      texto.textContent = opcion.textContent;

      if (filtro === "fechas") {
        inputFecha.classList.remove("d-none");
        inputFecha.focus();
      } else {
        inputFecha.classList.add("d-none");
        inputFecha.value = "";
      }
    });
  });

  function celda(valor_celda) {
    const td = document.createElement("td");
    td.textContent = texto ?? "";
    return td;
  }

  function pintarFila(orden) {
    const Fila = [
      orden.NumeroDeControl,
      orden.TipoMantenimiento,
      orden.Tiposervicio,
      orden.Tecnicoasignado,
      orden.FechaDeRealizacion,
      orden.TrabajoRealizado,
      orden.Programa,
      orden.VerificadoLiberado,
      orden.MaterialUtilizado,
      Gestion,
    ];
  }
})();
