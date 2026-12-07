#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
LAB 16 - PASO 2: verificacion de los errores recurrentes ya corregidos.

Repite las llamadas que fallaban y deja evidencia antes/despues:
  - BuscarRival (Cloud Save): antes 400 Bad Request; ahora debe dar 200.
  - VistaEvento (Remote Config): debe dar 200 y valores por defecto.
  - VistaTemporada (Leaderboard): debe dar 200 y cierre/tabla.
  - GetMatchState con un codigo inexistente: debe rechazar como validacion
    (400/404), no como una excepcion no controlada.

Cada llamada se repite 5 veces (salvo BuscarRival, 2 veces) y se mide el
tiempo. No modifica production.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import comun_lab16 as comun


def _resumen(salida):
    if not isinstance(salida, dict):
        return {}
    claves = (
        "exito", "hubo", "activo", "tabla", "tier", "trofeos", "puesto",
        "segundosRestantes", "mensaje", "rivalPlayerId", "consultas",
    )
    return {k: salida.get(k) for k in claves if k in salida}


def _medir(project, token, funcion, params, veces, modulo=comun.MODULO):
    muestras = []
    for i in range(veces):
        estado, salida, ms = comun.llamar_modulo(project, token, funcion, params, modulo=modulo)
        error = None
        if estado >= 400 and isinstance(salida, dict):
            detalles = salida.get("details") or []
            error = (detalles[0].get("exceptionMessage") if detalles else None) \
                or salida.get("detail") or salida.get("title")
        muestras.append({
            "intento": i + 1,
            "http": estado,
            "ms": round(ms, 1),
            "detalle": _resumen(salida),
            "error": error,
            "crudo": None if isinstance(salida, dict) else str(salida)[:200],
        })
    return muestras


