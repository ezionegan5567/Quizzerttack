using System.Collections.Generic;
using System.Linq;
using Tienda;
using Xunit;

// ============ LAB 15 · PASOS 2 Y 3: CASOS, LÍMITES Y ERRORES DE COMBATE ============
namespace Tienda.Pruebas
{
    public class CombateCasosPruebas
    {
        static List<UnidadCombate> Equipo(params (string id, int vida, int ataque, int defensa, int vel)[] u)
        {
            return u.Select(x => new UnidadCombate
            {
                Id = x.id,
                Vida = x.vida,
                Ataque = x.ataque,
                Defensa = x.defensa,
                Velocidad = x.vel
            }).ToList();
        }

        [Fact]
        public void Caso1_VictoriaEnUnGolpe()
        {
            var r = Combate.Simular(Equipo(("A", 100, 999, 0, 10)), Equipo(("B", 10, 1, 0, 1)), 1);

            Assert.True(r.Victoria);
            Assert.Equal(1, r.TurnosJugados);
            Assert.Single(r.BattleLog);
            Assert.Equal(0, r.BattleLog[0].VidaRestante);
        }

        [Fact]
        public void Caso2_DerrotaEnUnGolpe()
        {
            var r = Combate.Simular(Equipo(("A", 10, 1, 0, 1)), Equipo(("B", 100, 999, 0, 10)), 1);

            Assert.False(r.Victoria);
            Assert.Equal(1, r.TurnosJugados);
            Assert.Single(r.BattleLog);
            Assert.Equal(0, r.BattleLog[0].VidaRestante);
        }

        [Fact]
        public void Caso3_ElDanoMinimoEsUno()
        {
            // Ataque 1 contra defensa 99: el daño mínimo siempre es 1; con Math.Max(0, ...) empataría en 100 turnos.
            var r = Combate.Simular(Equipo(("A", 5, 1, 0, 10)), Equipo(("B", 2, 1, 99, 1)), 1);

            Assert.True(r.Victoria);
            Assert.All(r.BattleLog, e => Assert.True(e.Dano >= 1, $"Daño esperado >= 1, fue {e.Dano}"));
        }

        [Fact]
        public void Caso4_ElDanoQuedaEnSuRango()
        {
            // Ataque 12 + dado [-2..2] - defensa 9 = [1..5].
            var r = Combate.Simular(Equipo(("A", 200, 12, 9, 10)), Equipo(("B", 200, 12, 9, 10)), 42);

            Assert.NotEmpty(r.BattleLog);
            Assert.All(r.BattleLog, e => Assert.InRange(e.Dano, 1, 5));
        }

        [Fact]
        public void Caso5_LaVidaRestanteNuncaEsNegativa()
        {
            var r = Combate.Simular(Equipo(("A", 100, 500, 0, 10)), Equipo(("B", 1, 1, 0, 1)), 9);

            Assert.All(r.BattleLog, e => Assert.True(e.VidaRestante >= 0));
            Assert.Equal(0, r.BattleLog.Last().VidaRestante);
        }

        [Fact]
        public void Caso6_ConVariosHeroesElObjetivoEsElPrimerEnemigoVivo()
        {
            var propios = Equipo(("A1", 100, 50, 0, 20));
            var rivales = Equipo(("B1", 10, 1, 0, 1), ("B2", 100, 1, 0, 1));

            var r = Combate.Simular(propios, rivales, 1);

            // El BattleLog intercala los dos lados: hay que mirar SOLO los ataques de A1.
            // (El log[1] es el contraataque de B2 sobre A1, no el segundo ataque propio.)
            var ataquesA1 = r.BattleLog.Where(e => e.Atacante == "A1").ToList();
            Assert.Equal("B1", ataquesA1[0].Objetivo);
            Assert.Equal("B2", ataquesA1[1].Objetivo);
        }

        [Fact]
        public void Caso7_EmpateDeVelocidadActuaPrimeroElPropio()
        {
            var r = Combate.Simular(Equipo(("Propio", 100, 10, 0, 10)), Equipo(("Rival", 100, 10, 0, 10)), 1);

            Assert.Equal("Propio", r.BattleLog[0].Atacante);
        }

        // ---- Casos límite (paso 3) ----

        [Fact]
        public void Limite_EquipoPropioVacio()
        {
            var r = Combate.Simular(new List<UnidadCombate>(), Equipo(("B", 50, 10, 0, 5)), 1);

            Assert.False(r.Victoria);
            Assert.Equal(0, r.TurnosJugados);
            Assert.Empty(r.BattleLog);
        }

        [Fact]
        public void Limite_EquipoRivalVacio_GanaSinPelear()
        {
            var r = Combate.Simular(Equipo(("A", 50, 10, 0, 5)), new List<UnidadCombate>(), 1);

            Assert.True(r.Victoria);
            Assert.Equal(0, r.TurnosJugados);
            Assert.Empty(r.BattleLog);
        }

        [Fact]
        public void Limite_Empate_TopeDeTurnos()
        {
            // Misma vida inicial enorme y mismo daño mínimo: empatan en MaxTurnos -> Victoria es false.
            var r = Combate.Simular(
                Equipo(("MuroA", 100000, 1, 999, 10)),
                Equipo(("MuroB", 100000, 1, 999, 10)),
                7);

            Assert.Equal(Batalla.MaxTurnos, r.TurnosJugados);
            Assert.False(r.Victoria);
        }

        // ---- Entradas inválidas (paso 3) ----

        [Theory]
        [InlineData(0)]
        [InlineData(4)]
        [InlineData(10)]
        public void Error_ValidarEquipo_FueraDeRango(int n)
        {
            var m = Combate.ValidarEquipo(Enumerable.Repeat("H", n).ToList());

            Assert.NotNull(m);
            Assert.Contains($"mandaste {n}", m);
        }

        [Fact]
        public void Error_ValidarEquipo_Nulo()
        {
            var m = Combate.ValidarEquipo(null);

            Assert.NotNull(m);
            Assert.Contains("mandaste 0", m);
        }

        [Fact]
        public void Error_ArmarEquipo_HeroeInexistente()
        {
            var inv = new InventarioEstado { Heroes = new List<HeroeEstado> { new HeroeEstado { Id = "escudero" } } };
            var unidades = Combate.ArmarEquipo(new List<string> { "fantasma" }, TablaCombate.PorDefecto(), inv, out var error);

            Assert.Null(unidades);
            Assert.NotNull(error);
            Assert.Contains("no existe", error);
        }

        [Fact]
        public void Error_ArmarEquipo_HeroeRepetidoQueSoloSeTieneUnaVez()
        {
            var inv = new InventarioEstado { Heroes = new List<HeroeEstado> { new HeroeEstado { Id = "escudero" } } };
            var unidades = Combate.ArmarEquipo(new List<string> { "escudero", "escudero" }, TablaCombate.PorDefecto(), inv, out var error);

            Assert.Null(unidades);
            Assert.NotNull(error);
        }
    }
}
