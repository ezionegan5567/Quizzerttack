using UnityEngine;
using System.Collections.Generic;

// Cargador de mazos: pones F1-F4 (o Random) y llena las 5 cartas
// con los 5 peleadores de esa facción (nombre, stats, facción).
public class MazoFaccion : MonoBehaviour
{
    [Header("Elige: F1, F2, F3, F4 o Random")]
    public string faccionP1 = "F1";
    public string faccionP2 = "F2";

    [Header("Grupos de cartas")]
    public GameObject[] cartasP1;
    public GameObject[] cartasP2;

    static readonly Dictionary<string, string[]> roster = new Dictionary<string, string[]>()
    {
        { "F1", new string[]{ "Bufeador", "Asesino", "Lanza con escudo", "Enano", "Vampiro" } },
        { "F2", new string[]{ "Mago", "Cazador", "Guerrero del hacha", "Lancero", "Nigromante" } },
        { "F3", new string[]{ "Alquimista", "Pistolero", "Escudero", "Guerrero dos hachas", "Hombre lobo" } },
        { "F4", new string[]{ "Curandero", "Arquero", "Muneco poseido", "Espadachin", "Draconiano" } },
    };

    public static string[] FaccionesDisponibles() { return new string[]{ "F1", "F2", "F3", "F4", "Random" }; }

    public static string[] NombresDeFaccion(string faccion)
    {
        string f = NormalizarFaccionOnline(faccion);
        if (f == null) return null;
        return (string[])roster[f].Clone();
    }

    public static string NombreVisibleFaccion(string faccion)
    {
        switch (NormalizarFaccionOnline(faccion))
        {
            case "F1": return "Facción 1 · Roja";
            case "F2": return "Facción 2 · Azul";
            case "F3": return "Facción 3 · Verde";
            case "F4": return "Facción 4 · Dorada";
            default: return "Facción";
        }
    }

    public static string FaccionDeHeroe(string heroe)
    {
        if (string.IsNullOrWhiteSpace(heroe)) return null;
        foreach (var par in roster)
        {
            foreach (string nombre in par.Value)
            {
                if (string.Equals(nombre, heroe.Trim(), System.StringComparison.OrdinalIgnoreCase))
                    return par.Key;
            }
        }
        return null;
    }

    void Awake()
    {
        CargarMazo(cartasP1, Resolver(faccionP1), 1);
        CargarMazo(cartasP2, Resolver(faccionP2), 2);
    }

    string Resolver(string f)
    {
        if (string.IsNullOrEmpty(f)) return "F1";
        f = f.Trim();
        if (f.Equals("Random", System.StringComparison.OrdinalIgnoreCase))
        {
            string[] keys = new string[] { "F1", "F2", "F3", "F4" };
            return keys[Random.Range(0, keys.Length)];
        }
        f = f.ToUpper();
        if (!roster.ContainsKey(f)) return "F1";
        return f;
    }

    void CargarMazo(GameObject[] cartas, string faccion, int dueno)
    {
        if (cartas == null || !roster.ContainsKey(faccion)) return;
        string[] nombres = roster[faccion];
        for (int i = 0; i < cartas.Length && i < nombres.Length; i++)
        {
            if (cartas[i] == null) continue;
            CartaSeleccion c = cartas[i].GetComponent<CartaSeleccion>();
            if (c == null) continue;
            c.ReiniciarCarta();
            c.nombreHeroe = nombres[i];
            int[] st = DatosFacciones.GetStats(nombres[i]);
            if (st != null) { c.vida = st[0]; c.ataque = st[1]; }
            c.jugadorDueno = dueno;
            c.faccion = faccion;
            c.RefrescarSprite();
            Debug.Log($"Carta {cartas[i].name} = {nombres[i]} ({faccion} P{dueno})");
        }
    }

