using System.Collections.Generic;
using UnityEngine;

// Guarda en el equipo (PlayerPrefs) el mazo que el jugador arma en "SeleccionaMazo".
// Se usa un texto con un héroe por línea para que sea fácil de leer y de depurar.
public static class MazosGuardados
{
    const string Clave = "QuizzerAttack.MazoJugador";
    public const int MaximoCartas = 6;

    public static bool HayMazo
    {
        get { return Cargar().Length > 0; }
    }

    public static void Guardar(string[] heroes)
    {
        if (heroes == null)
        {
            Borrar();
            return;
        }

        List<string> limpios = new List<string>();
        foreach (string h in heroes)
        {
            if (string.IsNullOrWhiteSpace(h)) continue;
            string nombre = h.Trim();
            if (!limpios.Contains(nombre)) limpios.Add(nombre);
            if (limpios.Count >= MaximoCartas) break;
        }

        if (limpios.Count == 0)
        {
            Borrar();
            return;
        }

        PlayerPrefs.SetString(Clave, string.Join("\n", limpios.ToArray()));
        PlayerPrefs.Save();
    }

    public static string[] Cargar()
    {
        string guardado = PlayerPrefs.GetString(Clave, "");
        if (string.IsNullOrWhiteSpace(guardado)) return new string[0];

        string[] partes = guardado.Split('\n');
        List<string> heroes = new List<string>();
        foreach (string p in partes)
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            string nombre = p.Trim();
            if (!heroes.Contains(nombre)) heroes.Add(nombre);
            if (heroes.Count >= MaximoCartas) break;
        }
        return heroes.ToArray();
    }

    public static void Borrar()
    {
        PlayerPrefs.DeleteKey(Clave);
        PlayerPrefs.Save();
    }
}
