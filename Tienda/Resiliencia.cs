using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Shared;
using Unity.Services.CloudSave.Model;

namespace Tienda
{
    public class ControlEstado
    {
        [JsonProperty("inicializado")] public bool Inicializado { get; set; }
        [JsonProperty("version")] public int Version { get; set; } = 1;
    }

    public class ReciboOperacion
    {
        [JsonProperty("id")] public string IdOperacion { get; set; } = "";
        [JsonProperty("tipo")] public string Tipo { get; set; } = "";
        [JsonProperty("contenido")] public string Contenido { get; set; } = "";
        [JsonProperty("respuestaJson")] public string RespuestaJson { get; set; } = "";
        [JsonProperty("creadoUtc")] public string CreadoUtc { get; set; } = "";
    }

    public enum EstadoRecibo
    {
        Nuevo,
        Repetido,
        ConflictoContenido
    }

    /// <summary>
    /// Retención explícita de recibos para idempotencia (máximo 20 operaciones compartidas entre compras y combates).
    /// </summary>
    public static class HistorialRecibos
    {
        public const int MaxRecibos = 20;

        public static EstadoRecibo Consultar(
            OperacionesEstado ops,
            string? idOperacion,
            string tipo,
            string contenido,
            out ReciboOperacion? existente)
        {
            existente = null;
            if (ops == null || string.IsNullOrWhiteSpace(idOperacion) || idOperacion == "-")
                return EstadoRecibo.Nuevo;

            var encontrado = ops.Recibos?.FirstOrDefault(r => r.IdOperacion == idOperacion);
            if (encontrado == null)
                return EstadoRecibo.Nuevo;

            existente = encontrado;
            if (string.Equals(encontrado.Tipo, tipo, StringComparison.Ordinal) &&
                string.Equals(encontrado.Contenido, contenido, StringComparison.Ordinal))
                return EstadoRecibo.Repetido;

            return EstadoRecibo.ConflictoContenido;
        }

        public static void Registrar(
            OperacionesEstado ops,
            string? idOperacion,
            string tipo,
            string contenido,
            string respuestaJson,
            DateTime ahoraUtc)
        {
            if (ops == null || string.IsNullOrWhiteSpace(idOperacion) || idOperacion == "-")
                return;

            ops.Recibos ??= new List<ReciboOperacion>();
            ops.Ids ??= new List<string>();

            ops.Recibos.RemoveAll(r => r.IdOperacion == idOperacion);
            ops.Recibos.Add(new ReciboOperacion
            {
                IdOperacion = idOperacion,
                Tipo = tipo,
                Contenido = contenido,
                RespuestaJson = respuestaJson,
                CreadoUtc = ahoraUtc.ToUniversalTime().ToString("o")
            });
            while (ops.Recibos.Count > MaxRecibos)
                ops.Recibos.RemoveAt(0);

            ops.Ids.Remove(idOperacion);
            ops.Ids.Add(idOperacion);
            while (ops.Ids.Count > MaxRecibos)
                ops.Ids.RemoveAt(0);
        }
    }

    public class ItemAlmacen
    {
        public string Clave { get; set; } = "";
        public string? ValorJson { get; set; }
        public string? WriteLock { get; set; }
    }

    /// <summary>
    /// Abstracción pura del almacenamiento protegido para probar inicialización concurrente y carreras sin red.
    /// </summary>
    public interface IAlmacenProtegido
    {
        Task<Dictionary<string, ItemAlmacen>> LeerAsync(string playerId, IEnumerable<string> claves);
        Task<bool> EscribirLoteAsync(string playerId, IList<ItemAlmacen> items);
    }

    public class EstadoConLocks
    {
        public ControlEstado Control { get; set; } = new ControlEstado();
        public EstadoJugador Estado { get; set; } = new EstadoJugador();
        public Dictionary<string, string?> Locks { get; set; } = new Dictionary<string, string?>();
        public bool FueInicializadoAhora { get; set; }
    }

    public static class InicializadorEstado
    {
        public const string ClaveControl = "control_estado";
        public const int SaldoInicialPorDefecto = 500;

        public static readonly string[] TodasLasClaves =
        {
            ClaveControl,
            Llaves.Inventario,
            LlavesProgresion.Operaciones,
            LlavesProgresion.Perfil,
            LlavesProgresion.Progreso,
            LlavesProgresion.Saldos,
            LlavesProgresion.UltimoCombate
        };

        public static async Task<EstadoConLocks> AsegurarInicializadoAsync(
            IAlmacenProtegido almacen,
            string playerId,
            int saldoInicial = SaldoInicialPorDefecto,
            Func<Task>? pausaAntesDeEscribir = null,
            int maxReintentos = 10)
        {
            for (int intento = 0; intento < Math.Max(1, maxReintentos); intento++)
            {
                var leidos = await almacen.LeerAsync(playerId, TodasLasClaves);
                var estadoConLocks = ConstruirEstado(leidos);
                if (estadoConLocks.Control.Inicializado)
                    return estadoConLocks;

                estadoConLocks.Control = new ControlEstado { Inicializado = true, Version = 1 };
                estadoConLocks.Estado.Saldos.Monedas = saldoInicial;

                if (pausaAntesDeEscribir != null)
                    await pausaAntesDeEscribir();

                var lote = ConstruirLoteInicial(estadoConLocks);
                bool ok = await almacen.EscribirLoteAsync(playerId, lote);
                if (ok)
                {
                    var recargado = await almacen.LeerAsync(playerId, TodasLasClaves);
                    var resultado = ConstruirEstado(recargado);
                    resultado.FueInicializadoAhora = true;
                    return resultado;
                }
            }

            throw new InvalidOperationException("No se pudo inicializar el estado protegido tras varios conflictos concurrentes.");
        }

