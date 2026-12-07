using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Tienda;
using Xunit;

// ============ LAB 15 · PASOS 8 Y 10: RETENCIÓN DE RECIBOS Y CARRERAS SIN RED ============
namespace Tienda.Pruebas
{
    public class ResilienciaPruebas
    {
        /// <summary>Doble en memoria de IAlmacenProtegido con locks optimistas por versión.</summary>
        sealed class AlmacenMemoria : IAlmacenProtegido
        {
            readonly object _sync = new object();
            readonly Dictionary<string, (string Valor, long Version)> _datos = new Dictionary<string, (string, long)>();

            public int EscriturasExitosas { get; private set; }
            public int ConflictosLock { get; private set; }

            static string ClaveFull(string playerId, string clave) => $"{playerId}:{clave}";

            public Task<Dictionary<string, ItemAlmacen>> LeerAsync(string playerId, IEnumerable<string> claves)
            {
                lock (_sync)
                {
                    var res = new Dictionary<string, ItemAlmacen>();
                    foreach (var k in claves)
                    {
                        var full = ClaveFull(playerId, k);
                        if (_datos.TryGetValue(full, out var entry))
                            res[k] = new ItemAlmacen { Clave = k, ValorJson = entry.Valor, WriteLock = entry.Version.ToString() };
                        else
                            res[k] = new ItemAlmacen { Clave = k, ValorJson = null, WriteLock = "0" };
                    }
                    return Task.FromResult(res);
                }
            }

            public Task<bool> EscribirLoteAsync(string playerId, IList<ItemAlmacen> items)
            {
                lock (_sync)
                {
                    // Validar todos los write locks antes de aplicar el lote (atomicidad).
                    foreach (var it in items)
                    {
                        var full = ClaveFull(playerId, it.Clave);
                        long actual = _datos.TryGetValue(full, out var entry) ? entry.Version : 0;
                        long esperado = long.TryParse(it.WriteLock, out var parsed) ? parsed : 0;
                        if (actual != esperado)
                        {
                            ConflictosLock++;
                            return Task.FromResult(false);
                        }
                    }

                    foreach (var it in items)
                    {
                        var full = ClaveFull(playerId, it.Clave);
                        long actual = _datos.TryGetValue(full, out var entry) ? entry.Version : 0;
                        _datos[full] = (it.ValorJson ?? "{}", actual + 1);
                    }
                    EscriturasExitosas++;
                    return Task.FromResult(true);
                }
            }
        }

        [Fact]
        public void RetencionDeVeinteRecibosTieneUnLimiteExplicito()
        {
            var ops = new OperacionesEstado();
            var baseUtc = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

            for (int i = 0; i < 21; i++)
            {
                var resp = JsonConvert.SerializeObject(new ResultadoCompra { Exito = true, Heroe = "escudero", Precio = 500, Saldo = 0 });
                HistorialRecibos.Registrar(ops, $"id{i}", "compra", $"compra:escudero:{i}", resp, baseUtc.AddSeconds(i));
            }

            Assert.Equal(HistorialRecibos.MaxRecibos, ops.Recibos.Count);
            Assert.Equal(EstadoRecibo.Nuevo, HistorialRecibos.Consultar(ops, "id0", "compra", "compra:escudero:0", out _));
            Assert.Equal(EstadoRecibo.Repetido, HistorialRecibos.Consultar(ops, "id20", "compra", "compra:escudero:20", out var ultimo));
            Assert.NotNull(ultimo);
            Assert.Equal("id20", ultimo.IdOperacion);
        }

        [Fact]
        public void ReciboConservaPrecioYSaldoOriginalYRechazaOtroContenido()
        {
            var ops = new OperacionesEstado();
            var original = new ResultadoCompra { Exito = true, Heroe = "escudero", Precio = 350, Saldo = 150, Mensaje = "En oferta" };
            HistorialRecibos.Registrar(ops, "op-unica", "compra", "compra:escudero",
                JsonConvert.SerializeObject(original), DateTime.UtcNow);

            // Reintento legítimo (mismo id y mismo contenido): devuelve precio y saldo originales.
            var estadoRepetido = HistorialRecibos.Consultar(ops, "op-unica", "compra", "compra:escudero", out var recibo);
            Assert.Equal(EstadoRecibo.Repetido, estadoRepetido);
            var restaurado = JsonConvert.DeserializeObject<ResultadoCompra>(recibo.RespuestaJson);
            Assert.Equal(350, restaurado.Precio);
            Assert.Equal(150, restaurado.Saldo);

            // Reuso indebido del mismo id con otro héroe/contenido: se RECHAZA.
            var estadoConflicto = HistorialRecibos.Consultar(ops, "op-unica", "compra", "compra:mago", out _);
            Assert.Equal(EstadoRecibo.ConflictoContenido, estadoConflicto);
        }

        [Fact]
        public async Task InicializacionesSimultaneasConvergenSinDuplicarElSaldo()
        {
            var almacen = new AlmacenMemoria();
            var barrera = new Barrier(12);

            var tareas = Enumerable.Range(0, 12).Select(_ => Task.Run(async () =>
            {
                barrera.SignalAndWait();
                return await InicializadorEstado.AsegurarInicializadoAsync(almacen, "jugador-nuevo", 500);
            })).ToArray();

            var resultados = await Task.WhenAll(tareas);

            Assert.Equal(1, almacen.EscriturasExitosas);
            Assert.Equal(1, resultados.Count(r => r.FueInicializadoAhora));
            Assert.All(resultados, r => Assert.Equal(500, r.Estado.Saldos.Monedas));
        }

        [Fact]
        public async Task InicializadorTardioNoPisaUnaMutacionConfirmada()
        {
            var almacen = new AlmacenMemoria();
            var inicioPausaA = new TaskCompletionSource<bool>();
            var continuarA = new TaskCompletionSource<bool>();

            // 1. Arranca inicializador A y se detiene justo antes de escribir control_estado.
            var tareaA = InicializadorEstado.AsegurarInicializadoAsync(
                almacen, "jugador-1", 500,
                pausaAntesDeEscribir: async () =>
                {
                    inicioPausaA.SetResult(true);
                    await continuarA.Task;
                });

            await inicioPausaA.Task;

            // 2. Inicializador B termina y el jugador gasta sus 500 monedas (saldo queda en 0).
            var estadoB = await InicializadorEstado.AsegurarInicializadoAsync(almacen, "jugador-1", 500);
            Assert.Equal(500, estadoB.Estado.Saldos.Monedas);
            estadoB.Estado.Saldos.Monedas = 0;
            estadoB.Estado.Inventario.Heroes.Add(new HeroeEstado { Id = "escudero", Vida = 150, Ataque = 14 });
            bool compraOk = await almacen.EscribirLoteAsync("jugador-1", new List<ItemAlmacen>
            {
                InicializadorEstado.ItemPara(LlavesProgresion.Saldos, estadoB.Estado.Saldos, estadoB.Locks),
                InicializadorEstado.ItemPara(Llaves.Inventario, estadoB.Estado.Inventario, estadoB.Locks)
            });
            Assert.True(compraOk);

            // 3. Se reanuda A: su write lock falla, recarga, ve control_estado=true y NO pisa el saldo 0.
            continuarA.SetResult(true);
            var resultadoA = await tareaA;

            Assert.False(resultadoA.FueInicializadoAhora);
            Assert.Equal(0, resultadoA.Estado.Saldos.Monedas);
            Assert.Single(resultadoA.Estado.Inventario.Heroes);
            Assert.True(almacen.ConflictosLock >= 1);
        }
    }
}
