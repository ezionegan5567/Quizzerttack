// ============ LAB 16: AUDITORÍA DE SEGURIDAD Y ARQUITECTURA ============
// Se instala automáticamente al cargar la escena "pruebas de tareas".
// Cada botón lanza el script reproducible de la entrega (Python o PowerShell)
// y muestra su salida en la bitácora del panel, para capturar la evidencia
// directamente desde Unity.
//
// Regla de oro: production es SOLO LECTURA. Los pasos que crean jugadores,
// compras o escrituras de prueba están bloqueados en production desde el
// propio panel y, además, desde los scripts.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

public class PruebaAuditoriaLab16 : MonoBehaviour
{
    const string EscenaObjetivo = "pruebas de tareas";

    string entorno = "development";
    string equipo = "NN";
    bool corriendo;
    bool mostrarPanel = true;
    PruebaResilienciaLab15 panelLab15;
    string resumen = "Listo para auditar el Lab 16. Empezá por el Paso 1 (logs) o el Paso 6 (inventario).";
    readonly List<string> bitacora = new List<string>();
    Vector2 scroll;

    void Start()
    {
        // En esta escena conviven los paneles del Lab 15 y del Lab 16.
        // Se muestra el del Lab 16 y se deja un botón para alternar.
        panelLab15 = FindFirstObjectByType<PruebaResilienciaLab15>();
        if (panelLab15 != null) panelLab15.enabled = false;
    }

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
        if (FindFirstObjectByType<PruebaAuditoriaLab16>() != null) return;

        // La escena tiene una batalla local de fondo: se pausa para que la
        // captura del panel y de la consola quede limpia.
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

