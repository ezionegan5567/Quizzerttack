using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UGS_ON
using QuizzerAttack.Partida;
using Unity.Services.Authentication;
#endif

public class HostServersManager : MonoBehaviour
{
    [Header("Textos del host (TextMeshPro)")]
    public TextMeshProUGUI textoNombreJugador;
    public TextMeshProUGUI textoNombreRival;
    public TextMeshProUGUI textoCodigoPartida;

    [Header("Opcional")]
    public TextMeshProUGUI textoEstado;
    public Button botonCrearServer;
    public Button botonRefrescar;
    public Button botonCancelarServer;
    public Button botonJugarPartida;

    [Header("Configuración")]
    public string faccion = "Random";
    public string perfil = "principal";
    public string entorno = "development";
    public string escenaBatalla = "campodebatallaonline";
    public bool crearAlIniciar = false;
    public bool entrarAlCombateAutomatico = true;

    string rivalResueltoId = "";

#if UGS_ON
    readonly PartidaOnlineService servicio = PartidaOnlineService.Instancia;
    bool sesionLista;
    bool ocupado;
    bool entrandoAlCombate;
    bool entrarPendiente;
    bool resolviendoNombreRival;
    float proximoSondeo;
    string nombreNube = "";
#endif

    public string NombreActual
    {
        get
        {
#if UGS_ON
            if (!string.IsNullOrWhiteSpace(nombreNube)) return nombreNube;
#endif
            return NombreDeSesion();
        }
    }

    void Awake()
    {
        LimpiarSala();
    }

    void OnEnable()
    {
#if UGS_ON
        servicio.VistaRecibida += AlRecibirVista;
        servicio.Fallo += AlFallar;
#endif
    }

    void OnDisable()
    {
#if UGS_ON
        servicio.VistaRecibida -= AlRecibirVista;
        servicio.Fallo -= AlFallar;
#endif
    }

    void Start()
    {
        if (botonCrearServer != null)
            botonCrearServer.onClick.AddListener(() => { _ = CrearServidorAsync(); });
        if (botonRefrescar != null)
            botonRefrescar.onClick.AddListener(() => { _ = RefrescarAsync(); });
        if (botonCancelarServer != null)
            botonCancelarServer.onClick.AddListener(() => { _ = CancelarAsync(); });
        if (botonJugarPartida != null)
            botonJugarPartida.onClick.AddListener(JugarPartida);

        AplicarNombre();
        MostrarCodigo();

#if UGS_ON
        if (ServiciosBootstrap.HaySesion) _ = CargarNombreDesdeNubeAsync();
        if (crearAlIniciar) _ = CrearServidorAsync();
#else
        Estado("UGS desactivado: no hay servidores online.");
#endif
    }

    void Update()
    {
#if UGS_ON
        if (!sesionLista || ocupado) return;

        if (servicio.NecesitaResuscribir) _ = servicio.SuscribirPushAsync();

        bool aviso = servicio.HayAvisoPush;
        if (!servicio.PartidaActiva && !aviso) return;
        if (Time.unscaledTime < proximoSondeo) return;

        if (servicio.CodigoActual.Length == 0)
        {
            _ = RefrescarAsync();
            return;
        }

        _ = SondearAsync();
#endif
    }

    public async System.Threading.Tasks.Task CrearServidorAsync()
    {
#if UGS_ON
        if (ocupado) return;
        ocupado = true;
        try
        {
            if (!await AsegurarSesionAsync()) return;

            Estado("Creando sala...");
            var vista = await servicio.CrearAsync(faccion);
            if (vista != null && !string.IsNullOrEmpty(vista.Codigo))
            {
                AplicarVista(vista);
                Estado("Sala creada. Comparte el código.");
            }
            else
            {
                MostrarCodigo();
                Estado("No se pudo crear la sala.");
            }
        }
        catch (Exception e)
        {
            Estado("ERROR al crear la sala: " + e.Message);
        }
        finally
        {
            ocupado = false;
            proximoSondeo = Time.unscaledTime + PartidaOnlineService.IntervaloSondeoSeg;
        }
#else
        await System.Threading.Tasks.Task.CompletedTask;
        Estado("UGS desactivado: no se puede crear la sala.");
#endif
    }

