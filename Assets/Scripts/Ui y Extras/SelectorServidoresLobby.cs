using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
#if UGS_ON
using QuizzerAttack.Partida;
#endif

public class SelectorServidoresLobby : MonoBehaviour
{
    [Header("Referencias UI")]
    public Button btnEntrarArena;
    public Button btnRegresar;
    public Text txtEstado;
    public Text txtCodigoPartida;
    public GameObject panelNoHayJugadores;
    public GameObject panelHayJugadores;

    [Header("Configuración")]
    public string escenaArena = "campodebatallaonline";
    public string escenaMenu = "OpeningMainScene";

    private PartidaOnlineService servicio;
    private bool consultando = false;

#if UGS_ON
    void Awake()
    {
        servicio = PartidaOnlineService.Instancia;
        servicio.VistaRecibida += AlVistaRecibida;
        servicio.Fallo += AlFallo;
    }

    void OnDestroy()
    {
        if (servicio != null)
        {
            servicio.VistaRecibida -= AlVistaRecibida;
            servicio.Fallo -= AlFallo;
        }
    }

    void Start()
    {
        if (btnEntrarArena != null) btnEntrarArena.interactable = false;
        if (btnRegresar != null)
            btnRegresar.onClick.AddListener(Regresar);
        if (btnEntrarArena != null)
            btnEntrarArena.onClick.AddListener(EntrarArena);

        ConsultarServidor();
    }

    async void ConsultarServidor()
    {
        if (consultando) return;
        consultando = true;

        try
        {
            // Preguntar al servidor si hay una partida activa (GetActiveMatch)
            var vista = await servicio.ReanudarActivaAsync();

            if (vista != null && vista.Codigo.Length > 0 && vista.Estado != EstadoPartidaValores.Terminada)
            {
                // Hay un jugador/partida en el servidor
                MostrarHayJugadores(vista);
            }
            else
            {
                // No hay nadie esperando
                MostrarNoHayJugadores();
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Lobby] Error consultando servidor: " + e.Message);
            MostrarNoHayJugadores();
        }
        finally
        {
            consultando = false;
        }
    }

    void MostrarHayJugadores(VistaPartidaDto vista)
    {
        if (panelHayJugadores != null) panelHayJugadores.SetActive(true);
        if (panelNoHayJugadores != null) panelNoHayJugadores.SetActive(false);
        if (txtEstado != null) txtEstado.text = "Jugador encontrado en el servidor";
        if (txtCodigoPartida != null) txtCodigoPartida.text = "Código: " + vista.Codigo;
        if (btnEntrarArena != null) btnEntrarArena.interactable = true;

        Debug.Log("[Lobby] Partida activa: " + vista.Codigo + " Estado: " + vista.Estado);
    }

    void MostrarNoHayJugadores()
    {
        if (panelHayJugadores != null) panelHayJugadores.SetActive(false);
        if (panelNoHayJugadores != null) panelNoHayJugadores.SetActive(true);
        if (txtEstado != null) txtEstado.text = "No hay jugadores en el servidor";
        if (txtCodigoPartida != null) txtCodigoPartida.text = "";
        if (btnEntrarArena != null) btnEntrarArena.interactable = false;

        Debug.Log("[Lobby] No hay partidas activas en el servidor");
    }

    void EntrarArena()
    {
        if (servicio.CodigoActual.Length > 0)
        {
            SceneManager.LoadScene(escenaArena);
        }
    }

    void Regresar()
    {
        servicio.Olvidar();
        SceneManager.LoadScene(escenaMenu);
    }

    void AlVistaRecibida(VistaPartidaDto vista)
    {
        if (vista != null && vista.Codigo.Length > 0 && vista.Estado != EstadoPartidaValores.Terminada)
            MostrarHayJugadores(vista);
        else
            MostrarNoHayJugadores();
    }

    void AlFallo(string texto)
    {
        Debug.LogWarning("[Lobby] Fallo: " + texto);
        MostrarNoHayJugadores();
    }
#else
    void Start()
    {
        if (txtEstado != null) txtEstado.text = "UGS desactivado";
        if (btnEntrarArena != null) btnEntrarArena.interactable = false;
        if (btnRegresar != null)
            btnRegresar.onClick.AddListener(() => SceneManager.LoadScene(escenaMenu));
    }
#endif
}
