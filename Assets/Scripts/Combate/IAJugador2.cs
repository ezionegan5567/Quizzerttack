using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controla automáticamente al Jugador 2 (IA) en el modo offline ("campodebatallaofline")
/// tanto en la fase de colocación de cartas como en la selección de habilidades.
/// </summary>
public class IAJugador2 : MonoBehaviour
{
    [Header("Tiempos de la IA (segundos)")]
    public float esperaInicialTurno = 0.7f;
    public float esperaEntreAcciones = 0.6f;
    public float esperaAntesDePasar = 0.5f;

    [Header("Probabilidad de acertar el quiz de la IA")]
    [Range(0f, 1f)] public float probabilidadAciertoQuiz = 0.70f;

    GestorTurnos gestor;
    Coroutine rutinaActiva;

    void Awake()
    {
        gestor = GetComponent<GestorTurnos>();
        if (gestor == null) gestor = FindFirstObjectByType<GestorTurnos>();
    }

    public void NotificarTurno()
    {
        if (gestor == null) gestor = GetComponent<GestorTurnos>();
        if (gestor == null || !gestor.EsTurnoIA()) return;

        Detener();
        rutinaActiva = StartCoroutine(EjecutarTurnoIA(gestor.fase));
    }

    public void Detener()
    {
        if (rutinaActiva != null)
        {
            StopCoroutine(rutinaActiva);
            rutinaActiva = null;
        }
    }

    IEnumerator EjecutarTurnoIA(int faseEsperada)
    {
        yield return new WaitForSeconds(esperaInicialTurno);

        if (!SigueSiendoTurnoIA(faseEsperada)) yield break;

        if (faseEsperada == 1 || faseEsperada == 2)
        {
            yield return StartCoroutine(ColocarCartasIA(faseEsperada));
        }
        else if (faseEsperada == 3 || faseEsperada == 4)
        {
            yield return StartCoroutine(ElegirHabilidadesIA(faseEsperada));
        }

        yield return new WaitForSeconds(esperaAntesDePasar);

        if (SigueSiendoTurnoIA(faseEsperada))
        {
            rutinaActiva = null;
            gestor.PasarTurno();
        }
        else
        {
            rutinaActiva = null;
        }
    }

    bool SigueSiendoTurnoIA(int faseEsperada)
    {
        return gestor != null && gestor.enabled && gestor.EsTurnoIA() && gestor.fase == faseEsperada;
    }

    IEnumerator ColocarCartasIA(int faseEsperada)
    {
        List<CartaSeleccion> mano = ObtenerManoDisponibleP2();
        Barajar(mano);

        foreach (CartaSeleccion carta in mano)
        {
            if (!SigueSiendoTurnoIA(faseEsperada)) yield break;
            if (carta == null || carta.EstaUsada() || !carta.gameObject.activeInHierarchy) continue;

            if (carta.ColocarPorIA())
            {
                yield return new WaitForSeconds(esperaEntreAcciones);
            }
            else
            {
                // No quedan casillas libres en el campo del Jugador 2.
                break;
            }
        }
    }

    IEnumerator ElegirHabilidadesIA(int faseEsperada)
    {
        List<Peleador> peleadores = ObtenerPeleadoresP2();
        bool hayAliadoHerido = AlgunAliadoHerido(peleadores);

        foreach (Peleador p in peleadores)
        {
            if (!SigueSiendoTurnoIA(faseEsperada)) yield break;
            if (p == null || !p.EstaVivo() || p.HabilidadLista() || !p.PuedePelear()) continue;

            int idx = p.ElegirMejorHabilidadIA(hayAliadoHerido);
            bool aciertaQuiz = Random.value < probabilidadAciertoQuiz;
            float mult = aciertaQuiz ? (1f + p.porcentajeAcierto) : (1f - p.porcentajeFallo);

            p.PrepararPorIA(idx, mult);
            yield return new WaitForSeconds(esperaEntreAcciones);
        }
    }

    static List<CartaSeleccion> ObtenerManoDisponibleP2()
    {
        List<CartaSeleccion> lista = new List<CartaSeleccion>();
        CartaSeleccion[] todas = FindObjectsByType<CartaSeleccion>(FindObjectsSortMode.None);
        foreach (CartaSeleccion c in todas)
        {
            if (c == null || c.jugadorDueno != 2 || c.EstaUsada() || !c.gameObject.activeInHierarchy) continue;
            lista.Add(c);
        }
        return lista;
    }

    static List<Peleador> ObtenerPeleadoresP2()
    {
        List<Peleador> lista = new List<Peleador>();
        Peleador[] todos = FindObjectsByType<Peleador>(FindObjectsSortMode.None);
        foreach (Peleador p in todos)
        {
            if (p == null || p.esSimulacion || p.jugadorDueno != 2 || !p.EstaVivo()) continue;
            lista.Add(p);
        }
        lista.Sort((a, b) => a.indiceCasilla.CompareTo(b.indiceCasilla));
        return lista;
    }

    static bool AlgunAliadoHerido(List<Peleador> equipo)
    {
        foreach (Peleador p in equipo)
        {
            if (p != null && p.EstaVivo() && p.vidaMax > 0 && p.vida < p.vidaMax * 0.65f)
                return true;
        }
        return false;
    }

    static void Barajar<T>(List<T> lista)
    {
        for (int i = lista.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T tmp = lista[i];
            lista[i] = lista[j];
            lista[j] = tmp;
        }
    }
}