    public async System.Threading.Tasks.Task RefrescarAsync()
    {
#if UGS_ON
        if (ocupado) return;
        ocupado = true;
        try
        {
            if (!await AsegurarSesionAsync()) return;

            var vista = servicio.CodigoActual.Length > 0
                ? await servicio.ConsultarAsync()
                : await servicio.ReanudarActivaAsync();

            AplicarVista(vista);
        }
        catch (Exception e)
        {
            Estado("ERROR al refrescar: " + e.Message);
        }
        finally
        {
            ocupado = false;
            proximoSondeo = Time.unscaledTime + PartidaOnlineService.IntervaloSondeoSeg;
        }
#else
        await System.Threading.Tasks.Task.CompletedTask;
        Estado("UGS desactivado.");
#endif
    }

    public async System.Threading.Tasks.Task CancelarAsync()
    {
#if UGS_ON
        if (ocupado) return;
        ocupado = true;
        try
        {
            if (!await AsegurarSesionAsync()) return;

            if (servicio.Ultima != null && servicio.Ultima.Estado == EstadoPartidaValores.EsperandoRival)
                await servicio.CancelarBusquedaAsync();
            else if (servicio.CodigoActual.Length > 0)
                await servicio.AbandonarAsync();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[HostServers] No se pudo cancelar: " + e.Message);
        }
        finally
        {
            servicio.Olvidar();
            LimpiarSala();
            ocupado = false;
            proximoSondeo = Time.unscaledTime + PartidaOnlineService.IntervaloSondeoSeg;
        }
#else
        await System.Threading.Tasks.Task.CompletedTask;
        LimpiarSala();
#endif
    }

    public void JugarPartida()
    {
#if UGS_ON
        if (servicio.CodigoActual.Length == 0)
        {
            Estado("Crea o reanuda una sala antes de jugar.");
            return;
        }
#endif
        if (!Application.CanStreamedLevelBeLoaded(escenaBatalla))
        {
            Estado("La escena '" + escenaBatalla + "' no está en Build Settings.");
            return;
        }
        SelectorMazoBatalla.EntrarEnModoLocal = false;
        SceneManager.LoadScene(escenaBatalla);
    }

#if UGS_ON
    async System.Threading.Tasks.Task<bool> AsegurarSesionAsync()
    {
        if (sesionLista) return true;

        Estado("Preparando sesión...");
        try
        {
            await ServiciosBootstrap.InicializarAsync(entorno);

            if (!AuthenticationService.Instance.IsSignedIn)
                await UgsDefensa.IniciarAsync(string.IsNullOrWhiteSpace(perfil) ? "principal" : perfil);

            if (!await servicio.VerificarProtocoloAsync()) return false;

            await servicio.SuscribirPushAsync();
            sesionLista = true;
            await CargarNombreDesdeNubeAsync();
            AplicarNombre();
            Estado("Sesión online lista.");
            return true;
        }
        catch (Exception e)
        {
            Estado("ERROR de sesión: " + e.Message);
            return false;
        }
    }

    async System.Threading.Tasks.Task SondearAsync()
    {
        ocupado = true;
        proximoSondeo = Time.unscaledTime + PartidaOnlineService.IntervaloSondeoSeg;
        try
        {
            var vista = await servicio.ConsultarAsync();
            if (vista != null) AplicarVista(vista);
        }
        finally
        {
            proximoSondeo = Time.unscaledTime + PartidaOnlineService.IntervaloSondeoSeg;
            ocupado = false;
        }
    }

    async System.Threading.Tasks.Task CargarNombreDesdeNubeAsync()
    {
        try
        {
            string id = AuthenticationService.Instance.PlayerId;
            if (string.IsNullOrWhiteSpace(id)) return;

            var defensa = await UgsDefensa.LeerDefensaDeAsync(id);
            if (defensa == null || string.IsNullOrWhiteSpace(defensa.Nombre)) return;

            nombreNube = defensa.Nombre;
            AplicarNombre();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[HostServers] No se pudo leer tu nombre de Cloud Save: " + e.Message);
        }
    }

