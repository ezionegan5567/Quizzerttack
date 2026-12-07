using System;
using System.Collections.Generic;

// ============ LAB09 UGS: MODELOS (sin dependencias de SDK) ============
// Contrato JSON entre cliente (Unity) y módulo Cloud Code (Tienda).
// DTOs con PROPIEDADes: Newtonsoft (Cloud Save / Cloud Code) los serializa bien.
// OJO: se activan con el define UGS_ON (ver Notas/Sistemas).

namespace Lab09
{
    [Serializable]
    public class HeroeDefensa
    {
        public string Id { get; set; } = "";
        public string Nombre { get; set; } = "";
        public int Nivel { get; set; } = 1;
    }

    // Paso 1: documento de defensa del jugador (público por llave "defensa").
    [Serializable]
    public class DefensaPublica
    {
        public string Nombre { get; set; } = "Jugador";
        public int NivelCuenta { get; set; } = 1;
        public int Trofeos { get; set; } = 0;
        public List<HeroeDefensa> Equipo { get; set; } = new List<HeroeDefensa>();
        public string ActualizadoUtc { get; set; } = DateTime.UtcNow.ToString("o");
    }

    // Llaves de Cloud Save (dos en una misma petición: documento + nivel para el índice).
    public static class Llaves
    {
        public const string Defensa = "defensa";
        public const string Nivel = "nivel";
        public const string Inventario = "inventario"; // protegido (lo escribe el servidor)
        // LAB10: las otras 5 llaves PROTEGIDAS que toca ResolverCombateProgresion.
        public const string Perfil = "perfil";               // {nivelCuenta, experiencia}
        public const string Progreso = "progreso";           // {trofeos, desbloqueos}
        public const string Saldos = "saldos";               // {monedas}
        public const string Operaciones = "operaciones";     // {Ids} (idempotencia)
        public const string UltimoCombate = "ultimo_combate";// {semilla, log, botin, ...}
    }

    // ---- DTOs de Cloud Code (módulo Tienda) ----
    [Serializable]
    public class BuscarRivalRequest
    {
        public int Nivel { get; set; }
        public int FranjaMaxima { get; set; } = 10;
        public int CandidatosSuficientes { get; set; } = 2;
        public string PlayerId { get; set; } = "";
    }

    [Serializable]
    public class BuscarRivalResultado
    {
        public bool Hubo { get; set; } = false;
        public string RivalPlayerId { get; set; } = "";
        public DefensaPublica Rival { get; set; }
        public int Franja { get; set; } = 0;
        public int Consultas { get; set; } = 0;
        public int LecturasConsumidas { get; set; } = 0;
        public string Mensaje { get; set; } = "";
    }

    [Serializable]
    public class ResolverCombateRequest
    {
        public string PlayerId { get; set; } = "";
        public string Rival { get; set; } = ""; // playerId real o id de npc (tabla)
        public List<string> Equipo { get; set; } = new List<string>(); // ids declarados
    }

    [Serializable]
    public class ResultadoCombate
    {
        public bool Gano { get; set; } = false;
        public string RivalNombre { get; set; } = "";
        public string Fuente { get; set; } = ""; // "pvp" | "npc" | "practica" | "repetido"
        public int Oro { get; set; } = 0;
        public int Trofeos { get; set; } = 0;
        public string Mensaje { get; set; } = "";
        // LAB10: progresion devuelta por ResolverCombateProgresion.
        public int Xp { get; set; } = 0;
        public int Nivel { get; set; } = 0;
        public List<string> Subieron { get; set; } = new List<string>();
        public List<string> Botin { get; set; } = new List<string>();
        public bool Repetida { get; set; } = false;

