using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DeckManager : MonoBehaviour
{
    public static DeckManager Instance;

    [Header("Slots del Mazo (Los 6 espacios blancos)")]
    [SerializeField] private Image[] deckSlots = new Image[6]; // Asigna los 6 "Carta Seleccionada" aquí

    [Header("Referencia al Carrusel")]
    [SerializeField] private Transform carruselContenedor; // Arrastra el objeto ContenedorCarrusel aquí

    // Mantiene el registro de qué carta está en cada slot
    private CardItem[] selectedCards = new CardItem[6];
    private TextMeshProUGUI aviso;
    private float avisoHasta;

    private void Awake()
    {
        Instance = this;
        PrepararCartasDelCarrusel();
    }

    private void Start()
    {
        // Limpiar slots al inicio y asignar clic a cada casilla superior
        for (int i = 0; i < deckSlots.Length; i++)
        {
            if (deckSlots[i] == null) continue;
            ClearSlotVisual(i);

            int slotIndex = i;
            Button slotBtn = deckSlots[i].GetComponent<Button>();
            if (slotBtn != null)
            {
                slotBtn.onClick.RemoveAllListeners();
                slotBtn.onClick.AddListener(() => RemoveCardFromDeck(slotIndex));
            }
        }

        ConectarBotones();
        CargarMazoGuardado();
    }

    void Update()
    {
        if (aviso != null && aviso.gameObject.activeSelf && Time.unscaledTime >= avisoHasta)
            aviso.gameObject.SetActive(false);
    }

    // Las cartas de la escena sólo tenían imagen y botón. Aquí se les asigna
    // su héroe (según el sprite) y su facción (según el nombre del objeto).
    void PrepararCartasDelCarrusel()
    {
        if (carruselContenedor == null) return;

        foreach (Transform child in carruselContenedor)
        {
            if (child == null) continue;

            CardItem item = child.GetComponent<CardItem>();
            if (item == null) item = child.gameObject.AddComponent<CardItem>();

            Image imagen = child.GetComponent<Image>();
            string sprite = (imagen != null && imagen.sprite != null) ? imagen.sprite.name : "";
            string heroe = HeroeDesdeSprite(sprite);
            string faccion = FaccionDesdeNombre(child.name);

            if (string.IsNullOrEmpty(heroe))
                heroe = child.name;

            item.Configurar(heroe, faccion);
        }
    }

    static string FaccionDesdeNombre(string nombreObjeto)
    {
        if (string.IsNullOrEmpty(nombreObjeto)) return "F1";
        string n = nombreObjeto.ToLowerInvariant();
        if (n.Contains("roja")) return "F1";
        if (n.Contains("azul")) return "F2";
        if (n.Contains("verde")) return "F3";
        if (n.Contains("dorada")) return "F4";
        return "F1";
    }

    // Los sprites de la escena se llaman como los archivos de "Dibujo y artes".
    static string HeroeDesdeSprite(string sprite)
    {
        if (string.IsNullOrEmpty(sprite)) return "";
        string n = sprite.ToLowerInvariant();

        // Casos especiales primero (para no confundir las dos hachas).
        if (n.Contains("hachadedosmanos")) return "Guerrero del hacha";
        if (n.Contains("2hachas")) return "Guerrero dos hachas";
        if (n.Contains("lanzaconescudo")) return "Lanza con escudo";

        if (n.Contains("bufe")) return "Bufeador";
        if (n.Contains("asesino")) return "Asesino";
        if (n.Contains("enano")) return "Enano";
        if (n.Contains("vampir")) return "Vampiro";
        if (n.Contains("mago")) return "Mago";
        if (n.Contains("cazador")) return "Cazador";
        if (n.Contains("lancero")) return "Lancero";
        if (n.Contains("nigrom")) return "Nigromante";
        if (n.Contains("alquim")) return "Alquimista";
        if (n.Contains("pistol")) return "Pistolero";
        if (n.Contains("escudero")) return "Escudero";
        if (n.Contains("lobo")) return "Hombre lobo";
        if (n.Contains("cura")) return "Curandero";
        if (n.Contains("arquer")) return "Arquero";
        if (n.Contains("muñec") || n.Contains("munec") || n.Contains("poseido")) return "Muneco poseido";
        if (n.Contains("espadach")) return "Espadachin";
        if (n.Contains("draco") || n.Contains("dragon")) return "Draconiano";
        return "";
    }

    void ConectarBotones()
    {
        ConectarBoton("Guardar Mazo Boton", GuardarMazo);
        ConectarBoton("Borrar Mazo Boton", BorrarMazo);
        ConectarBoton("Mazo Aleatorio Boton", FillRandomDeck);
    }

    static void ConectarBoton(string nombre, UnityEngine.Events.UnityAction accion)
    {
        GameObject go = GameObject.Find(nombre);
        if (go == null) return;

        Button boton = go.GetComponent<Button>();
        if (boton == null) return;

        boton.onClick.RemoveListener(accion);
        boton.onClick.AddListener(accion);
    }

    public bool TryAddCard(CardItem card)
    {
        if (card == null || deckSlots == null) return false;

        // Buscar el primer slot vacío
        for (int i = 0; i < deckSlots.Length; i++)
        {
            if (selectedCards[i] == null)
            {
                selectedCards[i] = card;

                // Mostrar la imagen de la carta en el espacio blanco
                Image cardImage = card.GetComponent<Image>();
                if (cardImage != null && deckSlots[i] != null)
                {
                    deckSlots[i].sprite = cardImage.sprite;
                    deckSlots[i].color = Color.white;
                }

                return true;
            }
        }

        MostrarAviso("¡El mazo ya está lleno (6/6)!");
        return false;
    }

    public void RemoveCardFromDeck(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= selectedCards.Length) return;
        if (selectedCards[slotIndex] != null)
        {
            // Reactivar la carta en el carrusel
            selectedCards[slotIndex].ReactivateCard();
            selectedCards[slotIndex] = null;

            // Limpiar la casilla blanca
            ClearSlotVisual(slotIndex);
        }
    }

    private void ClearSlotVisual(int index)
    {
        if (deckSlots == null || index < 0 || index >= deckSlots.Length || deckSlots[index] == null) return;
        deckSlots[index].sprite = null;
        deckSlots[index].color = new Color(1f, 1f, 1f, 0.3f); // Vuelve semi-transparente la casilla
    }

    public void ClearAllDeck()
    {
        // 1. Limpiar los 6 slots superiores del mazo
        for (int i = 0; i < deckSlots.Length; i++)
        {
            selectedCards[i] = null;
            ClearSlotVisual(i);
        }

        // 2. Reactivar TODAS las cartas dentro del carrusel de abajo
        if (carruselContenedor != null)
        {
            foreach (Transform child in carruselContenedor)
            {
                CardItem item = child.GetComponent<CardItem>();
                if (item != null)
                {
                    item.ReactivateCard(); // Devuelve la interactividad y el color original
                }
            }
        }
    }

    // --- BOTÓN GUARDAR MAZO ---
    public void GuardarMazo()
    {
        List<string> heroes = new List<string>();
        for (int i = 0; i < selectedCards.Length; i++)
        {
            CardItem card = selectedCards[i];
            if (card == null) continue;
            if (string.IsNullOrWhiteSpace(card.nombreHeroe)) continue;
            if (!heroes.Contains(card.nombreHeroe)) heroes.Add(card.nombreHeroe);
        }

        if (heroes.Count == 0)
        {
            MostrarAviso("Elige al menos una carta antes de guardar.");
            return;
        }

        MazosGuardados.Guardar(heroes.ToArray());
        string aviso = heroes.Count > 5
            ? $"Mazo guardado ({heroes.Count} cartas). En batalla se usan las 5 primeras."
            : $"Mazo guardado ({heroes.Count} cartas).";
        MostrarAviso(aviso);
        Debug.Log("[Mazo] Guardado: " + string.Join(", ", heroes.ToArray()));
    }

    // --- BOTÓN BORRAR MAZO ---
    public void BorrarMazo()
    {
        ClearAllDeck();
        MazosGuardados.Borrar();
        MostrarAviso("Mazo borrado. Puedes armar otro.");
        Debug.Log("[Mazo] Borrado.");
    }

    // --- FUNCIÓN PARA EL BOTÓN MAZO ALEATORIO ---
    public void FillRandomDeck()
    {
        // 1. Limpia cualquier carta que estuviera en el mazo
        ClearAllDeck();

        if (carruselContenedor == null)
        {
            Debug.LogWarning("No asignaste el ContenedorCarrusel en el DeckManager");
            return;
        }

        // 2. Obtiene todas las cartas disponibles dentro del carrusel
        List<CardItem> availableCards = new List<CardItem>();
        foreach (Transform child in carruselContenedor)
        {
            CardItem item = child.GetComponent<CardItem>();
            if (item != null)
            {
                availableCards.Add(item);
            }
        }

        if (availableCards.Count == 0) return;

        // 3. Mezcla la lista de cartas aleatoriamente (Algoritmo Fisher-Yates)
        for (int i = 0; i < availableCards.Count; i++)
        {
            CardItem temp = availableCards[i];
            int randomIndex = Random.Range(i, availableCards.Count);
            availableCards[i] = availableCards[randomIndex];
            availableCards[randomIndex] = temp;
        }

        // 4. Agrega hasta 6 cartas al mazo superior
        int cardsToPick = Mathf.Min(6, availableCards.Count);
        for (int i = 0; i < cardsToPick; i++)
        {
            CardItem card = availableCards[i];
            bool added = TryAddCard(card);

            if (added)
            {
                card.MarcarSeleccionada(true);
            }
        }

        MostrarAviso("Mazo aleatorio listo. Pulsa Guardar Mazo.");
    }

    void CargarMazoGuardado()
    {
        string[] heroes = MazosGuardados.Cargar();
        if (heroes.Length == 0) return;

        foreach (string heroe in heroes)
        {
            CardItem card = BuscarCarta(heroe);
            if (card == null) continue;
            if (TryAddCard(card)) card.MarcarSeleccionada(true);
        }
    }

    CardItem BuscarCarta(string heroe)
    {
        if (carruselContenedor == null || string.IsNullOrWhiteSpace(heroe)) return null;

        foreach (Transform child in carruselContenedor)
        {
            CardItem item = child.GetComponent<CardItem>();
            if (item == null) continue;
            if (string.Equals(item.nombreHeroe, heroe.Trim(), System.StringComparison.OrdinalIgnoreCase))
                return item;
        }
        return null;
    }

    void MostrarAviso(string texto)
    {
        if (aviso == null) CrearAviso();
        if (aviso == null)
        {
            Debug.Log("[Mazo] " + texto);
            return;
        }

        aviso.text = texto;
        aviso.gameObject.SetActive(true);
        avisoHasta = Time.unscaledTime + 2.5f;
        Debug.Log("[Mazo] " + texto);
    }

    void CrearAviso()
    {
        GameObject canvasGo = new GameObject("AvisoMazoCanvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        canvasGo.AddComponent<CanvasScaler>();

        GameObject textoGo = new GameObject("AvisoMazo");
        textoGo.transform.SetParent(canvasGo.transform, false);
        RectTransform rt = textoGo.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 40f);
        rt.sizeDelta = new Vector2(900f, 70f);

        aviso = textoGo.AddComponent<TextMeshProUGUI>();
        aviso.fontSize = 30;
        aviso.alignment = TextAlignmentOptions.Center;
        aviso.color = new Color(1f, 0.92f, 0.35f, 1f);
        aviso.raycastTarget = false;
        if (aviso.font == null)
        {
            aviso.font = TMP_Settings.defaultFontAsset;
            if (aviso.font == null)
            {
                TMP_FontAsset[] fuentes = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                if (fuentes != null && fuentes.Length > 0) aviso.font = fuentes[0];
            }
        }
    }
}
