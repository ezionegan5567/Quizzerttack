using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class CardItem : MonoBehaviour
{
    [Header("Identidad de la carta")]
    public string nombreHeroe = "";
    public string faccion = "";

    private Button button;
    private Image cardImage;
    private Color colorOriginal = Color.white;

    private void Awake()
    {
        button = GetComponent<Button>();
        cardImage = GetComponent<Image>();
    }

    private void Start()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(OnCardClicked);
            button.onClick.AddListener(OnCardClicked);
        }
    }

    public void Configurar(string heroe, string faccionCarta)
    {
        nombreHeroe = heroe;
        faccion = faccionCarta;
    }

    public void OnCardClicked()
    {
        if (DeckManager.Instance == null) return;

        // Intentar agregar al mazo superior
        bool added = DeckManager.Instance.TryAddCard(this);

        if (added)
        {
            // Efecto estilo PvZ: la carta se deshabilita/apaga en la lista de abajo
            MarcarSeleccionada(true);
        }
    }

    // Se llama cuando haces clic en la carta dentro del mazo para devolverla
    public void ReactivateCard()
    {
        MarcarSeleccionada(false);
    }

    public void MarcarSeleccionada(bool seleccionada)
    {
        if (button == null) button = GetComponent<Button>();
        if (cardImage == null)
        {
            cardImage = GetComponent<Image>();
            if (cardImage != null) colorOriginal = cardImage.color;
        }

        if (button != null) button.interactable = !seleccionada;
        if (cardImage != null)
        {
            cardImage.color = seleccionada
                ? new Color(0.4f, 0.4f, 0.4f, 0.5f)
                : colorOriginal;
        }
    }
}