        var go = new GameObject("PruebaAuditoriaLab16");
        go.AddComponent<PruebaAuditoriaLab16>();
    }

    // ================================================================
    // Utilidades de proceso
    // ================================================================

    static string RaizProyecto
    {
        get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); }
    }

    static string ComandoPython()
    {
        string configurado = Environment.GetEnvironmentVariable("LAB16_PYTHON");
        if (!string.IsNullOrWhiteSpace(configurado) && File.Exists(configurado))
            return configurado;

        string portatil = Path.Combine(Path.GetTempPath(), "opencode", "python-embed", "python.exe");
        if (File.Exists(portatil)) return portatil;

        return "python";
    }

    static string ComandoPowerShell()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");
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
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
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

            if (!proceso.WaitForExit(20 * 60 * 1000))
            {
                try { proceso.Kill(); } catch { }
                return (false, salida.ToString() + "\n[tiempo agotado: 20 minutos]");
            }

            proceso.WaitForExit();
            return (proceso.ExitCode == 0, salida.ToString());
        }
    }

    void Registrar(string linea)
    {
        string conHora = $"[{DateTime.Now:HH:mm:ss}] {linea}";
        bitacora.Add(conHora);
        while (bitacora.Count > 400) bitacora.RemoveAt(0);
        Debug.Log("[Lab16] " + linea);
    }

    async void Correr(string titulo, string archivo, string argumentos,
        string abrirDespues = null, bool esPatron = false)
    {
        if (corriendo) return;
        corriendo = true;
        bitacora.Clear();
        resumen = "Ejecutando " + titulo + "...";
        Registrar("=== " + titulo + " | " + entorno + " ===");
        Registrar("Comando: " + Path.GetFileName(archivo) + " " + argumentos);

        try
        {
            var (exito, salida) = await System.Threading.Tasks.Task.Run(
                () => EjecutarComando(archivo, argumentos));

            foreach (string linea in salida.Split('\n'))
                if (!string.IsNullOrWhiteSpace(linea)) Registrar(linea.TrimEnd());

            resumen = exito
                ? titulo + ": terminado. Revisá la bitácora y guardá el reporte."
                : titulo + ": terminó con error. Revisá las últimas líneas.";

            if (exito && !string.IsNullOrWhiteSpace(abrirDespues))
            {
                if (esPatron) AbrirUltimo(abrirDespues);
                else AbrirArchivo(abrirDespues);
            }
        }
        catch (Exception e)
        {
            resumen = "ERROR al lanzar " + titulo + ": " + e.Message;
            Registrar("ERROR: " + e.Message);
        }
        finally
        {
            corriendo = false;
        }
    }

    // ================================================================
    // Pasos
    // ================================================================

    void Paso1Logs()
    {
        string script = Path.Combine(RaizProyecto, "recursos", "scripts", "exportar-logs-lab16.ps1");
        Correr("Paso 1 · Exportar logs", ComandoPowerShell(),
            $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Ambiente {entorno}");
    }

    void Paso2Errores()
    {
        string script = Path.Combine(RaizProyecto, "recursos", "pruebas", "verificar_errores.py");
        Correr("Paso 2 · Verificar errores recurrentes", ComandoPython(),
            $"\"{script}\" --ambiente {entorno}");
    }

    void Paso3aSecretos()
    {
        string script = Path.Combine(RaizProyecto, "recursos", "pruebas", "auditar_secretos.py");
        Correr("Paso 3a · Auditoría de secretos", ComandoPython(), $"\"{script}\"");
    }

    void Paso3bParametros()
    {
        if (entorno == "production")
        {
            resumen = "Bloqueado: el Paso 3b crea jugadores y compras de prueba. Usá development.";
            return;
        }
        string script = Path.Combine(RaizProyecto, "recursos", "pruebas", "probar_parametros.py");
        Correr("Paso 3b · Validación de parámetros", ComandoPython(),
            $"\"{script}\" --ambiente {entorno}");
    }

    void Paso4Escrituras()
    {
        if (entorno == "production")
        {
            resumen = "Bloqueado: el Paso 4 escribe con un jugador de prueba. Usá development.";
            return;
        }
        string script = Path.Combine(RaizProyecto, "recursos", "pruebas", "auditar_escrituras.py");
        Correr("Paso 4 · Escrituras con el token del jugador", ComandoPython(),
            $"\"{script}\" --ambiente {entorno}");
    }

    void Paso5Roles()
    {
        string script = Path.Combine(RaizProyecto, "recursos", "pruebas", "generar_entregables.py");
        Correr("Paso 5 · Roles, permisos y rotación", ComandoPython(),
            $"\"{script}\" --que roles --equipo {equipo}", "roles-rotacion-*.md", true);
    }

    void Paso6Inventario()
    {
        string script = Path.Combine(RaizProyecto, "recursos", "scripts", "inventario-lab16.ps1");
        Correr("Paso 6 · Inventario del sistema desplegado", ComandoPowerShell(),
            $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"");
    }

    void Paso7Diagrama()
    {
        string script = Path.Combine(RaizProyecto, "recursos", "pruebas", "generar_entregables.py");
        string svg = Path.Combine(RaizProyecto, "recursos", "evidencias", "lab16",
            "diagrama-arquitectura-lab16.svg");
        Correr("Paso 7 · Diagrama actualizado", ComandoPython(),
            $"\"{script}\" --que diagrama --equipo {equipo}", svg);
    }

    void Paso8Reporte()
    {
        string script = Path.Combine(RaizProyecto, "recursos", "pruebas", "generar_entregables.py");
        Correr("Paso 8 · Reporte técnico final", ComandoPython(),
            $"\"{script}\" --que reporte --equipo {equipo}",
            $"Equipo_{equipo}_ReporteTecnicoFinal.pdf", true);
    }

    void Paso9Presentacion()
    {
        string script = Path.Combine(RaizProyecto, "recursos", "pruebas", "generar_entregables.py");
        string html = Path.Combine(RaizProyecto, "recursos", "evidencias", "lab16",
            "presentacion-lab16.html");
        Correr("Paso 9 · Presentación (HTML + PDF)", ComandoPython(),
            $"\"{script}\" --que presentacion --equipo {equipo}", html);
    }

    void Paso10Entrega()
    {
        string carpeta = Path.Combine(RaizProyecto, "recursos", "evidencias", "lab16");
        AbrirCarpeta(carpeta);
        resumen = "Entrega: subí a Canvas el PDF del reporte, el diagrama y la presentación.";
        Registrar("Paso 10 · Carpeta de entrega abierta: " + carpeta);
        Registrar("Checklist: reporte PDF, diagrama SVG/PNG, presentación PDF/HTML y capturas de Unity.");
    }

    // ================================================================
    // Abrir archivos y reporte
    // ================================================================

    static void AbrirArchivo(string ruta)
    {
        if (File.Exists(ruta)) Application.OpenURL("file:///" + ruta.Replace("\\", "/"));
    }

    static void AbrirUltimo(string patron)
    {
        try
        {
            string carpeta = Path.Combine(RaizProyecto, "recursos", "evidencias", "lab16");
            if (!Directory.Exists(carpeta)) return;
            var archivos = Directory.GetFiles(carpeta, patron);
            if (archivos.Length == 0) return;
            Array.Sort(archivos, (a, b) => File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a)));
            AbrirArchivo(archivos[0]);
        }
        catch { }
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
            string dir = Path.Combine(RaizProyecto, "recursos", "evidencias", "lab16");
            Directory.CreateDirectory(dir);
            string archivo = Path.Combine(dir, $"lab16-panel-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            File.WriteAllText(archivo, ReporteTexto(), new UTF8Encoding(false));
            resumen = "Reporte guardado en " + archivo;
            Registrar("Reporte guardado: " + archivo);
        }
        catch (Exception e)
        {
            resumen = "No se pudo guardar el reporte: " + e.Message;
        }
    }

    // ================================================================
    // Interfaz
    // ================================================================

    void OnGUI()
    {
        if (!mostrarPanel)
        {
            if (GUI.Button(new Rect(Screen.width - 210, 10, 200, 32), "Abrir Panel Lab 16"))
            {
                mostrarPanel = true;
                if (panelLab15 != null) panelLab15.enabled = false;
            }
            return;
        }

        GUILayout.BeginArea(new Rect(15, 15, 900, Screen.height - 30), GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.Label($"LAB 16 · AUDITORÍA DE SEGURIDAD Y ARQUITECTURA  ({entorno})");
        if (GUILayout.Button("Ocultar", GUILayout.Width(80))) mostrarPanel = false;
        GUILayout.EndHorizontal();

        GUILayout.Label("Escena \"pruebas de tareas\" · 1 logs · 2 errores · 3 secretos/parámetros · 4 escrituras · 5 roles · 6 inventario · 7 diagrama · 8 reporte · 9 presentación · 10 entrega");

        GUILayout.BeginHorizontal();
        GUILayout.Label("Entorno:", GUILayout.Width(60));
        entorno = GUILayout.TextField(entorno, GUILayout.Width(130));
        GUILayout.Label("Equipo:", GUILayout.Width(55));
        equipo = GUILayout.TextField(equipo, GUILayout.Width(45));
        if (entorno != "development" && entorno != "production")
            GUILayout.Label("Usá development o production.");
        else if (entorno == "production")
            GUILayout.Label("SOLO LECTURA: producción no se modifica.");
        else
            GUILayout.Label("Los pasos 3b y 4 crean jugadores de prueba.");
        GUILayout.EndHorizontal();

        GUI.enabled = !corriendo;

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Paso 1 · Exportar logs", GUILayout.Height(34))) Paso1Logs();
        if (GUILayout.Button("Paso 2 · Verificar errores recurrentes", GUILayout.Height(34))) Paso2Errores();
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Paso 3a · Auditoría de secretos", GUILayout.Height(34))) Paso3aSecretos();
        if (GUILayout.Button("Paso 3b · Validar parámetros", GUILayout.Height(34))) Paso3bParametros();
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Paso 4 · Escrituras con token de jugador", GUILayout.Height(34))) Paso4Escrituras();
        if (GUILayout.Button("Paso 5 · Roles y rotación", GUILayout.Height(34))) Paso5Roles();
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Paso 6 · Inventario desplegado", GUILayout.Height(34))) Paso6Inventario();
        if (GUILayout.Button("Paso 7 · Actualizar diagrama", GUILayout.Height(34))) Paso7Diagrama();
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Paso 8 · Generar reporte PDF", GUILayout.Height(34))) Paso8Reporte();
        if (GUILayout.Button("Paso 9 · Generar presentación", GUILayout.Height(34))) Paso9Presentacion();
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Paso 10 · Abrir carpeta de entrega", GUILayout.Height(34))) Paso10Entrega();
        if (GUILayout.Button("Abrir documento LAB16.md", GUILayout.Height(34)))
            AbrirArchivo(Path.Combine(RaizProyecto, "docs", "LAB16.md"));
        GUI.enabled = !corriendo && panelLab15 != null;
        if (GUILayout.Button("Ver panel Lab 15", GUILayout.Height(34)))
        {
            panelLab15.enabled = true;
            mostrarPanel = false;
        }
        GUI.enabled = !corriendo;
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
            AbrirCarpeta(Path.Combine(RaizProyecto, "recursos", "evidencias", "lab16"));
        if (GUILayout.Button("Abrir scripts", GUILayout.Width(110)))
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
