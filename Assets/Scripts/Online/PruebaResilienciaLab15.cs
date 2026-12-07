// ============ LAB 15: PRUEBA DE RESILIENCIA Y RED MALA EN "pruebas de tareas" ============
// Se instala automáticamente al cargar la escena "pruebas de tareas".
// Ejecuta el circuito completo del Paso 6 (con reintentos hasta 12 veces reutilizando el
// mismo idOperacion) y la verificación de idempotencia del Paso 7, midiendo tiempos e intentos
// para documentar el comportamiento del cliente bajo red mala (red_mala.py).

#if UGS_ON
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Lab09;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models.Data.Player;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

public class PruebaResilienciaLab15 : MonoBehaviour
{
    const string EscenaObjetivo = "pruebas de tareas";
    const string Modulo = "Tienda";
    const int MaxIntentos = 12;

    string entorno = "development";
    string perfilActual = "lab15_p1";
    string heroeCompra = "escudero"; // 500 ORO = saldo inicial protegido
    string rivalNpc = "npc_practica_1";

    bool corriendo;
    bool mostrarPanel = true;
    string resumen = "Listo para probar Lab 15 (Paso 6 bajo red mala / Paso 7 idempotencia).";
    readonly List<string> bitacora = new List<string>();
    Vector2 scroll;