        // ---- LAB08: el combate verificado contra un rival npc (pasos 5-7) ----
        public bool Victoria { get; set; } = false;
        public int TurnosJugados { get; set; } = 0;
        public int Semilla { get; set; } = 0;
        public string Rival { get; set; } = "";
        public List<UnidadCombate> EquipoPropio { get; set; } = new List<UnidadCombate>();
        public List<UnidadCombate> EquipoRival { get; set; } = new List<UnidadCombate>();
        public List<EntradaBatallaLog> BattleLog { get; set; } = new List<EntradaBatallaLog>();
        public Recompensa Recompensa { get; set; } = new Recompensa();
        public int TrofeosCambio { get; set; } = 0;
        public int SaldoResultante { get; set; } = 0;
        public bool Repeticion { get; set; } = false;  // RepetirCombate: mismo log, sin premiar
        public bool Rechazado { get; set; } = false;   // el servidor dijo NO y no escribio nada

        // ---- LAB11: la tabla de trofeos (la escribe el SERVIDOR, aqui solo se pinta) ----
        public int PuestoEnRanking { get; set; } = 0;  // 1..N; 0 = no se pudo publicar (el combate igual se guardo)
        public string TablaRanking { get; set; } = ""; // nombre del .lb ("trofeos_dvsc")

        // ---- LAB12: los numeros que aplico el evento en el SERVIDOR ----
        public bool EventoActivo { get; set; } = false;
        public string EventoNombre { get; set; } = "";
        public double FactorDano { get; set; } = 1.0;  // 1.0 = sin evento
    }

    // Una línea del battle log tal como la manda el servidor.
    [Serializable]
    public class EntradaBatallaLog
    {
        public int Turno { get; set; }
        public string Atacante { get; set; } = "";
        public string Objetivo { get; set; } = "";
        public int Dano { get; set; }
        public int VidaRestante { get; set; }

        public override string ToString()
        {
            return $"T{Turno} {Atacante} → {Objetivo} -{Dano} (queda {VidaRestante})";
        }
    }

    // Un combatiente con la vida INICIAL con la que entró a la pelea.
    [Serializable]
    public class UnidadCombate
    {
        public string Id { get; set; } = "";
        public int Vida { get; set; } = 0;
        public int Ataque { get; set; } = 0;
        public int Defensa { get; set; } = 0;
        public int Velocidad { get; set; } = 0;
    }

    [Serializable]
    public class Recompensa
    {
        public string Moneda { get; set; } = "ORO";
        public int Cantidad { get; set; } = 0;
    }

    // LAB10: respuesta de DesbloquearNodo (paso 9).
    [Serializable]
    public class ResultadoNodo
    {
        public bool Exito { get; set; } = false;
        public string Mensaje { get; set; } = "";
        public int Oro { get; set; } = 0;
        public int MonedaRestante { get; set; } = 0;
        public List<string> Desbloqueos { get; set; } = new List<string>();
    }

    // ---- Economía + venganzas (T9Resumen) ----
    [Serializable]
    public class ResumenEntrada
    {
        public string Quien { get; set; } = "";      // alias del atacante
        public string QuienId { get; set; } = "";    // playerId para vengar
        public string Cuando { get; set; } = "";
        public string Resultado { get; set; } = ""; // "te venció" | "perdió contra ti"
    }

    [Serializable]
    public class ResumenBolsa
    {
        public int Oro { get; set; } = 0;
        public int Trofeos { get; set; } = 0;
    }

    [Serializable]
    public class ResumenJugador
    {
        public ResumenBolsa Bolsa { get; set; } = new ResumenBolsa();
        public List<ResumenEntrada> Ataques { get; set; } = new List<ResumenEntrada>();
    }

    // ---- Ranking por trofeos (T9Ranking, índice trofeos) ----
    [Serializable]
    public class FilaRanking
    {
        public string Nombre { get; set; } = "";
        public int Trofeos { get; set; } = 0;
        public int Nivel { get; set; } = 0;
        public string PlayerId { get; set; } = "";
    }

    [Serializable]
    public class RankingResultado
    {
        public List<FilaRanking> Filas { get; set; } = new List<FilaRanking>();
    }

    // ============ LAB11: tabla de clasificación de TROFEOS (Leaderboards) ============
    // Una fila de la tabla. `Puesto` ya viene 1..N: el servicio cuenta desde 0 y se le
    // suma uno SOLO al mostrar (el mismo Rank sirve para pedir vecinos).
    [Serializable]
    public class EntradaTablaRanking
    {
        public int Puesto { get; set; } = 0;
        public string PlayerId { get; set; } = "";
        public string Nombre { get; set; } = "";
        public int Trofeos { get; set; } = 0;
        public string Tier { get; set; } = "";