    async System.Threading.Tasks.Task ResolverNombreRivalAsync(string rivalId)
    {
        try
        {
            var defensa = await UgsDefensa.LeerDefensaDeAsync(rivalId);
            if (defensa == null || string.IsNullOrWhiteSpace(defensa.Nombre)) return;
            if (rivalId != rivalResueltoId) return;
            if (textoNombreRival != null) textoNombreRival.text = defensa.Nombre;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[HostServers] No se pudo leer el nombre del rival: " + e.Message);
        }
        finally
        {
            resolviendoNombreRival = false;
            if (entrarPendiente && rivalId == rivalResueltoId)
            {
                entrarPendiente = false;
                entrandoAlCombate = true;
                JugarPartida();
            }
        }
    }

    void AlRecibirVista(VistaPartidaDto vista)
    {
        if (vista == null || string.IsNullOrEmpty(vista.Codigo))
        {
            MostrarCodigo();
            return;
        }
        AplicarVista(vista);
    }

    void AlFallar(string texto)
    {
        Estado("ERROR: " + texto);
    }

    void AplicarVista(VistaPartidaDto vista)
    {
        if (vista == null || string.IsNullOrEmpty(vista.Codigo))
        {
            MostrarCodigo();
            return;
        }

        AplicarNombre();

        if (textoCodigoPartida != null) textoCodigoPartida.text = vista.Codigo;

        bool esperando = vista.Estado == EstadoPartidaValores.EsperandoRival
                       || string.IsNullOrEmpty(vista.RivalId);

        if (textoNombreRival != null)
            textoNombreRival.text = esperando ? "Esperando jugador..." : Corto(vista.RivalId);

        bool resolviendoRival = false;
        if (!esperando && vista.RivalId != rivalResueltoId)
        {
            rivalResueltoId = vista.RivalId;
            resolviendoRival = true;
            resolviendoNombreRival = true;
            _ = ResolverNombreRivalAsync(vista.RivalId);
        }

        if (botonJugarPartida != null)
            botonJugarPartida.interactable = !esperando;

        if (entrarAlCombateAutomatico && !entrandoAlCombate && !esperando
            && vista.Estado == EstadoPartidaValores.EnJuego)
        {
            if (resolviendoRival || resolviendoNombreRival)
            {
                entrarPendiente = true;
            }
            else
            {
                entrandoAlCombate = true;
                JugarPartida();
            }
        }
    }
#endif

    void AplicarNombre()
    {
        if (textoNombreJugador != null) textoNombreJugador.text = NombreActual;
    }

    void MostrarCodigo()
    {
#if UGS_ON
        if (textoCodigoPartida != null) textoCodigoPartida.text = servicio.CodigoActual;
#else
        if (textoCodigoPartida != null) textoCodigoPartida.text = "";
#endif
    }

    void LimpiarSala()
    {
        if (textoCodigoPartida != null) textoCodigoPartida.text = "";
        if (textoNombreRival != null) textoNombreRival.text = "Esperando jugador...";
        if (botonJugarPartida != null) botonJugarPartida.interactable = false;
        rivalResueltoId = "";
        AplicarNombre();
    }

    void Estado(string mensaje)
    {
        Debug.Log("[HostServers] " + mensaje);
        if (textoEstado != null) textoEstado.text = mensaje;
    }

    static string NombreDeSesion()
    {
#if UGS_ON
        if (ServiciosBootstrap.HaySesion)
        {
            string nombreSesion = AuthenticationService.Instance.PlayerName;
            if (!string.IsNullOrWhiteSpace(nombreSesion)) return nombreSesion;

            string usuario = ServiciosBootstrap.UsuarioActual;
            if (!string.IsNullOrWhiteSpace(usuario)) return usuario;

            string nombrePerfil = AuthenticationService.Instance.Profile;
            if (!string.IsNullOrWhiteSpace(nombrePerfil)) return nombrePerfil;

            string id = AuthenticationService.Instance.PlayerId;
            if (!string.IsNullOrWhiteSpace(id)) return "Jugador " + Corto(id);
        }
#endif
        return "Jugador";
    }

    static string Corto(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        return id.Length <= 8 ? id : id.Substring(0, 8);
    }
}
