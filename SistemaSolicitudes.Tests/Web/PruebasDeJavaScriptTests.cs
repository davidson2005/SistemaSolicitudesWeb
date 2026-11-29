using System.Diagnostics;

namespace SistemaSolicitudes.Tests.Web
{
    // Las pruebas de la lógica pura de JavaScript (SistemaSolicitudes.Tests/Web/Js) usan node:test; esta prueba las corre
    // dentro de `dotnet test` para que nadie tenga que acordarse de `node --test`
    public class PruebasDeJavaScriptTests
    {
        private static string CarpetaDePruebasJs()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            {
                var candidata = Path.Combine(dir.FullName, "SistemaSolicitudes.Tests", "Web", "Js");
                if (Directory.Exists(candidata)) return candidata;
            }
            throw new DirectoryNotFoundException("No se encontró SistemaSolicitudes.Tests/Web/Js a partir de " + AppContext.BaseDirectory);
        }

        [Fact]
        public async Task LasPruebasDeJavaScriptPasan()
        {
            var inicio = new ProcessStartInfo("node", ["--test", CarpetaDePruebasJs()])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };

            Process proceso;
            try { proceso = Process.Start(inicio)!; }
            catch (System.ComponentModel.Win32Exception)
            {
                // Sin Node no hay forma de correrlas: fallar con instrucciones es mejor que pasar en silencio
                Assert.Fail("Hace falta Node.js (node en el PATH) para correr las pruebas de JavaScript de SistemaSolicitudes.Tests/Web/Js.");
                return;
            }

            using (proceso)
            {
                var salida = proceso.StandardOutput.ReadToEndAsync();
                var errores = proceso.StandardError.ReadToEndAsync();
                await proceso.WaitForExitAsync();

                Assert.True(proceso.ExitCode == 0, "node --test falló:\n" + await salida + await errores);
            }
        }
    }
}
