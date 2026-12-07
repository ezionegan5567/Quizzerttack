using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
#if UGS_ON
using QuizzerAttack.Partida;
#endif

/// <summary>
/// Botón "Regresar al menú" para las escenas de batalla (offline y online).
/// Se puede añadir a cualquier GameObject de campodebatallaofline o campodebatallaonline.
/// Limpia la partida antes de volver: si es online, abandona la partida activa.
/// </summary>
public class RegresarMenuBatalla : MonoBehaviour
{
    [Header("Referencia al botón")]
    public Button btnRegresarMenu;

    [Header("Escena de destino")]
    public string escenaMenu = "OpeningMainScene";

    void Awake()
    {
        if (btnRegresarMenu != null)
            btnRegresarMenu.onClick.AddListener(RegresarAlMenu);
    }

    void OnDestroy()
    {
        if (btnRegresarMenu != null)
            btnRegresarMenu.onClick.RemoveListener(RegresarAlMenu);
    }

    async void RegresarAlMenu()
    {
#if UGS_ON
        // Si hay una partida online activa, abandonarla antes de salir
        var servicio = PartidaOnlineService.Instancia;
        if (servicio.PartidaActiva || servicio.CodigoActual.Length > 0)
        {
            try
            {
                await servicio.AbandonarAsync();
            }
            catch { }
            servicio.Olvidar();
        }
#endif

        // Detener gestor de turnos y temporizador locales si existen
        var gestor = Object.FindFirstObjectByType<GestorTurnos>();
        if (gestor != null)
        {
            gestor.StopAllCoroutines();
            gestor.enabled = false;
        }

        var temporizador = Object.FindFirstObjectByType<Temporizador>();
        if (temporizador != null)
        {
            temporizador.StopAllCoroutines();
            temporizador.enabled = false;
        }

        var moneda = Object.FindFirstObjectByType<MonedaInicial>();
        if (moneda != null)
        {
            moneda.StopAllCoroutines();
            moneda.enabled = false;
        }

        SceneManager.LoadScene(escenaMenu);
    }
}
