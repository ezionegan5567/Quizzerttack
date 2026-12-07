#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
LAB 16 - PASO 3a: auditoria de secretos en el codigo del servidor y del cliente.

Busca credenciales hardcodeadas, claves privadas, JWT literales, tokens en URLs
y ficheros de claves. NO imprime el valor completo: lo enmascara.

Ejemplo:
  python recursos/pruebas/auditar_secretos.py
"""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import comun_lab16 as comun


CARPETAS = [
    "Tienda",
    "PartidaOnline",
    "Assets/Scripts",
    "ProjectSettings",
    "recursos/scripts",
    "recursos/pruebas",
    "docs",
]
EXTENSIONES = {
    ".cs", ".js", ".py", ".json", ".rc", ".ac", ".ps1", ".cmd", ".sh",
    ".md", ".asset", ".unity", ".yaml", ".yml", ".txt", ".csproj", ".sln", ".xml",
}
EXCLUIR_PARTES = {
    "Library", "Temp", "obj", "bin", "Logs", "UserSettings", ".git",
    "AlexanderVillena_Lab08", "AlexanderVillena_Lab10", "AlexanderVillena_Lab11",
    "evidencias",
}

# (severidad, nombre, regex, descripcion)
REGLAS = [
    ("critica", "clave-privada", re.compile(r"-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----"),
     "Bloque de clave privada en el repositorio."),
    ("critica", "aws-access-key", re.compile(r"\bAKIA[0-9A-Z]{16}\b"),
     "Access key de AWS hardcodeada."),
    ("critica", "google-api-key", re.compile(r"\bAIza[0-9A-Za-z_\-]{35}\b"),
     "API key de Google hardcodeada."),
    ("critica", "stripe-live", re.compile(r"\bsk_live_[0-9A-Za-z]{16,}\b"),
     "Clave secreta de Stripe en modo live."),
    ("critica", "jwt-literal", re.compile(r"\beyJ[A-Za-z0-9_\-]{16,}\.[A-Za-z0-9_\-]{16,}\.[A-Za-z0-9_\-]{8,}\b"),
     "JWT literal (puede caducar, pero no debe estar en el codigo)."),
    ("critica", "bearer-literal", re.compile(r"(?i)\bBearer\s+[A-Za-z0-9\-\._~\+/]{24,}=*"),
     "Token Bearer literal."),
    ("critica", "password-asignada", re.compile(r"(?i)\b(password|passwd|pwd)\s*[:=]\s*[\"'][^\"'\s]{6,}[\"']"),
     "Contrasena hardcodeada."),
    ("alta", "secreto-asignado",
     re.compile(r"(?i)\b(api[_-]?key|apikey|client[_-]?secret|service[_-]?key|secret[_-]?key)\s*[:=]\s*[\"'][^\"'\s]{10,}[\"']"),
     "Secreto hardcodeado en una asignacion."),
    ("alta", "token-asignado",
     re.compile(r"(?i)\b(access[_-]?token|auth[_-]?token|id[_-]?token)\s*[:=]\s*[\"'][A-Za-z0-9\-\._~\+/]{24,}[\"']"),
     "Token hardcodeado en una asignacion."),
    ("media", "token-en-url",
     re.compile(r"(?i)[?&](token|access_token|id_token|api_key|apikey|secret|key)=([^&\s\"'<>]{8,})"),
     "Token o clave viajando en la query string de una URL."),
]

# No son secretos: identificadores publicos y tokens inyectados por la plataforma.
INFORMATIVAS = [
    ("info", "project-id", re.compile(r"(?i)\b(cloudProjectId|UGS_PROJECT_ID|ProjectId)\b"),
     "Identificador publico del proyecto (no es una credencial)."),
    ("info", "token-inyectado", re.compile(r"\b(context\.)?ServiceToken\b"),
     "Token de servicio inyectado por Cloud Code en tiempo de ejecucion."),
]

NOMBRES_PELIGROSOS = {
    ".env", "id_rsa", "id_dsa", "id_ecdsa", "id_ed25519",
    "secrets.json", "secrets.yaml", "secrets.yml", "credentials.json",
}


def _archivos():
    vistos = set()
    for carpeta in CARPETAS:
        base = comun.RAIZ / carpeta
        if not base.exists():
            continue
        for ruta in base.rglob("*"):
            if not ruta.is_file():
                continue
            relativa = ruta.relative_to(comun.RAIZ)
            if any(parte in EXCLUIR_PARTES for parte in relativa.parts):
                continue
            if ruta.suffix.lower() not in EXTENSIONES:
                continue
            if ruta in vistos:
                continue
            vistos.add(ruta)
            yield ruta


def _enmascarar(texto: str, severidad: str) -> str:
    texto = texto.strip()
    if severidad == "critica" and "PRIVATE KEY" in texto:
        return "-----BEGIN ... PRIVATE KEY----- (oculto)"
    if len(texto) <= 14:
        return texto[:3] + "***"
    return texto[:6] + "…" + texto[-4:]


def _linea_contexto(linea: str) -> str:
    limpia = linea.strip()
    return comun.recortar(limpia, 160)


def main():
    comun.configurar_consola()
    comun.log("=== PASO 3a · AUDITORIA DE SECRETOS ===")

    hallazgos = []
    informativos = []
    ficheros = 0
    lineas = 0

    for ruta in _archivos():
        ficheros += 1
        relativa = str(ruta.relative_to(comun.RAIZ)).replace("\\", "/")
        try:
            contenido = ruta.read_text(encoding="utf-8", errors="ignore")
        except Exception:
            continue
        for numero, linea in enumerate(contenido.splitlines(), start=1):
            lineas += 1
            for severidad, regla, patron, descripcion in REGLAS:
                m = patron.search(linea)
                if m:
                    valor = m.group(0)
                    if regla == "token-en-url":
                        # Enmascarar solo el valor, conservando el parametro.
                        valor = patron.sub(lambda x: f"{x.group(0).split('=')[0]}={_enmascarar(x.group(2), 'alta')}", linea.strip())
                    hallazgos.append({
                        "severidad": severidad,
                        "regla": regla,
                        "archivo": relativa,
                        "linea": numero,
                        "coincidencia": _enmascarar(valor, severidad),
                        "contexto": _linea_contexto(linea),
                        "descripcion": descripcion,
                    })
            for severidad, regla, patron, descripcion in INFORMATIVAS:
                if patron.search(linea):
                    informativos.append({
                        "severidad": severidad,
                        "regla": regla,
                        "archivo": relativa,
                        "linea": numero,
                        "contexto": _linea_contexto(linea),
                        "descripcion": descripcion,
                    })

    # Ficheros que nunca deberian estar en el repositorio.
    ficheros_peligrosos = []
    for ruta in comun.RAIZ.rglob("*"):
        if not ruta.is_file():
            continue
        relativa = ruta.relative_to(comun.RAIZ)
        if any(parte in EXCLUIR_PARTES for parte in relativa.parts):
            continue
        nombre = ruta.name.lower()
        if nombre in NOMBRES_PELIGROSOS or ruta.suffix.lower() in {".pem", ".pfx", ".p12"}:
            ficheros_peligrosos.append(str(relativa).replace("\\", "/"))

    criticas = [h for h in hallazgos if h["severidad"] == "critica"]
    altas = [h for h in hallazgos if h["severidad"] == "alta"]
    medias = [h for h in hallazgos if h["severidad"] == "media"]

    if not criticas and not altas and not ficheros_peligrosos and not medias:
        texto = ("OK: no se encontraron secretos hardcodeados ni tokens en URLs. "
                 "Los ProjectId y los tokens inyectados por Cloud Code son informativos, no credenciales.")
    elif criticas or altas or ficheros_peligrosos:
        texto = ("FALLO: hay credenciales o ficheros de clave en el repositorio. "
                 "Rotar la credencial, sacarla del codigo y revisar el historial de git.")
    else:
        texto = "REVISAR: hay tokens en URLs; deben ir en cabeceras y no en la query string."

    comun.log(f"Ficheros analizados: {ficheros} | lineas: {lineas}")
    comun.log(f"Criticas: {len(criticas)} | Altas: {len(altas)} | Medias: {len(medias)} | "
              f"Informativas: {len(informativos)}")
    for h in hallazgos[:20]:
        comun.log(f"  [{h['severidad']}] {h['archivo']}:{h['linea']} {h['regla']} -> {h['coincidencia']}")
    if len(hallazgos) > 20:
        comun.log(f"  ... y {len(hallazgos) - 20} coincidencias mas (ver JSON).")
    if ficheros_peligrosos:
        for f in ficheros_peligrosos:
            comun.log(f"  [critica] fichero de clave: {f}")

    comun.log("")
    comun.log("VEREDICTO: " + texto)

    datos = {
        "paso": "3a",
        "ambito": "Auditoria de secretos",
        "fechaUtc": comun.ahora_utc().isoformat(),
        "ficherosAnalizados": ficheros,
        "lineasAnalizadas": lineas,
        "hallazgos": hallazgos,
        "informativos": informativos,
        "ficherosPeligrosos": ficheros_peligrosos,
        "resumen": {
            "criticas": len(criticas),
            "altas": len(altas),
            "medias": len(medias),
            "informativas": len(informativos),
            "texto": texto,
        },
    }

    sello = comun.sello()
    ruta_json = comun.guardar_json(f"auditoria-secretos-{sello}.json", datos)
    salida = [
        "PASO 3a - AUDITORIA DE SECRETOS",
        f"Fecha UTC: {datos['fechaUtc']}",
        f"Ficheros: {ficheros} | lineas: {lineas}",
        f"Criticas: {len(criticas)} | Altas: {len(altas)} | Medias: {len(medias)} | Informativas: {len(informativos)}",
        "",
    ]
    if hallazgos:
        salida.append(comun.tabla(
            [[h["severidad"], f"{h['archivo']}:{h['linea']}", h["regla"], h["coincidencia"]]
             for h in hallazgos],
            ["Severidad", "Ubicacion", "Regla", "Coincidencia (enmascarada)"],
        ))
    else:
        salida.append("Sin coincidencias de credenciales.")
    if ficheros_peligrosos:
        salida += ["", "Ficheros de clave:", *[f"- {f}" for f in ficheros_peligrosos]]
    salida += ["", "VEREDICTO: " + texto, "", f"JSON: {ruta_json}"]
    ruta_txt = comun.guardar_texto(f"auditoria-secretos-{sello}.txt", "\n".join(salida))
    comun.log(f"Evidencia: {ruta_txt.name}")
    comun.log(f"JSON:      {ruta_json.name}")


if __name__ == "__main__":
    main()
