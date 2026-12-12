using System.Diagnostics;
using System.Text.RegularExpressions;

namespace SistemaSolicitudes.Tests.Web
{
    // Las pruebas de la lógica pura de JavaScript (SistemaSolicitudes.Tests/Web/Js) usan node:test; esta prueba las corre
    // dentro de `dotnet test` para que nadie tenga que acordarse de `node --test`
    public class PruebasDeJavaScriptTests
    {
        private static readonly TimeSpan Limite = TimeSpan.FromMinutes(2);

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
            // El reportero TAP fija el formato del resumen sin depender de la versión de Node
            var inicio = new ProcessStartInfo("node", ["--test", "--test-reporter=tap", CarpetaDePruebasJs()])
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

                using var tiempo = new CancellationTokenSource(Limite);
                try { await proceso.WaitForExitAsync(tiempo.Token); }
                catch (OperationCanceledException)
                {
                    // Un Node colgado no debe dejar `dotnet test` esperando para siempre
                    proceso.Kill(entireProcessTree: true);
                    Assert.Fail($"node --test no terminó en {Limite.TotalSeconds:0} s.");
                }

                var texto = await salida + await errores;
                Assert.True(proceso.ExitCode == 0, "node --test falló:\n" + texto);

                // Un código de salida 0 no basta: si Node no encuentra archivos también sale con 0 sin correr nada
                var pasaron = Regex.Match(texto, @"^# pass (\d+)", RegexOptions.Multiline);
                Assert.True(pasaron.Success && int.Parse(pasaron.Groups[1].Value) > 0, "node --test no corrió ninguna prueba:\n" + texto);
                Assert.Matches(new Regex(@"^# fail 0\b", RegexOptions.Multiline), texto);
            }
        }
    }
}