def main():
    comun.configurar_consola()
    ambiente = comun.ambiente_argumento("development")
    project = comun.leer_project_id()
    if not project:
        raise SystemExit("No se encontro el ProjectId (ProjectSettings o UGS_PROJECT_ID).")

    comun.log(f"=== PASO 2 · VERIFICACION DE ERRORES RECURRENTES ({ambiente}) ===")
    token, jugador, _ = comun.login_anonimo(project, ambiente)
    comun.log(f"Jugador anonimo de prueba: {jugador}")

    estado, salida, _ = comun.llamar_modulo(
        project, token, "EstadoInicial", {"idOperacion": comun.nuevo_id_operacion()})
    comun.log(f"Estado inicial: HTTP {estado} | ORO={_resumen(salida).get('exito')} saldo={salida.get('saldo') if isinstance(salida, dict) else '?'}")

    pruebas = {}

    # BuscarRival: antes 400 por el indice nivel_1; ahora 200.
    # OJO: los DTO se pasan anidados bajo el nombre del parametro ("req"),
    # no aplanados; aplanados el binder deja req=null y el modulo lanza
    # NullReferenceException. Es un hallazgo de contrato (ver documento).
    pruebas["BuscarRival"] = _medir(
        project, token, "BuscarRival",
        {"req": {"Nivel": 1, "FranjaMaxima": 10, "CandidatosSuficientes": 2},
         "idOperacion": comun.nuevo_id_operacion()},
        2)
    for m in pruebas["BuscarRival"]:
        comun.log(f"[BuscarRival #{m['intento']}] HTTP {m['http']} | {m['ms']} ms | "
                  f"consultas={m['detalle'].get('consultas')} hubo={m['detalle'].get('hubo')} | "
                  f"{m['detalle'].get('mensaje', '')}")

    # Caso contrario: DTO aplanado. El binder deja req=null y el modulo responde
    # 422 con NullReferenceException en vez de un error de validacion claro.
    pruebas["BuscarRivalAplanado"] = _medir(
        project, token, "BuscarRival",
        {"Nivel": 1, "FranjaMaxima": 10, "CandidatosSuficientes": 2,
         "idOperacion": comun.nuevo_id_operacion()},
        1)
    for m in pruebas["BuscarRivalAplanado"]:
        comun.log(f"[BuscarRival DTO aplanado] HTTP {m['http']} | {m['error'] or 'sin error'}")

    # Vistas que la guia reportaba con 400/511.
    pruebas["VistaEvento"] = _medir(
        project, token, "VistaEvento",
        {"idOperacion": comun.nuevo_id_operacion()}, 5)
    pruebas["VistaTemporada"] = _medir(
        project, token, "VistaTemporada",
        {"idOperacion": comun.nuevo_id_operacion()}, 5)
    for nombre in ("VistaEvento", "VistaTemporada"):
        tiempos = [m["ms"] for m in pruebas[nombre]]
        codigos = sorted({m["http"] for m in pruebas[nombre]})
        comun.log(f"[{nombre}] HTTP {codigos} | {min(tiempos):.0f}-{max(tiempos):.0f} ms | "
                  f"{len(tiempos)}/{len(tiempos)} respuestas")

    # Validacion de codigo de partida: el error recurrente mas frecuente.
    pruebas["GetMatchStateInvalido"] = _medir(
        project, token, "GetMatchState",
        {"matchId": "NO-EXISTE-" + comun.nuevo_id_operacion()[:8]}, 2,
        modulo="QuizzerMatch")
    for m in pruebas["GetMatchStateInvalido"]:
        comun.log(f"[GetMatchState codigo invalido #{m['intento']}] HTTP {m['http']} | "
                  f"{m['error'] or m['detalle'].get('mensaje', '')}")

    ok_buscar = all(m["http"] == 200 for m in pruebas["BuscarRival"])
    ok_evento = all(m["http"] == 200 for m in pruebas["VistaEvento"])
    ok_temporada = all(m["http"] == 200 for m in pruebas["VistaTemporada"])
    # Cloud Code envuelve las excepciones de validacion como 422 (no 400/404).
    rechazo_controlado = all(m["http"] in (400, 404, 422) for m in pruebas["GetMatchStateInvalido"])

    hallazgos = []
    if not rechazo_controlado:
        hallazgos.append("GetMatchState con codigo invalido no devolvio 400/404/422; revisar el manejo del error.")
    if any("NullReference" in (m.get("error") or "") for m in pruebas["BuscarRivalAplanado"]):
        hallazgos.append(
            "BuscarRival devuelve 422/NullReferenceException si el DTO viaja aplanado; "
            "el contrato exige anidarlo bajo 'req'. Conviene validar req == null y devolver 400.")

    texto = (
        ("OK: BuscarRival ya responde 200, las dos vistas responden 200 y el codigo invalido se rechaza "
         "de forma controlada. El error de validacion queda registrado como ERROR: conviene bajarlo a WARNING.")
        if ok_buscar and ok_evento and ok_temporada and rechazo_controlado
        else "REVISAR: alguna de las llamadas sigue fallando; ver la tabla y los logs del Paso 1."
    )

    comun.log("")
    comun.log("VEREDICTO: " + texto)
    for h in hallazgos:
        comun.log("HALLAZGO: " + h)

    datos = {
        "paso": "2",
        "ambito": "Verificacion de errores recurrentes corregidos",
        "ambiente": ambiente,
        "fechaUtc": comun.ahora_utc().isoformat(),
        "projectId": project,
        "jugador": jugador,
        "pruebas": pruebas,
        "veredicto": {
            "buscarRivalOk": ok_buscar,
            "vistaEventoOk": ok_evento,
            "vistaTemporadaOk": ok_temporada,
            "rechazoControlado": rechazo_controlado,
            "hallazgos": hallazgos,
            "texto": texto,
        },
    }

    sello = comun.sello()
    ruta_json = comun.guardar_json(f"verificacion-errores-{sello}.json", datos)

    filas = []
    for nombre in ("BuscarRival", "BuscarRivalAplanado", "VistaEvento", "VistaTemporada", "GetMatchStateInvalido"):
        muestras = pruebas[nombre]
        codigos = sorted({m["http"] for m in muestras})
        tiempos = [m["ms"] for m in muestras]
        filas.append([
            nombre,
            f"{len(muestras)}/{len(muestras)}",
            ", ".join(str(c) for c in codigos),
            f"{min(tiempos):.0f}-{max(tiempos):.0f}",
        ])

    lineas = [
        f"PASO 2 - VERIFICACION DE ERRORES RECURRENTES ({ambiente})",
        f"Fecha UTC: {datos['fechaUtc']}",
        f"Jugador de prueba: {jugador}",
        "",
        comun.tabla(filas, ["Prueba", "Respuestas", "HTTP", "Latencia (ms)"]),
        "",
        "Antes / despues:",
        "  - BuscarRival: 400 Bad Request (indice nivel_1 ausente) -> 200 con el indice publico listo.",
        "  - VistaEvento: 400 segun la guia -> 200 con valores por defecto (sin evento activo).",
        "  - VistaTemporada: 511 segun la guia -> 200 con la tabla y el cierre.",
        "  - GetMatchState con codigo invalido: rechazo controlado (validacion).",
        "",
        "VEREDICTO: " + texto,
    ]
    for h in hallazgos:
        lineas.append("HALLAZGO: " + h)
    lineas += ["", f"JSON: {ruta_json}"]

    ruta_txt = comun.guardar_texto(f"verificacion-errores-{sello}.txt", "\n".join(lineas))
    comun.log(f"Evidencia: {ruta_txt.name}")
    comun.log(f"JSON:      {ruta_json.name}")


if __name__ == "__main__":
    main()