        public override string ToString()
        {
            return $"{Puesto}° {Nombre} — {Trofeos} trofeos" +
                   (string.IsNullOrEmpty(Tier) ? "" : $" ({Tier})");
        }
    }

    // Premio de la temporada (sale de Remote Config, por tier).
    [Serializable]
    public class PremioTemporadaDto
    {
        public string Nombre { get; set; } = "";
        public int Gemas { get; set; } = 0;
    }

    // Vista de temporada que devuelve el módulo (paso 9): cierre del SERVIDOR, tu puesto,
    // tu tier y el premio que te tocaría si la temporada cerrara ahora mismo.
    [Serializable]
    public class VistaTemporadaDto
    {
        public string Tabla { get; set; } = "";
        public int Trofeos { get; set; } = 0;
        public int Puesto { get; set; } = 0;
        public string Tier { get; set; } = "";
        public string CierreUtc { get; set; } = "";
        public long SegundosRestantes { get; set; } = 0;
        public PremioTemporadaDto Premio { get; set; } = new PremioTemporadaDto();
        public string FuenteCierre { get; set; } = "";
    }

    // ============ LAB12: LIVE OPS (evento programado + bienvenida) ============
    // Lo que devuelve VistaEvento. Los NUMEROS los aplica el SERVIDOR; aqui solo se pintan.
    // El contador sale de SegundosRestantes + Time.realtimeSinceStartup: el reloj del
    // dispositivo no participa (el jugador podria atrasarlo).
    [Serializable]
    public class PremioBotinDto
    {
        public string Id { get; set; } = "";
        public string Tipo { get; set; } = "";
        public int Cantidad { get; set; } = 0;
        public int Peso { get; set; } = 0;
    }

    [Serializable]
    public class VistaEventoDto
    {
        public bool Activo { get; set; } = false;
        public string Id { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string InicioUtc { get; set; } = "";
        public string FinUtc { get; set; } = "";
        public string AhoraUtc { get; set; } = "";
        public long SegundosRestantes { get; set; } = 0;
        public double FactorDano { get; set; } = 1.0;
        public double Descuento { get; set; } = 0.0;
        public List<string> HeroesEspeciales { get; set; } = new List<string>();
        public List<PremioBotinDto> BotinExclusivo { get; set; } = new List<PremioBotinDto>();
        public bool EsNuevo { get; set; } = false;
        public string MonedaBono { get; set; } = "ORO";
        public int BonoBienvenida { get; set; } = 0;
        public bool BonoReclamado { get; set; } = false;
        public string FuenteReloj { get; set; } = "servidor";
        public string Mensaje { get; set; } = "";
    }

    [Serializable]
    public class ResultadoBonoDto
    {
        public bool Exito { get; set; } = false;
        public bool YaReclamado { get; set; } = false;
        public string Moneda { get; set; } = "ORO";
        public int Cantidad { get; set; } = 0;
        public int Saldo { get; set; } = 0;
        public string Mensaje { get; set; } = "";
    }

    [Serializable]
    public class ResultadoCompraDto
    {
        public bool Exito { get; set; } = false;
        public string Heroe { get; set; } = "";
        public string Nombre { get; set; } = "";
        public int PrecioBase { get; set; } = 0;
        public long Precio { get; set; } = 0;
        public double Descuento { get; set; } = 0.0;
        public bool DescuentoAplicado { get; set; } = false;
        public int Saldo { get; set; } = 0;
        public bool Repetida { get; set; } = false;
        public bool Conflicto { get; set; } = false;
        public string Mensaje { get; set; } = "";
    }

    [Serializable]
    public class ResultadoEstadoInicialDto
    {
        public bool Exito { get; set; } = false;
        public bool RecienInicializado { get; set; } = false;
        public int Saldo { get; set; } = 0;
        public int Heroes { get; set; } = 0;
        public string Mensaje { get; set; } = "";
    }
}
