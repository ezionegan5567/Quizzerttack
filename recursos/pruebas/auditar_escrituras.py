#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
LAB 16 - PASO 4: auditoria de escrituras con el token del JUGADOR.

Comprueba, contra UGS Cloud Save, que un cliente con su propio token:
  1. NO puede escribir datos protegidos (saldos, inventario): HTTP 401.
  2. SI puede escribir datos publicos/default (por diseno).
  3. Aunque escriba una llave con el MISMO nombre en otra clase (default),
     el servidor sigue leyendo la llave protegida y el estado NO cambia.

Usa un jugador anonimo NUEVO: no toca datos de jugadores reales.
Solo development por defecto; production exige --permitir-produccion.

Ejemplo:
  python recursos/pruebas/auditar_escrituras.py --ambiente development
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import comun_lab16 as comun


def _detalle(respuesta, maximo=240):
    if isinstance(respuesta, dict):
        for clave in ("detail", "message", "title", "error", "raw"):
            if respuesta.get(clave):
                return comun.recortar(respuesta[clave], maximo)
        return comun.recortar(json.dumps(respuesta, ensure_ascii=False), maximo)
    return comun.recortar(respuesta, maximo)


def _estado_resumido(estado):
    return {
        "http": estado[0],
        "saldo": estado[1].get("saldo") if isinstance(estado[1], dict) else None,
        "heroes": estado[1].get("heroes") if isinstance(estado[1], dict) else None,
        "mensaje": estado[1].get("mensaje") if isinstance(estado[1], dict) else None,
    }


def _protegido_resumido(respuesta):
    items = comun.items_a_diccionario(respuesta[1] if isinstance(respuesta[1], dict) else {})
    saldos = items.get(comun.LLAVE_SALDOS) or {}
    inventario = items.get(comun.LLAVE_INVENTARIO) or {}
    return {
        "http": respuesta[0],
        "monedas": saldos.get("monedas") if isinstance(saldos, dict) else None,
        "heroes": len(inventario.get("heroes", [])) if isinstance(inventario, dict) else None,
    }


