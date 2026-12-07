using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
#if UGS_ON
using QuizzerAttack.Partida;
#endif


public class ScenesManager : MonoBehaviour
{
    /*public void MainPage()
    {
        SceneManager.LoadScene("OpeningMainScene");
    }

    public void MenuScene()
    {
        SceneManager.LoadScene("SelectScene");
    }

    public void SelectorScene()
    {
        SceneManager.LoadScene("SelectorScene");
    }

    public void Map1()
    {
        SceneManager.LoadScene("TestCinematic");
    }

    public void ModeScene()
    {
        SceneManager.LoadScene("ModeSelector");
    }

    public void CreditsScene()
    {
        SceneManager.LoadScene("CreditsScene");
    }

    public void Winning()
    {
        SceneManager.LoadScene("WinnerScene");
    }

    public void Quitgame()
    {
        Application.Quit();
    }*/

    [Header("Configuración de Transición")]
    [SerializeField] private Image fadeImage;
    [SerializeField] private float duration = 2f;

    private void Start()
    {
        if (fadeImage != null)
        {
            Color c = fadeImage.color;
            c.a = 0f;
            fadeImage.color = c;
            fadeImage.gameObject.SetActive(false);
        }
    }

    public void MainPage() => StartTransition("OpeningMainScene");
    public void SelectorScene() => StartTransition("SelectorScene");

    // Botón "Jugar": partida offline contra IA en campodebatallaofline.
    public void Map1()
    {
        SelectorMazoBatalla.EntrarEnModoLocal = true;
        StartTransition("campodebatallaofline");
    }

    // Botón "Editar Mazo": editor/selección de mazo.
    public void MazoScene() => StartTransition("SeleccionaMazo");

    // Botón "Jugar Online": va al lobby selector de servidores.
    // Desde el lobby se entra a campodebatallaonline SOLO si hay un jugador en el servidor.
    public void JugarOnline()
    {
        SelectorMazoBatalla.EntrarEnModoLocal = false;
#if UGS_ON
        // Si aún no hay identidad, abrir primero el acceso a cuenta.
        if (!ServiciosBootstrap.HaySesion)
        {
            StartTransition("Lab01-Autenticacion");
            return;
        }

        const string escenaLobby = "LobbyServidores";
        if (!Application.CanStreamedLevelBeLoaded(escenaLobby))
        {
            Debug.LogError("La escena 'LobbyServidores' no está habilitada en Build Settings.");
            return;
        }

        PanelPartidaOnline.PrepararEntradaDesdeMenu();
        StartTransition(escenaLobby);
#else
        SelectorMazoBatalla.EntrarEnModoLocal = true;
        StartTransition("campodebatallaofline");
#endif
    }
    public void OptionsScene() => StartTransition("EscenaOpciones");
    public void Winning() => StartTransition("WinnerScene");

    public void Lobby() => StartTransition("Lobby");

    public void Quitgame()
    {
        StartCoroutine(QuitRoutine());
    }

    private void StartTransition(string sceneName)
    {
        StartCoroutine(FadeAndLoadRoutine(sceneName));
    }

    private IEnumerator FadeAndLoadRoutine(string sceneName)
    {
        if (fadeImage != null)
        {
            fadeImage.gameObject.SetActive(true);
            float timer = 0f;
            Color originalColor = fadeImage.color;

            while (timer < duration)
            {
                timer += Time.deltaTime;
                float progress = timer / duration;

                originalColor.a = Mathf.Lerp(0f, 1f, progress);
                fadeImage.color = originalColor;

                yield return null;
            }
        }
        else
        {
            yield return new WaitForSeconds(duration);
        }

        SceneManager.LoadScene(sceneName);
    }

    private IEnumerator QuitRoutine()
    {
        if (fadeImage != null)
        {
            fadeImage.gameObject.SetActive(true);
            float timer = 0f;
            Color originalColor = fadeImage.color;

            while (timer < duration)
            {
                timer += Time.deltaTime;
                originalColor.a = Mathf.Lerp(0f, 1f, timer / duration);
                fadeImage.color = originalColor;
                yield return null;
            }
        }
        else
        {
            yield return new WaitForSeconds(duration);
        }

        Application.Quit();
    }
}
