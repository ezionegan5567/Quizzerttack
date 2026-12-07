#!/usr/bin/env python3
"""
LAB 15 - Pasos 7, 9 y 10: Bot de idempotencia, carga y condiciones de carrera contra UGS Cloud Code (Tienda).
No guarda tokens ni credenciales en disco.

Ejemplos:
  python recursos/pruebas/bot_carga.py --escenario repetir --peticiones 5
  python recursos/pruebas/bot_carga.py --escenario combate --peticiones 50
  python recursos/pruebas/bot_carga.py --escenario combate --peticiones 100
  python recursos/pruebas/bot_carga.py --escenario compra --peticiones 50
  python recursos/pruebas/bot_carga.py --escenario carrera --peticiones 2
"""

import argparse
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timezone
import json
import math
import os
import re
import statistics
import threading
import time
import urllib.error
import urllib.request
import uuid


AUTH_URL = "https://player-auth.services.api.unity.com/v1/authentication/anonymous"
CC_BASE = "https://cloud-code.services.api.unity.com/v1/projects"
HEROE_PRUEBA = "escudero"  # 500 ORO (coincide con SaldoInicial = 500)
RIVAL_PRUEBA = "npc_practica_1"


def leer_project_id_unity():
    ruta = os.path.join(os.path.dirname(__file__), "..", "..", "ProjectSettings", "ProjectSettings.asset")
    ruta = os.path.normpath(ruta)
    if not os.path.exists(ruta):
        return ""
    with open(ruta, "r", encoding="utf-8", errors="ignore") as f:
        for line in f:
            m = re.match(r"^\s*cloudProjectId:\s*([0-9a-fA-F\-]{36})", line)
            if m:
                return m.group(1)
    return ""


def http_json(url: str, headers: dict, body: dict, timeout: float = 60.0):
    data = json.dumps(body).encode("utf-8")
    req = urllib.request.Request(url, data=data, headers=headers, method="POST")
    t0 = time.perf_counter()
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            raw = resp.read().decode("utf-8", errors="replace")
            ms = (time.perf_counter() - t0) * 1000.0
            return resp.status, json.loads(raw) if raw else {}, ms
    except urllib.error.HTTPError as err:
        raw = err.read().decode("utf-8", errors="replace")
        ms = (time.perf_counter() - t0) * 1000.0
        try:
            payload = json.loads(raw) if raw else {}
        except Exception:
            payload = {"raw": raw}
        return err.code, payload, ms
    except Exception as exc:
        ms = (time.perf_counter() - t0) * 1000.0
        return 0, {"error": str(exc)}, ms


def crear_jugador_anonimo(project_id: str, ambiente: str):
    headers = {
        "ProjectId": project_id,
        "UnityEnvironment": ambiente,
        "Content-Type": "application/json",
    }
    status, data, _ = http_json(AUTH_URL, headers, {})
    if status != 200 or "idToken" not in data:
        raise RuntimeError(f"Auth anonima fallo (HTTP {status}): {data}")
    return data["idToken"], data.get("userId", "")


def crear_jugadores_en_lotes(project_id: str, ambiente: str, cantidad: int, lote: int = 4):
    jugadores = []
    while len(jugadores) < cantidad:
        n = min(lote, cantidad - len(jugadores))
        with ThreadPoolExecutor(max_workers=n) as pool:
            res = list(pool.map(lambda _: crear_jugador_anonimo(project_id, ambiente), range(n)))
        jugadores.extend(res)
        if len(jugadores) < cantidad:
            time.sleep(0.35)
    return jugadores


def llamar_modulo(project_id: str, token: str, funcion: str, params: dict):
    url = f"{CC_BASE}/{project_id}/modules/Tienda/{funcion}"
    headers = {
        "Authorization": f"Bearer {token}",
        "Content-Type": "application/json",
    }
    status, data, ms = http_json(url, headers, {"params": params})
    salida = data.get("output", data) if isinstance(data, dict) else data
    return status, salida, ms


def disparar(tareas, concurrencia: int):
    barrera = threading.Barrier(min(concurrencia, len(tareas)))

    def envuelta(tarea):
        barrera.wait(timeout=60)
        return tarea()

    with ThreadPoolExecutor(max_workers=concurrencia) as pool:
        return list(pool.map(envuelta, tareas))