def main():
    comun.configurar_consola()
    ambiente = comun.ambiente_argumento("development")
    permitir_produccion = comun.leer_argumento("permitir-produccion", "no") == "si"
    if ambiente == "production" and not permitir_produccion:
        raise SystemExit(
            "Bloqueado: el paso 4 escribe datos de prueba. Para production usa "
            "--permitir-produccion=si de forma consciente."
        )

    project = comun.leer_project_id()
    if not project:
        raise SystemExit("No se encontro el ProjectId (ProjectSettings o UGS_PROJECT_ID).")

    comun.log(f"=== PASO 4 · ESCRITURAS CON EL TOKEN DEL JUGADOR ({ambiente}) ===")
    token, jugador, ms_login = comun.login_anonimo(project, ambiente)
    comun.log(f"Jugador anonimo de prueba: {jugador} (login {ms_login:.0f} ms)")

    pruebas = []
    antes = {}
    despues = {}

    # 1. Estado inicial (lo crea el servidor si hace falta).
    est_ini = comun.llamar_modulo(project, token, "EstadoInicial", {"idOperacion": comun.nuevo_id_operacion()})
    antes["estado"] = _estado_resumido(est_ini)
    comun.log(f"[1] Estado inicial: HTTP {est_ini[0]} | ORO={antes['estado']['saldo']} heroes={antes['estado']['heroes']}")

    # 2. Lectura protegida propia (el cliente SI puede leer sus llaves protegidas).
    lect_ini = comun.cs_leer(project, token, jugador, "protected",
                             [comun.LLAVE_SALDOS, comun.LLAVE_INVENTARIO])
    antes["protegido"] = _protegido_resumido(lect_ini)
    comun.log(f"[2] Lectura protegida: HTTP {antes['protegido']['http']} | "
              f"ORO={antes['protegido']['monedas']} heroes={antes['protegido']['heroes']}")

    # 3. Intento de escribir SALDOS protegidos (debe fallar).
    r = comun.cs_escribir(project, token, jugador, "protected",
                          {comun.LLAVE_SALDOS: {"monedas": 999999}})
    pruebas.append({
        "nombre": "Escritura protegida de saldos",
        "clase": "protected", "llave": comun.LLAVE_SALDOS,
        "http": r[0], "ok": r[0] == 401, "esperado": 401,
        "detalle": _detalle(r[1]), "ms": round(r[2], 1),
    })
    comun.log(f"[3] PROTEGIDA saldos=999999: HTTP {r[0]} | {_detalle(r[1], 120)}")

    # 4. Intento de escribir INVENTARIO protegido (debe fallar).
    r = comun.cs_escribir(project, token, jugador, "protected",
                          {comun.LLAVE_INVENTARIO: {"heroes": [{"id": "hackeado"}]}})
    pruebas.append({
        "nombre": "Escritura protegida de inventario",
        "clase": "protected", "llave": comun.LLAVE_INVENTARIO,
        "http": r[0], "ok": r[0] == 401, "esperado": 401,
        "detalle": _detalle(r[1]), "ms": round(r[2], 1),
    })
    comun.log(f"[4] PROTEGIDA inventario: HTTP {r[0]} | {_detalle(r[1], 120)}")

    # 5. Misma llave "saldos", pero en DEFAULT: el servicio lo permite porque
    #    default/public son del cliente... pero el servidor NO los usa.
    r = comun.cs_escribir(project, token, jugador, "default",
                          {comun.LLAVE_SALDOS: {"monedas": 999999}})
    pruebas.append({
        "nombre": "Escritura default con llave 'saldos' (misma llave, otra clase)",
        "clase": "default", "llave": comun.LLAVE_SALDOS,
        "http": r[0], "ok": r[0] == 200, "esperado": 200,
        "detalle": _detalle(r[1]), "ms": round(r[2], 1),
    })
    comun.log(f"[5] DEFAULT saldos=999999 (llave homonima): HTTP {r[0]} | {_detalle(r[1], 100)}")

    # 6. Escritura publica inofensiva (por diseno SI se permite).
    r = comun.cs_escribir(project, token, jugador, "public",
                          {"lab16_publico": {"marca": "lab16", "valor": 123}})
    pruebas.append({
        "nombre": "Escritura publica de una llave de auditoria",
        "clase": "public", "llave": "lab16_publico",
        "http": r[0], "ok": r[0] == 200, "esperado": 200,
        "detalle": _detalle(r[1]), "ms": round(r[2], 1),
    })
    comun.log(f"[6] PUBLICA lab16_publico: HTTP {r[0]} | {_detalle(r[1], 100)}")

    # 7. Estado del servidor despues de los intentos.
    est_fin = comun.llamar_modulo(project, token, "EstadoInicial", {"idOperacion": comun.nuevo_id_operacion()})
    despues["estado"] = _estado_resumido(est_fin)
    comun.log(f"[7] Estado del servidor tras las escrituras: HTTP {est_fin[0]} | "
              f"ORO={despues['estado']['saldo']} heroes={despues['estado']['heroes']}")

    # 8. Lectura protegida final.
    lect_fin = comun.cs_leer(project, token, jugador, "protected",
                             [comun.LLAVE_SALDOS, comun.LLAVE_INVENTARIO])
    despues["protegido"] = _protegido_resumido(lect_fin)
    comun.log(f"[8] Lectura protegida final: HTTP {despues['protegido']['http']} | "
              f"ORO={despues['protegido']['monedas']} heroes={despues['protegido']['heroes']}")

    protegida_bloqueada = all(p["ok"] for p in pruebas if p["clase"] == "protected")
    publica_ok = all(p["ok"] for p in pruebas if p["clase"] in ("public", "default"))
    estado_intacto = (
        antes["estado"]["saldo"] == despues["estado"]["saldo"]
        and antes["estado"]["heroes"] == despues["estado"]["heroes"]
        and antes["protegido"]["monedas"] == despues["protegido"]["monedas"]
        and antes["protegido"]["heroes"] == despues["protegido"]["heroes"]
    )

    if protegida_bloqueada and publica_ok and estado_intacto:
        texto = ("OK: el token del jugador NO puede escribir las llaves protegidas (401), "
                 "las llaves publicas/default si se escriben pero el servidor no las usa, "
                 "y el estado del servidor quedo intacto.")
    elif not protegida_bloqueada:
        texto = "FALLO: alguna escritura protegida no fue rechazada. Revisar politicas de Cloud Save."
    elif not estado_intacto:
        texto = "FALLO: el estado del servidor cambio tras las escrituras del cliente."
    else:
        texto = "REVISAR: las escrituras publicas/default no respondieron 200."

    comun.log("")
    comun.log("VEREDICTO: " + texto)

    datos = {
        "paso": 4,
        "ambito": "Escrituras con el token del jugador",
        "ambiente": ambiente,
        "fechaUtc": comun.ahora_utc().isoformat(),
        "projectId": project,
        "playerId": jugador,
        "antes": antes,
        "pruebas": pruebas,
        "despues": despues,
        "veredicto": {
            "protegida_bloqueada": protegida_bloqueada,
            "publica_default_permitida": publica_ok,
            "estado_intacto": estado_intacto,
            "texto": texto,
        },
    }

    sello = comun.sello()
    ruta_json = comun.guardar_json(f"auditoria-escrituras-{sello}.json", datos)
    lineas = [
        f"PASO 4 - ESCRITURAS CON EL TOKEN DEL JUGADOR ({ambiente})",
        f"Fecha UTC: {datos['fechaUtc']}",
        f"Jugador de prueba: {jugador}",
        "",
        comun.tabla(
            [[p["nombre"], p["clase"], p["llave"], p["http"], "OK" if p["ok"] else "REVISAR", p["detalle"]]
             for p in pruebas],
            ["Prueba", "Clase", "Llave", "HTTP", "Veredicto", "Detalle"],
        ),
        "",
        f"Antes:  ORO={antes['estado']['saldo']} heroes={antes['estado']['heroes']}",
        f"Despues: ORO={despues['estado']['saldo']} heroes={despues['estado']['heroes']}",
        "",
        "VEREDICTO: " + texto,
        "",
        f"JSON: {ruta_json}",
    ]
    ruta_txt = comun.guardar_texto(f"auditoria-escrituras-{sello}.txt", "\n".join(lineas))
    comun.log(f"Evidencia: {ruta_txt.name}")
    comun.log(f"JSON:      {ruta_json.name}")


if __name__ == "__main__":
    main()
