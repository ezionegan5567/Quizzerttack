using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Pantalla inicial del "campo de batalla".
// En local muestra los mazos disponibles: el mazo guardado del jugador y los mazos de cada facción.
// Al elegir uno, carga esas cartas en la mano del Player 1 y empieza la partida.
// Con UGS activo añade "Jugar contra un jugador online": deja el modo local y abre el PvP real.
public class SelectorMazoBatalla : MonoBehaviour
{
    // Lo activa el botón "Jugar" del menú. El botón "Jugar Online" lo desactiva.
    public static bool EntrarEnModoLocal = true;

    const string NombreEscenaOffline = "campodebatallaofline";
    const string NombreEscenaOnline = "campodebatallaonline";

    class OpcionMazo
    {
        public string titulo;
        public string detalle;
        public string[] nombres;
        public string faccion;
        public bool online;
    }

    GameObject panel;
    GameObject canvasRaiz;
    bool elegido;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstalarSiEsLocal()
    {
        if (SceneManager.GetActiveScene().name != NombreEscenaOffline) return;
        EntrarEnModoLocal = true;
        if (Object.FindFirstObjectByType<GestorTurnos>() == null) return;
        if (Object.FindFirstObjectByType<SelectorMazoBatalla>() != null) return;

        // La moneda debe esperar a que el jugador elija su mazo.
        MonedaInicial.EsperarSeleccionDeMazo = true;
        new GameObject("SelectorMazoBatalla").AddComponent<SelectorMazoBatalla>();
    }

    void Start()
    {
        if (!EntrarEnModoLocal)
        {
            Destroy(gameObject);
            return;
        }

        GestorTurnos gestor = FindFirstObjectByType<GestorTurnos>();
        if (gestor == null)
        {
            Destroy(gameObject);
            return;
        }

        // Pausar el flujo local mientras se elige el mazo.
        MonedaInicial moneda = FindFirstObjectByType<MonedaInicial>();
        if (moneda != null)
        {
            moneda.StopAllCoroutines();
            moneda.gestor = gestor;
            if (moneda.textoMoneda != null) moneda.textoMoneda.gameObject.SetActive(false);
            if (moneda.monedaVisual != null) moneda.monedaVisual.gameObject.SetActive(false);
        }

        Temporizador temporizador = FindFirstObjectByType<Temporizador>();
        if (temporizador != null) temporizador.PausarTemporizador();

        gestor.enabled = false;

        ConstruirInterfaz(gestor, moneda);
    }

    void ConstruirInterfaz(GestorTurnos gestor, MonedaInicial moneda)
    {
        GameObject canvasGo = new GameObject("SelectorMazoCanvas");
        canvasRaiz = canvasGo;
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // Fondo oscuro de pantalla completa.
        GameObject fondoGo = new GameObject("Fondo");
        fondoGo.transform.SetParent(canvasGo.transform, false);
        RectTransform fondoRt = fondoGo.AddComponent<RectTransform>();
        fondoRt.anchorMin = Vector2.zero;
        fondoRt.anchorMax = Vector2.one;
        fondoRt.offsetMin = Vector2.zero;
        fondoRt.offsetMax = Vector2.zero;
        Image fondo = fondoGo.AddComponent<Image>();
        fondo.color = new Color(0.03f, 0.04f, 0.09f, 0.97f);

        // Tarjeta central.
        panel = new GameObject("Panel");
        panel.transform.SetParent(canvasGo.transform, false);
        RectTransform panelRt = panel.AddComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = new Vector2(940f, 820f);
        panelRt.anchoredPosition = Vector2.zero;
        Image panelImg = panel.AddComponent<Image>();
        panelImg.color = new Color(0.08f, 0.10f, 0.18f, 0.98f);

        CrearTexto(panel.transform, "CAMPO DE BATALLA", 42, new Color(1f, 0.85f, 0.30f),
            TextAlignmentOptions.Center, new Vector2(0f, 360f), new Vector2(880f, 60f));
        CrearTexto(panel.transform, "Elige tu mazo para jugar contra la IA o busca un rival online.", 22,
            new Color(0.78f, 0.82f, 0.92f), TextAlignmentOptions.Center,
            new Vector2(0f, 310f), new Vector2(880f, 40f));

        List<OpcionMazo> opciones = ConstruirOpciones();
        float y = 235f;
        foreach (OpcionMazo opcion in opciones)
        {
            OpcionMazo elegida = opcion;
            CrearBoton(panel.transform, elegida, new Vector2(0f, y),
                () => Elegir(elegida, gestor, moneda));
            y -= 84f;
        }

        CrearTexto(panel.transform, "También puedes cambiar tu mazo en el menú Editar Mazo.", 18,
            new Color(0.55f, 0.60f, 0.72f), TextAlignmentOptions.Center,
            new Vector2(0f, -372f), new Vector2(880f, 40f));
    }