    /// <summary>
    /// Configura las dos manos desde la facción que devolvió el servidor para este cliente.
    /// El jugador local se dibuja a la izquierda (P1) en su pantalla y el rival a la derecha
    /// (P2). Solo se llama al activar una partida online; la partida local conserva el mazo
    /// elegido en el Inspector.
    /// </summary>
    public bool PrepararManosOnline(string faccionLocal, string faccionRival)
    {
        string local = NormalizarFaccionOnline(faccionLocal);
        string rival = NormalizarFaccionOnline(faccionRival);
        if (local == null || rival == null)
            return false;
        if (cartasP1 == null || cartasP1.Length < 5 || cartasP2 == null || cartasP2.Length < 5)
            return false;

        faccionP1 = local;
        faccionP2 = rival;
        CargarMazo(cartasP1, local, 1);
        CargarMazo(cartasP2, rival, 2);
        return true;
    }

    /// <summary>
    /// Prepara una partida local con el mazo que eligió el jugador (cartas de "SeleccionaMazo")
    /// contra un mazo de facción para el rival. Si el mazo guardado tiene menos de cinco cartas,
    /// se completa con héroes de su facción base para que siempre haya cinco en la mano.
    /// </summary>
    public bool PrepararMazoLocal(string[] nombresElegidos, string faccionMano, string faccionRival)
    {
        if (cartasP1 == null || cartasP2 == null) return false;

        string mano = NormalizarFaccionOnline(faccionMano);
        if (mano == null) mano = "F1";

        string rival = NormalizarFaccionOnline(faccionRival);
        if (rival == null) rival = (mano == "F2") ? "F1" : "F2";

        List<string> nombres = new List<string>();
        if (nombresElegidos != null)
        {
            foreach (string n in nombresElegidos)
            {
                if (string.IsNullOrWhiteSpace(n)) continue;
                string limpio = n.Trim();
                if (nombres.Contains(limpio)) continue;
                nombres.Add(limpio);
                if (nombres.Count >= cartasP1.Length) break;
            }
        }

        // Completar la mano si el jugador guardó menos de cinco cartas.
        if (nombres.Count < cartasP1.Length)
        {
            foreach (string n in roster[mano])
            {
                if (nombres.Count >= cartasP1.Length) break;
                if (!nombres.Contains(n)) nombres.Add(n);
            }
        }

        faccionP1 = mano;
        faccionP2 = rival;
        CargarNombres(cartasP1, nombres, mano, 1);
        CargarMazo(cartasP2, rival, 2);
        return true;
    }

    void CargarNombres(GameObject[] cartas, List<string> nombres, string faccion, int dueno)
    {
        if (cartas == null) return;

        for (int i = 0; i < cartas.Length; i++)
        {
            if (cartas[i] == null) continue;
            CartaSeleccion c = cartas[i].GetComponent<CartaSeleccion>();
            if (c == null) continue;

            c.ReiniciarCarta();
            if (i < nombres.Count)
            {
                cartas[i].SetActive(true);
                c.nombreHeroe = nombres[i];
                int[] st = DatosFacciones.GetStats(nombres[i]);
                if (st != null) { c.vida = st[0]; c.ataque = st[1]; }
            }
            else
            {
                // No hay más cartas elegidas: la casilla queda vacía y no se puede usar.
                cartas[i].SetActive(false);
            }

            c.jugadorDueno = dueno;
            // La facción de la mano es la "puerta" que usa GestorTurnos.PuedeUsarCarta.
            c.faccion = faccion;
            c.RefrescarSprite();
            Debug.Log($"Carta {cartas[i].name} = {c.nombreHeroe} ({faccion} P{dueno})");
        }
    }

    static string NormalizarFaccionOnline(string faccion)
    {
        if (string.IsNullOrWhiteSpace(faccion)) return null;
        string normalizada = faccion.Trim().ToUpperInvariant();
        return roster.ContainsKey(normalizada) ? normalizada : null;
    }
}
