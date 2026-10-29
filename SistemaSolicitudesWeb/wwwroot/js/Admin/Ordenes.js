(function () {
  const texto = document.getElementById("texto-filtro-seleccionado");
  const inputFecha = document.getElementById("input-fecha-filtro");

  document.querySelectorAll("[data-filtro]").forEach((opcion) => {
    opcion.addEventListener("click", (e) => {
      e.preventDefault();
      //evita que # suba la pagina
      const filtro = opcion.dataset.filtro;

      // "recientes", "antiguas" o "fechas"

      texto.textContent = opcion.textContent;

      if (filtro == "fechas") {
        inputFecha.classList.remove("d-none");
        inputFecha.focus();
      } else {
        inputFecha.classList.add("d-none");
        inputFecha.value = "";
      }
    });
  });
})();