    List<OpcionMazo> ConstruirOpciones()
    {
        List<OpcionMazo> lista = new List<OpcionMazo>();

#if UGS_ON
        // PvP real: deja este modo local y busca un rival conectado.
        lista.Add(new OpcionMazo
        {
            titulo = "Jugar contra un jugador online",
            detalle = "PvP real. La facción la asigna el servidor.",
            nombres = null,
            faccion = null,
            online = true
        });
#endif

        string[] guardado = MazosGuardados.Cargar();
        if (guardado.Length > 0)
        {
            string faccion = MazoFaccion.FaccionDeHeroe(guardado[0]);
            if (string.IsNullOrEmpty(faccion)) faccion = "F1";
            lista.Add(new OpcionMazo
            {
                titulo = "Mi mazo guardado",
                detalle = Resumen(guardado) + (guardado.Length > 5 ? "  (se usan las 5 primeras)" : ""),
                nombres = guardado,
                faccion = faccion
            });
        }

        string[] facciones = { "F1", "F2", "F3", "F4" };
        foreach (string f in facciones)
        {
            string[] nombres = MazoFaccion.NombresDeFaccion(f);
            lista.Add(new OpcionMazo
            {
                titulo = MazoFaccion.NombreVisibleFaccion(f),
                detalle = Resumen(nombres),
                nombres = nombres,
                faccion = f
            });
        }

        lista.Add(new OpcionMazo
        {
            titulo = "Mazo aleatorio",
            detalle = "El sistema elige una facción al azar.",
            nombres = null,
            faccion = null
        });

        return lista;
    }

    static string Resumen(string[] nombres)
    {
        if (nombres == null || nombres.Length == 0) return "Sin cartas.";
        List<string> usados = new List<string>();
        foreach (string n in nombres)
        {
            if (string.IsNullOrWhiteSpace(n)) continue;
            usados.Add(n.Trim());
            if (usados.Count >= 5) break;
        }
        string texto = string.Join(", ", usados.ToArray());
        if (nombres.Length > 5) texto += "…";
        return texto;
    }

