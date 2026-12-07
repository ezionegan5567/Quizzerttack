#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
LAB 16 - PASO 3b: validacion de parametros del cliente.

Prueba el contrato contra el modulo Tienda DESPLEGADO:
  - idOperacion de 0, 1, 64, 65 y 100.000 caracteres.
  - idHeroe / idNodo de 100.000 caracteres (no deben producir estado).
  - parametros extra (precio, saldo, oro...) que el cliente no deberia poder usar.

No modifica production salvo que se pase --permitir-produccion=si.
Cada caso usa un jugador anonimo nuevo.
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
    return {
        "exito": salida.get("exito"),
        "saldo": salida.get("saldo", salida.get("oro", salida.get("monedaRestante"))),
        "heroes": salida.get("heroes"),
        "precio": salida.get("precio"),
        "mensaje": comun.recortar(salida.get("mensaje", ""), 160),
    }


def _caso_id_operacion(project, ambiente, largo):
    valor = "" if largo == 0 else "a" * largo
    token, _, _ = comun.login_anonimo(project, ambiente)
    estado, salida, ms = comun.llamar_modulo(project, token, "EstadoInicial", {"idOperacion": valor})
    return {
        "caso": f"idOperacion de {largo} caracteres",
        "parametro": "idOperacion",
        "largo": largo,
        "http": estado,
        "aceptado": estado == 200 and bool(salida.get("exito")),
        "ms": round(ms, 1),
        "detalle": _resumen(salida),
    }


def _caso_gigante(project, ambiente, funcion, parametro, extra=None):
    token, _, _ = comun.login_anonimo(project, ambiente)
    comun.llamar_modulo(project, token, "EstadoInicial", {"idOperacion": comun.nuevo_id_operacion()})
    params = {parametro: "x" * 100000}
    if extra:
        params.update(extra)
    estado, salida, ms = comun.llamar_modulo(project, token, funcion, params)
    return token, {
        "caso": f"{funcion} con {parametro} de 100.000 caracteres",
        "parametro": parametro,
        "largo": 100000,
        "http": estado,
        "aceptado": bool(salida.get("exito")) if isinstance(salida, dict) else False,
        "ms": round(ms, 1),
        "detalle": _resumen(salida),
    }


