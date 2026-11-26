const passwordInput = document.getElementById("passwordInput");
const togglePasswordButton = document.getElementById("togglePassword");
const icon = togglePasswordButton.querySelector("i");

togglePasswordButton.addEventListener("click", () => {
  // Cambiar entre password y text
  const type =
    passwordInput.getAttribute("type") === "password" ? "text" : "password";
  passwordInput.setAttribute("type", type);

  // Cambiar el ícono (ojo abierto / ojo cerrado)
  icon.classList.toggle("bi-eye-fill");
  icon.classList.toggle("bi-eye-slash-fill");
});