def percentil(valores, p: float):
    if not valores:
        return 0.0
    ordenados = sorted(valores)
    k = (len(ordenados) - 1) * (p / 100.0)
    f = math.floor(k)
    c = math.ceil(k)
    if f == c:
        return ordenados[int(k)]
    return ordenados[f] * (c - k) + ordenados[c] * (k - f)


def escenario_repetir(project_id: str, ambiente: str, peticiones: int):
    print(f"=== PASO 7: IDEMPOTENCIA (serie y paralelo, n={peticiones}, ambiente={ambiente}) ===")
    for modo in ("serie", "paralelo"):
        token, _ = crear_jugador_anonimo(project_id, ambiente)
        llamar_modulo(project_id, token, "EstadoInicial", {"idOperacion": uuid.uuid4().hex})

        op_compra = uuid.uuid4().hex
        op_combate = uuid.uuid4().hex

        def hacer_compra():
            return llamar_modulo(project_id, token, "ComprarHeroe", {"idHeroe": HEROE_PRUEBA, "idOperacion": op_compra})

        def hacer_combate():
            return llamar_modulo(project_id, token, "ResolverCombate", {
                "equipo": [HEROE_PRUEBA],
                "idRival": RIVAL_PRUEBA,
                "idOperacion": op_combate,
            })

        if modo == "serie":
            res_compras = [hacer_compra() for _ in range(peticiones)]
            res_combates = [hacer_combate() for _ in range(peticiones)]
        else:
            res_compras = disparar([hacer_compra for _ in range(peticiones)], peticiones)
            # Asegurar que el heroe exista antes de disparar los 5 combates en paralelo
            res_combates = disparar([hacer_combate for _ in range(peticiones)], peticiones)

        ok_compra = sum(1 for st, out, _ in res_compras if st == 200 and out.get("exito") and not out.get("repetida"))
        rep_compra = sum(1 for st, out, _ in res_compras if st == 200 and out.get("repetida"))
        conf_compra = sum(1 for st, out, _ in res_compras if st == 200 and out.get("conflicto"))

        ok_comb = sum(1 for st, out, _ in res_combates if st == 200 and not out.get("rechazado") and not out.get("repetida"))
        rep_comb = sum(1 for st, out, _ in res_combates if st == 200 and out.get("repetida"))
        rech_comb = sum(1 for st, out, _ in res_combates if st == 200 and out.get("rechazado"))

        _, estado_final, _ = llamar_modulo(project_id, token, "EstadoInicial", {"idOperacion": uuid.uuid4().hex})
        print(
            f"[{modo.upper()}] compra -> exito_nuevo={ok_compra}, repetidas={rep_compra}, conflicto={conf_compra} | "
            f"combate -> exito_nuevo={ok_comb}, repetidas={rep_comb}, rechazados={rech_comb} | "
            f"estado final: ORO={estado_final.get('saldo')} heroes={estado_final.get('heroes')}"
        )


def escenario_carga(project_id: str, ambiente: str, peticiones: int, tipo: str):
    print(f"=== PASO 9: CARGA ({tipo}, n={peticiones}, ambiente={ambiente}) ===")
    t_prep = time.perf_counter()
    jugadores = crear_jugadores_en_lotes(project_id, ambiente, peticiones, lote=4)
    print(f"Jugadores anonimos creados: {len(jugadores)} en {time.perf_counter() - t_prep:.1f} s")

    for tok, _ in jugadores:
        llamar_modulo(project_id, tok, "EstadoInicial", {"idOperacion": uuid.uuid4().hex})
        if tipo == "combate":
            llamar_modulo(project_id, tok, "ComprarHeroe", {"idHeroe": HEROE_PRUEBA, "idOperacion": uuid.uuid4().hex})

    def tarea_jugador(tok):
        if tipo == "compra":
            return llamar_modulo(project_id, tok, "ComprarHeroe", {"idHeroe": HEROE_PRUEBA, "idOperacion": uuid.uuid4().hex})
        return llamar_modulo(project_id, tok, "ResolverCombate", {
            "equipo": [HEROE_PRUEBA],
            "idRival": RIVAL_PRUEBA,
            "idOperacion": uuid.uuid4().hex,
        })

    t0 = time.perf_counter()
    resultados = disparar([lambda t=tok: tarea_jugador(t) for tok, _ in jugadores], peticiones)
    total_s = time.perf_counter() - t0

    tiempos = [ms for _, _, ms in resultados]
    fallos = sum(1 for st, out, _ in resultados if st != 200 or (isinstance(out, dict) and out.get("rechazado")))
    exitos = sum(1 for st, out, _ in resultados if st == 200 and isinstance(out, dict) and out.get("exito"))
    conflictos = sum(1 for st, out, _ in resultados if st == 200 and isinstance(out, dict) and out.get("conflicto"))
    medio = statistics.mean(tiempos) if tiempos else 0.0
    p50 = percentil(tiempos, 50)
    p95 = percentil(tiempos, 95)
    p99 = percentil(tiempos, 99)
    peor = max(tiempos) if tiempos else 0.0
    rps = len(resultados) / total_s if total_s > 0 else 0.0

    print(
        f"Fecha UTC: {datetime.now(timezone.utc).strftime('%Y-%m-%d %H:%M:%S')} | "
        f"medio={medio:.0f} ms | p50={p50:.0f} ms | p95={p95:.0f} ms | p99={p99:.0f} ms | "
        f"peor={peor:.0f} ms | exitos={exitos}/{len(resultados)} | conflictos={conflictos} | "
        f"fallos={fallos}/{len(resultados)} | {rps:.1f} req/s"
    )