    // AfterSceneLoad solo corre una vez al arrancar el juego. Si la escena se carga
    // más tarde (por ejemplo desde un build que empieza en Lab01), hay que escuchar
    // sceneLoaded para instalar el panel igual.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void EngancharEscenas()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
    }

    static void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        if (escena.name == EscenaObjetivo) InstalarEnEscenaDePruebas();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstalarEnEscenaDePruebas()
    {
        if (SceneManager.GetActiveScene().name != EscenaObjetivo) return;
        if (FindFirstObjectByType<PruebaResilienciaLab15>() != null) return;

        // Pausar la batalla local en esta escena para probar con comodidad.
        var gestor = FindFirstObjectByType<GestorTurnos>();
        if (gestor != null)
        {
            gestor.StopAllCoroutines();
            gestor.enabled = false;
            if (gestor.botonPasarTurno != null) gestor.botonPasarTurno.interactable = false;
        }
        var moneda = FindFirstObjectByType<MonedaInicial>();
        if (moneda != null)
        {
            moneda.StopAllCoroutines();
            moneda.enabled = false;
            if (moneda.textoMoneda != null) moneda.textoMoneda.gameObject.SetActive(false);
            if (moneda.monedaVisual != null) moneda.monedaVisual.gameObject.SetActive(false);
        }
        var temp = FindFirstObjectByType<Temporizador>();
        if (temp != null) temp.PausarTemporizador();

        var go = new GameObject("PruebaResilienciaLab15");
        go.AddComponent<PruebaResilienciaLab15>();
    }

    void Registrar(string linea)
    {
        string conHora = $"[{DateTime.Now:HH:mm:ss}] {linea}";
        bitacora.Add(conHora);
        while (bitacora.Count > 60) bitacora.RemoveAt(0);
        Debug.Log("[Lab15] " + linea);
    }

    async Task<(T valor, int intentos, double segs)> ConReintentos<T>(string nombre, Func<Task<T>> accion)
    {
        var reloj = Stopwatch.StartNew();
        Exception ultimoError = null;
        for (int intento = 1; intento <= MaxIntentos; intento++)
        {
            try
            {
                T r = await accion();
                reloj.Stop();
                if (intento > 1)
                    Registrar($"{nombre}: OK en intento {intento}/{MaxIntentos} ({reloj.Elapsed.TotalSeconds:0.0} s)");
                return (r, intento, reloj.Elapsed.TotalSeconds);
            }
            catch (Exception e)
            {
                ultimoError = e;
                Registrar($"{nombre}: fallo intento {intento}/{MaxIntentos} -> {e.GetType().Name}: {e.Message}");
                await Task.Delay(350);
            }
        }
        reloj.Stop();
        throw new Exception($"{nombre} agotó {MaxIntentos} intentos ({reloj.Elapsed.TotalSeconds:0.0} s): {ultimoError?.Message}", ultimoError);
    }

    public async void CorrerPaso6()
    {
        if (corriendo) return;
        corriendo = true;
        bitacora.Clear();
        perfilActual = "lab15_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        var sesionReloj = Stopwatch.StartNew();

        try
        {
            Registrar($"=== PASO 6 · SESIÓN COMPLETA ({entorno}, perfil nuevo '{perfilActual}') ===");

            // 1. Inicio de sesión (jugador nuevo anónimo)
            var login = await ConReintentos("Inicio de sesión", async () =>
            {
                await ServiciosBootstrap.InicializarAsync(entorno);
                var auth = AuthenticationService.Instance;
                if (auth.IsSignedIn) auth.SignOut(false);
                if (auth.Profile != perfilActual) auth.SwitchProfile(perfilActual);
                await auth.SignInAnonymouslyAsync();
                return auth.PlayerId;
            });
            Registrar($"1) Inicio de sesión: {login.segs:0.0} s ({login.intentos} intento/s) | PlayerId={login.valor}");

            // 2. Config remota (VistaEvento)
            var rc = await ConReintentos("Config remota", () =>
                CloudCodeService.Instance.CallModuleEndpointAsync<VistaEventoDto>(
                    Modulo, "VistaEvento", new Dictionary<string, object>()));
            Registrar($"2) Remote Config (VistaEvento): {rc.segs:0.0} s ({rc.intentos} intento/s) | {rc.valor?.Mensaje}");

            // 3. Estado inicial protegido (EstadoInicial + lectura Cloud Save)
            string opInicial = Guid.NewGuid().ToString("N");
            var est = await ConReintentos("Estado inicial", async () =>
            {
                var r = await CloudCodeService.Instance.CallModuleEndpointAsync<ResultadoEstadoInicialDto>(
                    Modulo, "EstadoInicial", new Dictionary<string, object> { { "idOperacion", opInicial } });
                var keys = new HashSet<string> { Llaves.Inventario, Llaves.Saldos, Llaves.Operaciones };
                await CloudSaveService.Instance.Data.Player.LoadAsync(keys, new LoadOptions(new ProtectedReadAccessClassOptions()));
                return r;
            });
            Registrar($"3) Estado inicial: {est.segs:0.0} s ({est.intentos} intento/s) | saldo={est.valor?.Saldo}");

            // 4. Compra (con MISMO idOperacion en todos los reintentos)
            string opCompra = Guid.NewGuid().ToString("N");
            var compra = await ConReintentos("Compra (" + heroeCompra + ")", () =>
                CloudCodeService.Instance.CallModuleEndpointAsync<ResultadoCompraDto>(
                    Modulo, "ComprarHeroe", new Dictionary<string, object>
                    {
                        { "idHeroe", heroeCompra },
                        { "idOperacion", opCompra }
                    }));
            Registrar($"4) Compra: {compra.segs:0.0} s ({compra.intentos} intento/s) | exito={compra.valor?.Exito} repetida={compra.valor?.Repetida} saldo={compra.valor?.Saldo}");

            // 5. Combate (con MISMO idOperacion en todos los reintentos)
            string opCombate = Guid.NewGuid().ToString("N");
            var combate = await ConReintentos("Combate (" + rivalNpc + ")", () =>
                CloudCodeService.Instance.CallModuleEndpointAsync<ResultadoCombate>(
                    Modulo, "ResolverCombate", new Dictionary<string, object>
                    {
                        { "equipo", new List<string> { heroeCompra } },
                        { "idRival", rivalNpc },
                        { "idOperacion", opCombate }
                    }));
            Registrar($"5) Combate: {combate.segs:0.0} s ({combate.intentos} intento/s) | victoria={combate.valor?.Victoria} saldo={combate.valor?.SaldoResultante}");

            sesionReloj.Stop();
            double totalSesion = sesionReloj.Elapsed.TotalSeconds;
            int intentosSesion = login.intentos + rc.intentos + est.intentos + compra.intentos + combate.intentos;
            Registrar($"6) Sesión completa: {totalSesion:0.0} s | intentos de la sesión: {intentosSesion}");

            // 6. 10 combates seguidos reutilizando la conexión viva
            int fallosSeguidos = 0;
            var reloj10 = Stopwatch.StartNew();
            for (int i = 1; i <= 10; i++)
            {
                string opN = Guid.NewGuid().ToString("N");
                var cN = await ConReintentos($"Combate #{i}", () =>
                    CloudCodeService.Instance.CallModuleEndpointAsync<ResultadoCombate>(
                        Modulo, "ResolverCombate", new Dictionary<string, object>
                        {
                            { "equipo", new List<string> { heroeCompra } },
                            { "idRival", rivalNpc },
                            { "idOperacion", opN }
                        }));
                if (cN.intentos > 1) fallosSeguidos += (cN.intentos - 1);
            }
            reloj10.Stop();
            Registrar($"7) 10 combates seguidos: {reloj10.Elapsed.TotalSeconds:0.0} s | reintentos={fallosSeguidos}");

            if (intentosSesion == 5 && fallosSeguidos == 0 && totalSesion < 10)
            {
                Registrar("AVISO: la sesión fue muy rápida y no hubo reintentos. Si el proxy está activo, volvé a ejecutar el Paso 6 para que la pérdida del 30% afecte una conexión nueva.");
                resumen = $"Paso 6 sin reintentos en {totalSesion:0.0} s: revisá que el proxy esté activo y repetí.";
            }
            else
            {
                resumen = $"Paso 6 OK en {totalSesion:0.0} s (10 combates: {fallosSeguidos} reintento/s).";
            }
        }
        catch (Exception e)
        {
            sesionReloj.Stop();
            resumen = "ERROR Paso 6: " + e.Message;
            Registrar("ERROR: " + e.Message);
        }
        finally
        {
            corriendo = false;
        }
    }

    public async void CorrerPaso7Idempotencia()
    {
        if (corriendo) return;
        corriendo = true;
        bitacora.Clear();
        perfilActual = "lab15_idem_" + Guid.NewGuid().ToString("N").Substring(0, 6);

        try
        {
            Registrar($"=== PASO 7 · IDEMPOTENCIA x5 ({entorno}) ===");
            await ServiciosBootstrap.InicializarAsync(entorno);
            var auth = AuthenticationService.Instance;
            if (auth.IsSignedIn) auth.SignOut(false);
            if (auth.Profile != perfilActual) auth.SwitchProfile(perfilActual);
            await auth.SignInAnonymouslyAsync();

            await CloudCodeService.Instance.CallModuleEndpointAsync<ResultadoEstadoInicialDto>(
                Modulo, "EstadoInicial", new Dictionary<string, object> { { "idOperacion", Guid.NewGuid().ToString("N") } });

            int comprasRepetidas = 0;
            string opCompra = Guid.NewGuid().ToString("N");
            for (int i = 1; i <= 5; i++)
            {
                var r = await CloudCodeService.Instance.CallModuleEndpointAsync<ResultadoCompraDto>(
                    Modulo, "ComprarHeroe", new Dictionary<string, object>
                    {
                        { "idHeroe", heroeCompra },
                        { "idOperacion", opCompra }
                    });
                if (i > 1 && r.Repetida) comprasRepetidas++;
                Registrar($"Compra #{i}: exito={r.Exito} repetida={r.Repetida} saldo={r.Saldo} | {r.Mensaje}");
            }

            int combatesRepetidos = 0;
            string opCombate = Guid.NewGuid().ToString("N");
            for (int i = 1; i <= 5; i++)
            {
                var r = await CloudCodeService.Instance.CallModuleEndpointAsync<ResultadoCombate>(
                    Modulo, "ResolverCombate", new Dictionary<string, object>
                    {
                        { "equipo", new List<string> { heroeCompra } },
                        { "idRival", rivalNpc },
                        { "idOperacion", opCombate }
                    });
                if (i > 1 && r.Repetida) combatesRepetidos++;
                Registrar($"Combate #{i}: victoria={r.Victoria} repetida={r.Repetida} saldo={r.SaldoResultante}");
            }

            bool idempotente = comprasRepetidas == 4 && combatesRepetidos == 4;
            resumen = idempotente
                ? "Paso 7 OK: las 5 compras se aplicaron 1 vez y los 5 combates 1 vez; las otras 4 repeticiones volvieron 'repetida'. Revisa el saldo en la bitácora."
                : $"Paso 7 a revisar: compras repetidas={comprasRepetidas}/4, combates repetidos={combatesRepetidos}/4.";
        }
        catch (Exception e)
        {
            resumen = "ERROR Paso 7: " + e.Message;
            Registrar("ERROR: " + e.Message);
        }
        finally
        {
            corriendo = false;
        }
    }

    // ================================================================
    // PASOS 1-5, 2-3, 8: mismas pruebas que ejecuta el pipeline.
    // Se lanzan con dotnet test desde el Editor para tener la evidencia
    // dentro de la propia escena "pruebas de tareas".
    // ================================================================

    static string RaizProyecto
    {
        get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); }
    }

    static string ComandoDotnet()
    {
        string exe = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "dotnet", "dotnet.exe");
        return File.Exists(exe) ? exe : "dotnet";
    }

    static string ComandoPython()
    {
        // Permite apuntar a un Python concreto sin tocar el PATH.
        string configurado = Environment.GetEnvironmentVariable("LAB15_PYTHON");
        if (!string.IsNullOrWhiteSpace(configurado) && File.Exists(configurado))
            return configurado;

        // Python portátil descargado por recursos/scripts/red-mala.ps1 (no instala nada).
        string portatil = Path.Combine(Path.GetTempPath(), "opencode", "python-embed", "python.exe");
        if (File.Exists(portatil)) return portatil;

        return "python";
    }

    static (bool exito, string salida) EjecutarComando(string archivo, string argumentos)
    {
        var psi = new ProcessStartInfo
        {
            FileName = archivo,
            Arguments = argumentos,
            WorkingDirectory = RaizProyecto,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using (var proceso = new Process { StartInfo = psi })
        {
            var salida = new StringBuilder();
            proceso.OutputDataReceived += (s, e) =>
            {
                if (e.Data != null) lock (salida) salida.AppendLine(e.Data);
            };
            proceso.ErrorDataReceived += (s, e) =>
            {
                if (e.Data != null) lock (salida) salida.AppendLine(e.Data);
            };

            proceso.Start();
            proceso.BeginOutputReadLine();
            proceso.BeginErrorReadLine();

            if (!proceso.WaitForExit(15 * 60 * 1000))
            {
                try { proceso.Kill(); } catch { }
                return (false, salida.ToString() + "\n[tiempo agotado: 15 minutos]");
            }

            proceso.WaitForExit();
            return (proceso.ExitCode == 0, salida.ToString());
        }
    }

    async void CorrerPruebas(string filtro, string etiqueta)
    {
        if (corriendo) return;
        corriendo = true;
        bitacora.Clear();
        resumen = "Ejecutando " + etiqueta + " (dotnet test -c Release)...";
        Registrar("=== " + etiqueta + " · dotnet test -c Release ===");

        string proyecto = Path.Combine(RaizProyecto, "Tienda.Pruebas", "Tienda.Pruebas.csproj");
        string argumentos = $"test \"{proyecto}\" -c Release --nologo -v q";
        if (!string.IsNullOrWhiteSpace(filtro))
            argumentos += $" --filter \"{filtro}\"";

        try
        {
            var r = await Task.Run(() => EjecutarComando(ComandoDotnet(), argumentos));
            foreach (string linea in r.salida.Split('\n'))
                if (!string.IsNullOrWhiteSpace(linea)) Registrar(linea.TrimEnd());

            resumen = r.exito
                ? etiqueta + ": TODAS CORRECTAS. El pipeline puede desplegar."
                : etiqueta + ": FALLARON. El pipeline NO debe desplegar.";
        }
        catch (Exception e)
        {
            resumen = "ERROR al ejecutar dotnet test: " + e.Message;
            Registrar("ERROR: " + e.Message);
        }
        finally
        {
            corriendo = false;
        }
    }

    // ================================================================
    // PASOS 9 Y 10: bot de carga en Python (mismo que usa la entrega).
    // Solo development: no ensucia production.
    // ================================================================

    async void CorrerBotCarga(bool carrera)
    {
        if (corriendo) return;
        if (entorno != "development")
        {
            resumen = "Los pasos 9 y 10 se ejecutan solo en development.";
            return;
        }

        corriendo = true;
        bitacora.Clear();
        string escenario = carrera ? "carrera" : "compra";
        string parametros = carrera ? "2 --jugadores 20" : "50";

        resumen = carrera
            ? "Paso 10: 20 jugadores comprando 2 unidades a la vez..."
            : "Paso 9: 50 compras concurrentes en development...";

        Registrar(carrera
            ? "=== PASO 10 · CARRERA: 20 jugadores, saldo para una sola compra ==="
            : "=== PASO 9 · CARGA: 50 compras concurrentes ===");

        string script = Path.Combine(RaizProyecto, "recursos", "pruebas", "bot_carga.py");
        string argumentos =
            $"\"{script}\" --ambiente development --escenario {escenario} --peticiones {parametros}";

        try
        {
            string py = ComandoPython();
            (bool exito, string salida) r;
            try
            {
                r = await Task.Run(() => EjecutarComando(py, argumentos));
            }
            catch (Exception) when (py != "py")
            {
                // En Windows suele existir el lanzador "py" aunque "python" no esté en PATH.
                r = await Task.Run(() => EjecutarComando("py", argumentos));
            }

            foreach (string linea in r.salida.Split('\n'))
                if (!string.IsNullOrWhiteSpace(linea)) Registrar(linea.TrimEnd());

            resumen = r.exito
                ? (carrera ? "Paso 10 terminado: revisa RESULTADOS CARRERA." : "Paso 9 terminado: revisa los percentiles.")
                : "El bot terminó con error. Revisa el detalle (¿Python instalado? ¿módulo desplegado?).";
        }
        catch (Exception e)
        {
            resumen = "ERROR al lanzar el bot: " + e.Message;
            Registrar("ERROR: " + e.Message);
        }
        finally
        {
            corriendo = false;
        }
    }

    static void AbrirCarpeta(string ruta)
    {
        if (!Directory.Exists(ruta)) Directory.CreateDirectory(ruta);
        Application.OpenURL("file:///" + ruta.Replace("\\", "/"));
    }

    string ReporteTexto()
    {
        var sb = new StringBuilder();
        sb.AppendLine(resumen);
        foreach (string l in bitacora) sb.AppendLine(l);
        return sb.ToString();
    }

    void GuardarReporte()
    {
        try
        {
            string dir = Path.Combine(RaizProyecto, "recursos", "evidencias");
            Directory.CreateDirectory(dir);
            string archivo = Path.Combine(dir, $"lab15-panel-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            File.WriteAllText(archivo, ReporteTexto(), new UTF8Encoding(false));
            resumen = "Reporte guardado en " + archivo;
            Registrar("Reporte guardado: " + archivo);
        }
        catch (Exception e)
        {
            resumen = "No se pudo guardar el reporte: " + e.Message;
        }
    }

    void OnGUI()
    {
        if (!mostrarPanel)
        {
            if (GUI.Button(new Rect(10, 10, 180, 32), "Abrir Panel Lab 15"))
                mostrarPanel = true;
            return;
        }

        GUILayout.BeginArea(new Rect(15, 15, 820, Screen.height - 30), GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.Label($"LAB 15 · PRUEBAS DE TAREAS  ({entorno})");
        if (GUILayout.Button("Ocultar", GUILayout.Width(80))) mostrarPanel = false;
        GUILayout.EndHorizontal();

        GUILayout.Label("Escena \"pruebas de tareas\" · 1-5 unitarias · 2-3 combate · 6 red mala · 7 idempotencia · 8 retención · 9 carga · 10 carrera");

        GUILayout.BeginHorizontal();
        GUILayout.Label("Entorno:", GUILayout.Width(60));
        entorno = GUILayout.TextField(entorno, GUILayout.Width(120));
        GUILayout.Label("Héroe (500 ORO):", GUILayout.Width(115));
        heroeCompra = GUILayout.TextField(heroeCompra, GUILayout.Width(110));
        GUILayout.EndHorizontal();

        GUI.enabled = !corriendo;
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Pasos 1-5 · Todas las pruebas", GUILayout.Height(34)))
            CorrerPruebas("", "PASOS 1-5");
        if (GUILayout.Button("Paso 2-3 · Casos de combate", GUILayout.Height(34)))
            CorrerPruebas("FullyQualifiedName~CombateCasosPruebas", "PASOS 2-3");
        if (GUILayout.Button("Paso 8 · Retención de recibos", GUILayout.Height(34)))
            CorrerPruebas("FullyQualifiedName~ResilienciaPruebas", "PASO 8");
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Paso 6 · Red mala (12 reintentos + 10 combates)", GUILayout.Height(34)))
            CorrerPaso6();
        if (GUILayout.Button("Paso 7 · Idempotencia (x5)", GUILayout.Height(34)))
            CorrerPaso7Idempotencia();
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Paso 9 · Carga 50 compras (development)", GUILayout.Height(34)))
            CorrerBotCarga(false);
        if (GUILayout.Button("Paso 10 · Carrera 20 jugadores (development)", GUILayout.Height(34)))
            CorrerBotCarga(true);
        GUILayout.EndHorizontal();
        GUI.enabled = true;

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Copiar reporte", GUILayout.Width(120)))
        {
            GUIUtility.systemCopyBuffer = ReporteTexto();
            resumen = "Reporte copiado al portapapeles.";
        }
        if (GUILayout.Button("Guardar reporte", GUILayout.Width(120)))
            GuardarReporte();
        if (GUILayout.Button("Abrir evidencias", GUILayout.Width(120)))
            AbrirCarpeta(Path.Combine(RaizProyecto, "recursos", "evidencias"));
        if (GUILayout.Button("Abrir pruebas (bot/red mala)", GUILayout.Width(180)))
            AbrirCarpeta(Path.Combine(RaizProyecto, "recursos", "pruebas"));
        if (GUILayout.Button("Menú principal", GUILayout.Width(120)))
            SceneManager.LoadScene("OpeningMainScene");
        GUILayout.EndHorizontal();

        GUILayout.Label(resumen);

        scroll = GUILayout.BeginScrollView(scroll);
        foreach (string l in bitacora)
            GUILayout.Label(l);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
#endif