    void Elegir(OpcionMazo opcion, GestorTurnos gestor, MonedaInicial moneda)
    {
        if (elegido) return;
        elegido = true;

#if UGS_ON
        if (opcion.online)
        {
            EntrarEnOnline();
            return;
        }
#endif

        MazoFaccion mazo = FindFirstObjectByType<MazoFaccion>();
        if (mazo == null)
        {
            Debug.LogError("[Mazo] La escena no tiene el componente MazoFaccion.");
            elegido = false;
            return;
        }

        string faccionMano = opcion.faccion;
        string[] nombres = opcion.nombres;

        if (nombres == null)
        {
            string[] facciones = { "F1", "F2", "F3", "F4" };
            faccionMano = facciones[Random.Range(0, facciones.Length)];
            nombres = MazoFaccion.NombresDeFaccion(faccionMano);
        }

        if (nombres == null || nombres.Length == 0)
        {
            faccionMano = string.IsNullOrEmpty(faccionMano) ? "F1" : faccionMano;
            nombres = MazoFaccion.NombresDeFaccion(faccionMano);
        }

        if (nombres == null || nombres.Length == 0)
        {
            faccionMano = "F1";
            nombres = MazoFaccion.NombresDeFaccion("F1");
        }

        if (string.IsNullOrEmpty(faccionMano))
            faccionMano = MazoFaccion.FaccionDeHeroe(nombres[0]);
        if (string.IsNullOrEmpty(faccionMano))
            faccionMano = "F1";

        // El rival usa otra facción distinta cuando se puede.
        string[] todas = { "F1", "F2", "F3", "F4" };
        string faccionRival = todas[Random.Range(0, todas.Length)];
        if (faccionRival == faccionMano)
            faccionRival = (faccionMano == "F1") ? "F2" : "F1";

        if (!mazo.PrepararMazoLocal(nombres, faccionMano, faccionRival))
        {
            Debug.LogError("[Mazo] No se pudo preparar el mazo elegido.");
            elegido = false;
            return;
        }

        gestor.faccionP1 = faccionMano;
        gestor.faccionP2 = faccionRival;
        gestor.enabled = true;

        if (panel != null) panel.SetActive(false);
        if (canvasRaiz != null) Destroy(canvasRaiz);

        if (moneda != null)
        {
            moneda.enabled = true;
            moneda.ReiniciarTirada();
        }
        else
        {
            gestor.IniciarJuego(Random.Range(1, 3));
        }

        Destroy(gameObject, 0.2f);
    }

#if UGS_ON
    // Carga la escena online en modo PvP: la sala online toma el control y busca rival real.
    void EntrarEnOnline()
    {
        EntrarEnModoLocal = false;
        QuizzerAttack.Partida.PanelPartidaOnline.PrepararEntradaOnlineDesdeBatalla();
        SceneManager.LoadScene(NombreEscenaOnline);
    }
#endif

    // ---------- Utilidades de interfaz ----------

    static TextMeshProUGUI CrearTexto(Transform padre, string texto, float tamano, Color color,
        TextAlignmentOptions alineacion, Vector2 posicion, Vector2 tamanoRect)
    {
        GameObject go = new GameObject("Texto");
        go.transform.SetParent(padre, false);

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = posicion;
        rt.sizeDelta = tamanoRect;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = texto;
        tmp.fontSize = tamano;
        tmp.color = color;
        tmp.alignment = alineacion;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        if (tmp.font == null)
        {
            tmp.font = TMP_Settings.defaultFontAsset;
            if (tmp.font == null)
            {
                TMP_FontAsset[] fuentes = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                if (fuentes != null && fuentes.Length > 0) tmp.font = fuentes[0];
            }
        }
        return tmp;
    }

    static void CrearBoton(Transform padre, OpcionMazo opcion, Vector2 posicion, System.Action accion)
    {
        GameObject go = new GameObject("BotonMazo");
        go.transform.SetParent(padre, false);

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = posicion;
        rt.sizeDelta = new Vector2(840f, 78f);

        Image img = go.AddComponent<Image>();
        img.color = new Color(0.13f, 0.17f, 0.28f, 1f);

        Button boton = go.AddComponent<Button>();
        boton.targetGraphic = img;
        ColorBlock colores = boton.colors;
        colores.normalColor = Color.white;
        colores.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colores.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        boton.colors = colores;
        boton.onClick.AddListener(() => accion());

        CrearTexto(go.transform, opcion.titulo, 26, Color.white, TextAlignmentOptions.Left,
            new Vector2(0f, 15f), new Vector2(800f, 30f));
        CrearTexto(go.transform, opcion.detalle, 17, new Color(0.62f, 0.68f, 0.80f),
            TextAlignmentOptions.Left, new Vector2(0f, -15f), new Vector2(800f, 28f));
    }
}