def escenario_carrera(project_id: str, ambiente: str, peticiones: int, jugadores_prueba: int = 20):
    print(f"=== PASO 10: CARRERA ({jugadores_prueba} jugadores, {peticiones} compras simultaneas c/u, ambiente={ambiente}) ===")
    jugadores = crear_jugadores_en_lotes(project_id, ambiente, jugadores_prueba, lote=4)
    dobles = 0
    un_exito = 0
    sin_exito = 0

    for idx, (tok, _) in enumerate(jugadores, start=1):
        llamar_modulo(project_id, tok, "EstadoInicial", {"idOperacion": uuid.uuid4().hex})

        def comprar():
            return llamar_modulo(project_id, tok, "ComprarHeroe", {
                "idHeroe": HEROE_PRUEBA,
                "idOperacion": uuid.uuid4().hex,  # idOperacion DISTINTOS
            })

        res = disparar([comprar for _ in range(peticiones)], peticiones)
        exitos = sum(1 for st, out, _ in res if st == 200 and out.get("exito"))
        conflictos = sum(1 for st, out, _ in res if st == 200 and out.get("conflicto"))
        _, estado, _ = llamar_modulo(project_id, tok, "EstadoInicial", {"idOperacion": uuid.uuid4().hex})

        if exitos == 1 and estado.get("heroes") == 1 and estado.get("saldo") == 0:
            un_exito += 1
        elif exitos > 1 or estado.get("heroes", 0) > 1:
            dobles += 1
        else:
            sin_exito += 1
        print(f"  jugador {idx:02d}: exitos={exitos} conflictos={conflictos} saldo={estado.get('saldo')} heroes={estado.get('heroes')}")

    print(f"RESUMEN CARRERA: 1 exito={un_exito}/{jugadores_prueba} | dobles={dobles} | sin_exito={sin_exito}")


def main():
    parser = argparse.ArgumentParser(description="Bot de pruebas de carga e idempotencia para Lab 15")
    parser.add_argument("--proyecto", default=os.environ.get("UGS_PROJECT_ID", "") or leer_project_id_unity())
    parser.add_argument("--ambiente", default="development", choices=["development", "production"])
    parser.add_argument("--escenario", required=True, choices=["repetir", "combate", "compra", "carrera"])
    parser.add_argument("--peticiones", type=int, default=5)
    parser.add_argument("--jugadores", type=int, default=20, help="Cantidad de jugadores para --escenario carrera")
    args = parser.parse_args()

    if not args.proyecto:
        raise SystemExit("Falta UGS_PROJECT_ID (o --proyecto) y no se encontro en ProjectSettings.asset.")

    if args.escenario == "repetir":
        escenario_repetir(args.proyecto, args.ambiente, args.peticiones)
    elif args.escenario in ("combate", "compra"):
        escenario_carga(args.proyecto, args.ambiente, args.peticiones, args.escenario)
    elif args.escenario == "carrera":
        escenario_carrera(args.proyecto, args.ambiente, args.peticiones, args.jugadores)


if __name__ == "__main__":
    main()