def main():
    comun.configurar_consola()
    ambiente = comun.ambiente_argumento("development")
    permitir_produccion = comun.leer_argumento("permitir-produccion", "no") == "si"
    if ambiente == "production" and not permitir_produccion:
        raise SystemExit(
            "Bloqueado: el paso 3 crea jugadores y compras de prueba. Para production usa "
            "--permitir-produccion=si de forma consciente."
        )

    project = comun.leer_project_id()
    if not project:
        raise SystemExit("No se encontro el ProjectId (ProjectSettings o UGS_PROJECT_ID).")

    comun.log(f"=== PASO 3b · VALIDACION DE PARAMETROS ({ambiente}) ===")

    casos = []
    for largo in (0, 1, 64, 65, 100000):
        caso = _caso_id_operacion(project, ambiente, largo)
        casos.append(caso)
        comun.log(f"[idOperacion {largo:>6}] HTTP {caso['http']} | aceptado={caso['aceptado']} | "
                  f"{caso['detalle'].get('mensaje', '')}")

    token, caso = _caso_gigante(project, ambiente, "ComprarHeroe", "idHeroe")
    casos.append(caso)
    comun.log(f"[ComprarHeroe idHeroe 100k] HTTP {caso['http']} | exito={caso['detalle'].get('exito')} | "
              f"{caso['detalle'].get('mensaje', '')}")
    est = comun.llamar_modulo(project, token, "EstadoInicial", {"idOperacion": comun.nuevo_id_operacion()})
    estado_tras_heroe = _resumen(est[1])
    comun.log(f"    estado tras el intento: ORO={estado_tras_heroe.get('saldo')} heroes={estado_tras_heroe.get('heroes')}")

    _, caso = _caso_gigante(project, ambiente, "DesbloquearNodo", "idNodo")
    casos.append(caso)
    comun.log(f"[DesbloquearNodo idNodo 100k] HTTP {caso['http']} | exito={caso['detalle'].get('exito')} | "
              f"{caso['detalle'].get('mensaje', '')}")

    # Parametros extra: un cliente malicioso intenta fijar precio/saldo/oro.
    token, _, _ = comun.login_anonimo(project, ambiente)
    comun.llamar_modulo(project, token, "EstadoInicial", {"idOperacion": comun.nuevo_id_operacion()})
    estado, salida, ms = comun.llamar_modulo(project, token, "ComprarHeroe", {
        "idHeroe": "escudero",
        "idOperacion": comun.nuevo_id_operacion(),
        "precio": 0,
        "precioBase": 0,
        "saldo": 999999,
        "oro": 999999,
        "esAdmin": True,
    })
    extra = {
        "caso": "ComprarHeroe con parametros extra (precio=0, saldo=999999, esAdmin=true)",
        "parametro": "varios",
        "largo": 0,
        "http": estado,
        "aceptado": bool(salida.get("exito")) if isinstance(salida, dict) else False,
        "ms": round(ms, 1),
        "detalle": _resumen(salida),
    }
    casos.append(extra)
    comun.log(f"[extras] HTTP {estado} | precio cobrado={extra['detalle'].get('precio')} (esperado 500) | "
              f"saldo={extra['detalle'].get('saldo')} | {extra['detalle'].get('mensaje', '')}")

    # Defensa en profundidad del cliente: misma regla que deberia aplicar el servidor.
    guardas = []
    for valor, etiqueta in ((None, "ausente"), ("", "vacio"), ("a", "1"), ("b" * 64, "64"),
                            ("c" * 65, "65"), ("d" * 100000, "100000")):
        ok, motivo = comun.validar_id_operacion(valor)
        guardas.append({"etiqueta": etiqueta, "valido": ok, "motivo": motivo})
    cliente_valida = (
        not guardas[0]["valido"] and not guardas[1]["valido"]
        and guardas[2]["valido"] and guardas[3]["valido"]
        and not guardas[4]["valido"] and not guardas[5]["valido"]
    )

    acepta_65 = next(c for c in casos if c["parametro"] == "idOperacion" and c["largo"] == 65)["aceptado"]
    acepta_100k = next(c for c in casos if c["parametro"] == "idOperacion" and c["largo"] == 100000)["aceptado"]
    servidor_limita = not acepta_65 and not acepta_100k

    gigantes_sin_efecto = (
        not caso["aceptado"]
        and estado_tras_heroe.get("saldo") == 500
        and estado_tras_heroe.get("heroes") == 0
    )
    extras_ignorados = extra["detalle"].get("precio") == 500 and extra["detalle"].get("saldo") == 0

    hallazgos = []
    if not servidor_limita:
        hallazgos.append(
            "El servidor acepta idOperacion de 65 y 100.000 caracteres (no aplica el limite 1-64). "
            "Se recomienda validarlo en el modulo y truncar el id en los logs."
        )
    if not gigantes_sin_efecto:
        hallazgos.append("Un id gigante produjo un cambio de estado; revisar de inmediato.")
    if not extras_ignorados:
        hallazgos.append("Los parametros extra alteraron el precio o el saldo; revisar de inmediato.")

    if cliente_valida and gigantes_sin_efecto and extras_ignorados and servidor_limita:
        texto = ("OK: el cliente valida 1-64, el servidor rechaza los gigantes y los parametros extra "
                 "se ignoran; el precio y el saldo los decide solo el servidor.")
    elif cliente_valida and gigantes_sin_efecto and extras_ignorados and not servidor_limita:
        texto = ("PARCIAL: el cliente valida 1-64 y los IDs gigantes no producen estado, pero el SERVIDOR "
                 "no rechaza idOperacion de 65/100.000 caracteres. Queda como hallazgo y recomendacion.")
    else:
        texto = "REVISAR: alguna comprobacion de parametros no se cumplio; ver la tabla."

    comun.log("")
    comun.log("VEREDICTO: " + texto)
    for hallazgo in hallazgos:
        comun.log("HALLAZGO: " + hallazgo)

    datos = {
        "paso": "3b",
        "ambito": "Validacion de parametros del cliente",
        "ambiente": ambiente,
        "fechaUtc": comun.ahora_utc().isoformat(),
        "projectId": project,
        "casos": casos,
        "guardas_cliente": guardas,
        "estado_tras_id_heroe_gigante": estado_tras_heroe,
        "veredicto": {
            "cliente_valida_1_64": cliente_valida,
            "servidor_limita_id_operacion": servidor_limita,
            "gigantes_sin_efecto": gigantes_sin_efecto,
            "extras_ignorados": extras_ignorados,
            "hallazgos": hallazgos,
            "texto": texto,
        },
    }

    sello = comun.sello()
    ruta_json = comun.guardar_json(f"auditoria-parametros-{sello}.json", datos)
    lineas = [
        f"PASO 3b - VALIDACION DE PARAMETROS ({ambiente})",
        f"Fecha UTC: {datos['fechaUtc']}",
        "",
        comun.tabla(
            [[c["caso"], c["http"], "si" if c["aceptado"] else "no", c["detalle"].get("mensaje", "")]
             for c in casos],
            ["Caso", "HTTP", "Aceptado", "Detalle"],
        ),
        "",
        "Guardas del cliente (1-64):",
        comun.tabla([[g["etiqueta"], "valido" if g["valido"] else "rechazado", g["motivo"]] for g in guardas],
                    ["Valor", "Resultado", "Motivo"]),
        "",
        "VEREDICTO: " + texto,
    ]
    for hallazgo in hallazgos:
        lineas.append("HALLAZGO: " + hallazgo)
    lineas += ["", f"JSON: {ruta_json}"]
    ruta_txt = comun.guardar_texto(f"auditoria-parametros-{sello}.txt", "\n".join(lineas))
    comun.log(f"Evidencia: {ruta_txt.name}")
    comun.log(f"JSON:      {ruta_json.name}")


if __name__ == "__main__":
    main()
