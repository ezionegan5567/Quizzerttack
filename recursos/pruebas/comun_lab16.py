#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Utilidades comunes del Lab 16 (auditoria de seguridad y arquitectura).
Solo libreria estandar: no instala nada y no guarda tokens en disco.

La usan:
  - auditar_escrituras.py  (paso 4)
  - probar_parametros.py   (paso 3)
  - auditar_secretos.py    (paso 3)
  - generar_entregables.py (pasos 5, 7, 8 y 9)
"""

from __future__ import annotations

import json
import os
import re
import sys
import time
import unicodedata
import urllib.error
import urllib.parse
import urllib.request
import uuid
from datetime import datetime, timezone
from pathlib import Path


RAIZ = Path(__file__).resolve().parents[2]
EVIDENCIAS = RAIZ / "recursos" / "evidencias" / "lab16"

AUTH_URL = "https://player-auth.services.api.unity.com/v1/authentication/anonymous"
CS_BASE = "https://cloud-save.services.api.unity.com/v1/data/projects"
CC_BASE = "https://cloud-code.services.api.unity.com/v1/projects"

MODULO = "Tienda"
AMBIENTES = ("development", "production")

# Llaves reales del juego (Tienda/Combate.cs y Tienda/Datos.cs).
LLAVE_SALDOS = "saldos"
LLAVE_INVENTARIO = "inventario"
LLAVE_OPERACIONES = "operaciones"


# --------------------------------------------------------------------------
# Consola y ficheros
# --------------------------------------------------------------------------

def configurar_consola():
    """Fuerza UTF-8 para que Unity reciba bien los acentos."""
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
        sys.stderr.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass


def log(msg=""):
    print(msg, flush=True)


def sello():
    return datetime.now().strftime("%Y%m%d-%H%M%S")


def ahora_utc():
    return datetime.now(timezone.utc)


def carpeta_evidencias(sub="") -> Path:
    ruta = EVIDENCIAS / sub if sub else EVIDENCIAS
    ruta.mkdir(parents=True, exist_ok=True)
    return ruta


def guardar_json(nombre: str, datos):
    ruta = carpeta_evidencias() / nombre
    ruta.write_text(json.dumps(datos, ensure_ascii=False, indent=2), encoding="utf-8")
    return ruta


def guardar_texto(nombre: str, texto: str):
    ruta = carpeta_evidencias() / nombre
    ruta.write_text(texto, encoding="utf-8")
    return ruta


def leer_ultimo(patron: str):
    """Devuelve el JSON mas reciente que case con el patron, o None."""
    candidatos = sorted(EVIDENCIAS.glob(patron), key=lambda p: p.stat().st_mtime, reverse=True)
    if not candidatos:
        return None
    try:
        return json.loads(candidatos[0].read_text(encoding="utf-8"))
    except Exception:
        return None


def ultimo_archivo(patron: str):
    candidatos = sorted(EVIDENCIAS.glob(patron), key=lambda p: p.stat().st_mtime, reverse=True)
    return candidatos[0] if candidatos else None


# --------------------------------------------------------------------------
# Proyecto y HTTP
# --------------------------------------------------------------------------

def leer_project_id() -> str:
    configurado = os.environ.get("UGS_PROJECT_ID", "").strip()
    if configurado:
        return configurado
    ruta = RAIZ / "ProjectSettings" / "ProjectSettings.asset"
    if ruta.exists():
        for linea in ruta.read_text(encoding="utf-8", errors="ignore").splitlines():
            m = re.match(r"^\s*cloudProjectId:\s*([0-9a-fA-F\-]{36})", linea)
            if m:
                return m.group(1)
    return ""


def http_json(method: str, url: str, headers: dict, body=None, timeout: float = 90.0):
    datos = json.dumps(body).encode("utf-8") if body is not None else None
    peticion = urllib.request.Request(url, data=datos, headers=headers, method=method)
    inicio = time.perf_counter()
    try:
        with urllib.request.urlopen(peticion, timeout=timeout) as respuesta:
            crudo = respuesta.read().decode("utf-8", errors="replace")
            ms = (time.perf_counter() - inicio) * 1000.0
            return respuesta.status, _parsear(crudo), ms
    except urllib.error.HTTPError as error:
        crudo = error.read().decode("utf-8", errors="replace")
        ms = (time.perf_counter() - inicio) * 1000.0
        return error.code, _parsear(crudo), ms
    except Exception as error:  # noqa: BLE001
        ms = (time.perf_counter() - inicio) * 1000.0
        return 0, {"error": repr(error)}, ms


def _parsear(crudo: str):
    if not crudo:
        return {}
    try:
        return json.loads(crudo)
    except Exception:
        return {"raw": crudo}


def login_anonimo(project: str, ambiente: str):
    cabeceras = {
        "ProjectId": project,
        "UnityEnvironment": ambiente,
        "Content-Type": "application/json",
    }
    estado, datos, ms = http_json("POST", AUTH_URL, cabeceras, {})
    if estado != 200 or "idToken" not in datos:
        raise RuntimeError(f"El login anonimo fallo (HTTP {estado}): {datos}")
    jugador = datos.get("userId") or datos.get("playerId") or ""
    return datos["idToken"], jugador, ms


def llamar_modulo(project: str, token: str, funcion: str, params: dict, modulo: str = MODULO):
    url = f"{CC_BASE}/{project}/modules/{modulo}/{funcion}"
    cabeceras = {"Authorization": f"Bearer {token}", "Content-Type": "application/json"}
    estado, datos, ms = http_json("POST", url, cabeceras, {"params": params})
    salida = datos.get("output", datos) if isinstance(datos, dict) else datos
    return estado, salida, ms


# --------------------------------------------------------------------------
# Cloud Save (mismo endpoint que usa el SDK de Unity)
# --------------------------------------------------------------------------

_CLASES = {
    "protected": ("protected/items", "protected/item-batch"),
    "public": ("public/items", "public/item-batch"),
    "default": ("items", "item-batch"),
}


def cs_leer(project: str, token: str, jugador: str, clase: str, llaves=None):
    if clase not in _CLASES:
        raise ValueError(f"Clase desconocida: {clase}")
    ruta, _ = _CLASES[clase]
    url = f"{CS_BASE}/{project}/players/{jugador}/{ruta}"
    if llaves:
        url += "?" + "&".join(f"keys={urllib.parse.quote(k)}" for k in llaves)
    cabeceras = {"Authorization": f"Bearer {token}", "Content-Type": "application/json"}
    return http_json("GET", url, cabeceras)


def cs_escribir(project: str, token: str, jugador: str, clase: str, items: dict):
    if clase not in _CLASES:
        raise ValueError(f"Clase desconocida: {clase}")
    _, ruta = _CLASES[clase]
    url = f"{CS_BASE}/{project}/players/{jugador}/{ruta}"
    cuerpo = {"data": [{"key": k, "value": v} for k, v in items.items()]}
    cabeceras = {"Authorization": f"Bearer {token}", "Content-Type": "application/json"}
    return http_json("POST", url, cabeceras, cuerpo)


def items_a_diccionario(respuesta: dict) -> dict:
    salida = {}
    for item in respuesta.get("results", []) or []:
        salida[item.get("key")] = item.get("value")
    return salida


# --------------------------------------------------------------------------
# Validacion de parametros en el CLIENTE (defensa en profundidad)
# --------------------------------------------------------------------------

def validar_id_operacion(valor) -> tuple[bool, str]:
    """Regla del contrato: 1..64 caracteres visibles."""
    if valor is None:
        return False, "idOperacion ausente"
    if not isinstance(valor, str):
        return False, "idOperacion debe ser texto"
    if len(valor) < 1:
        return False, "idOperacion vacio"
    if len(valor) > 64:
        return False, f"idOperacion demasiado largo ({len(valor)} > 64)"
    return True, "ok"


def validar_id_entidad(valor, nombre="id") -> tuple[bool, str]:
    if not isinstance(valor, str) or not valor:
        return False, f"{nombre} vacio"
    if len(valor) > 64:
        return False, f"{nombre} demasiado largo ({len(valor)} > 64)"
    return True, "ok"


# --------------------------------------------------------------------------
# Texto / tablas para consola
# --------------------------------------------------------------------------

def sin_acentos(texto: str) -> str:
    normal = unicodedata.normalize("NFKD", str(texto))
    return "".join(c for c in normal if not unicodedata.combining(c))


def tabla(filas, cabeceras):
    """Tabla ASCII sencilla para la consola y los .txt."""
    filas = [[str(c) for c in fila] for fila in filas]
    anchos = [len(str(h)) for h in cabeceras]
    for fila in filas:
        for i, celda in enumerate(fila):
            if i < len(anchos):
                anchos[i] = max(anchos[i], len(celda))
    linea = "+" + "+".join("-" * (a + 2) for a in anchos) + "+"
    salida = [linea]
    salida.append("| " + " | ".join(str(h).ljust(anchos[i]) for i, h in enumerate(cabeceras)) + " |")
    salida.append(linea)
    for fila in filas:
        salida.append("| " + " | ".join(fila[i].ljust(anchos[i]) for i in range(len(anchos))) + " |")
    salida.append(linea)
    return "\n".join(salida)


def nuevo_id_operacion() -> str:
    return uuid.uuid4().hex


def recortar(texto, maximo=180) -> str:
    texto = str(texto)
    return texto if len(texto) <= maximo else texto[: maximo - 1] + "…"


# --------------------------------------------------------------------------
# Argumentos minimos (sin argparse para no chocar con Unity)
# --------------------------------------------------------------------------

def leer_argumento(nombre: str, defecto: str = "") -> str:
    prefijo = f"--{nombre}="
    argumentos = sys.argv[1:]
    for i, arg in enumerate(argumentos):
        if arg == f"--{nombre}" and i + 1 < len(argumentos):
            return argumentos[i + 1]
        if arg.startswith(prefijo):
            return arg[len(prefijo):]
    return defecto


def ambiente_argumento(defecto="development") -> str:
    ambiente = leer_argumento("ambiente", defecto)
    if ambiente not in AMBIENTES:
        raise SystemExit(f"Ambiente invalido: {ambiente}. Usa development o production.")
    return ambiente