        public static EstadoConLocks ConstruirEstado(Dictionary<string, ItemAlmacen> leidos)
        {
            var res = new EstadoConLocks();
            foreach (var par in leidos)
            {
                res.Locks[par.Key] = par.Value.WriteLock;
                var json = par.Value.ValorJson;
                if (string.IsNullOrWhiteSpace(json)) continue;

                switch (par.Key)
                {
                    case ClaveControl:
                        res.Control = JsonConvert.DeserializeObject<ControlEstado>(json) ?? res.Control;
                        break;
                    case Llaves.Inventario:
                        res.Estado.Inventario = JsonConvert.DeserializeObject<InventarioEstado>(json) ?? res.Estado.Inventario;
                        break;
                    case LlavesProgresion.Operaciones:
                        res.Estado.Operaciones = JsonConvert.DeserializeObject<OperacionesEstado>(json) ?? res.Estado.Operaciones;
                        break;
                    case LlavesProgresion.Perfil:
                        res.Estado.Perfil = JsonConvert.DeserializeObject<PerfilEstado>(json) ?? res.Estado.Perfil;
                        break;
                    case LlavesProgresion.Progreso:
                        res.Estado.Progreso = JsonConvert.DeserializeObject<ProgresoEstado>(json) ?? res.Estado.Progreso;
                        break;
                    case LlavesProgresion.Saldos:
                        res.Estado.Saldos = JsonConvert.DeserializeObject<SaldosEstado>(json) ?? res.Estado.Saldos;
                        break;
                    case LlavesProgresion.UltimoCombate:
                        res.Estado.UltimoCombate = JsonConvert.DeserializeObject<UltimoCombateEstado>(json) ?? res.Estado.UltimoCombate;
                        break;
                }
            }
            return res;
        }

        static List<ItemAlmacen> ConstruirLoteInicial(EstadoConLocks s)
        {
            return new List<ItemAlmacen>
            {
                ItemPara(ClaveControl, s.Control, s.Locks),
                ItemPara(Llaves.Inventario, s.Estado.Inventario, s.Locks),
                ItemPara(LlavesProgresion.Operaciones, s.Estado.Operaciones, s.Locks),
                ItemPara(LlavesProgresion.Perfil, s.Estado.Perfil, s.Locks),
                ItemPara(LlavesProgresion.Progreso, s.Estado.Progreso, s.Locks),
                ItemPara(LlavesProgresion.Saldos, s.Estado.Saldos, s.Locks),
                ItemPara(LlavesProgresion.UltimoCombate, s.Estado.UltimoCombate, s.Locks)
            };
        }

        public static ItemAlmacen ItemPara(string clave, object valor, Dictionary<string, string?> locks)
        {
            locks.TryGetValue(clave, out var wl);
            return new ItemAlmacen
            {
                Clave = clave,
                ValorJson = JsonConvert.SerializeObject(valor),
                WriteLock = wl
            };
        }
    }

    public class ResultadoEstadoInicial
    {
        public bool Exito { get; set; }
        public bool RecienInicializado { get; set; }
        public int Saldo { get; set; }
        public int Heroes { get; set; }
        public string Mensaje { get; set; } = "";
    }

    /// <summary>
    /// Adaptador real de Cloud Save con write locks optimistas por lote.
    /// </summary>
    public sealed class AlmacenCloudSave : IAlmacenProtegido
    {
        readonly IExecutionContext _context;
        readonly IGameApiClient _api;

        public AlmacenCloudSave(IExecutionContext context, IGameApiClient api)
        {
            _context = context;
            _api = api;
        }

        public async Task<Dictionary<string, ItemAlmacen>> LeerAsync(string playerId, IEnumerable<string> claves)
        {
            var keys = claves.ToList();
            var resultado = new Dictionary<string, ItemAlmacen>();
            foreach (var k in keys)
                resultado[k] = new ItemAlmacen { Clave = k, ValorJson = null, WriteLock = null };

            var resp = await _api.CloudSaveData.GetProtectedItemsAsync(
                _context, _context.ServiceToken, _context.ProjectId, playerId, keys, null, default);
            var items = resp.Data?.Results;
            if (items == null) return resultado;

            foreach (var item in items)
            {
                resultado[item.Key] = new ItemAlmacen
                {
                    Clave = item.Key,
                    ValorJson = item.Value == null ? null : JsonConvert.SerializeObject(item.Value),
                    WriteLock = item.WriteLock
                };
            }
            return resultado;
        }

        public async Task<bool> EscribirLoteAsync(string playerId, IList<ItemAlmacen> items)
        {
            var bodies = new List<SetItemBody>(items.Count);
            foreach (var it in items)
            {
                object obj = string.IsNullOrEmpty(it.ValorJson)
                    ? new object()
                    : JsonConvert.DeserializeObject<object>(it.ValorJson)!;
                bodies.Add(new SetItemBody(it.Clave, obj, it.WriteLock!));
            }

            try
            {
                await _api.CloudSaveData.SetProtectedItemBatchAsync(
                    _context, _context.ServiceToken, _context.ProjectId, playerId,
                    new SetItemBatchBody(bodies), default);
                return true;
            }
            catch (ApiException e) when (e.Response?.StatusCode == HttpStatusCode.Conflict)
            {
                return false;
            }
        }
    }
}
