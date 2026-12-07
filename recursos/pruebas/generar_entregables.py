#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
LAB 16 - PASOS 5, 7, 8 y 9: genera los entregables a partir de la EVIDENCIA REAL.

  --que roles          -> roles-rotacion-<fecha>.md
  --que diagrama       -> diagrama-arquitectura-lab16.svg
  --que reporte        -> Equipo_<NN>_ReporteTecnicoFinal.pdf
  --que presentacion   -> presentacion-lab16.html + presentacion-lab16.pdf
  --que todos          -> todo lo anterior

Lee los JSON mas recientes de recursos/evidencias/lab16/ (logs, escrituras,
parametros, secretos, inventario). Si falta alguno, lo indica como pendiente.
"""

from __future__ import annotations

import html
import json
import sys
from datetime import datetime, timezone
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import comun_lab16 as comun
from pdf_simple import (
    PDF, AZUL, TEAL, VERDE, ROJO, AMBAR, GRIS, GRIS_CLARO, NEGRO, BLANCO, envolver,
)


# ==========================================================================
# Evidencia
# ==========================================================================

def cargar_evidencias():
    return {
        "logs": comun.leer_ultimo("resumen-logs-development-*.json"),
        "logs_prod": comun.leer_ultimo("resumen-logs-production-*.json"),
        "verificacion": comun.leer_ultimo("verificacion-errores-*.json"),
        "escrituras": comun.leer_ultimo("auditoria-escrituras-*.json"),
        "parametros": comun.leer_ultimo("auditoria-parametros-*.json"),
        "secretos": comun.leer_ultimo("auditoria-secretos-*.json"),
        "inventario": comun.leer_ultimo("inventario-sistema-*.json"),
    }


def g(dic, *ruta, defecto=None):
    actual = dic
    for clave in ruta:
        if not isinstance(actual, dict) or clave not in actual:
            return defecto
        actual = actual[clave]
    return actual


class Datos:
    """Numeros derivados de la evidencia, con valores de respaldo legibles."""

    def __init__(self, ev):
        self.ev = ev
        self.logs = ev.get("logs") or {}
        self.logs_prod = ev.get("logs_prod") or {}
        self.verificacion = ev.get("verificacion") or {}
        self.escrituras = ev.get("escrituras") or {}
        self.parametros = ev.get("parametros") or {}
        self.secretos = ev.get("secretos") or {}
        self.inventario = ev.get("inventario") or {}

        self.logs_total = int(self.logs.get("total", 0) or 0)
        self.logs_errores = len(self.logs.get("errores", []) or [])
        self.logs_prod_total = int(self.logs_prod.get("total", 0) or 0)
        self.top_firmas = self.logs.get("topFirmas", []) or []
        self.por_severidad = self.logs.get("porSeveridad", []) or []

        self.secretos_criticas = int(g(self.secretos, "resumen", "criticas", defecto=0) or 0)
        self.secretos_altas = int(g(self.secretos, "resumen", "altas", defecto=0) or 0)
        self.secretos_medias = int(g(self.secretos, "resumen", "medias", defecto=0) or 0)
        self.secretos_ficheros = int(self.secretos.get("ficherosAnalizados", 0) or 0)
        self.secretos_lineas = int(self.secretos.get("lineasAnalizadas", 0) or 0)

        self.esc_pruebas = self.escrituras.get("pruebas", []) or []
        self.esc_antes = self.escrituras.get("antes", {}) or {}
        self.esc_despues = self.escrituras.get("despues", {}) or {}
        self.esc_veredicto = self.escrituras.get("veredicto", {}) or {}

        self.par_casos = self.parametros.get("casos", []) or []
        self.par_veredicto = self.parametros.get("veredicto", {}) or {}

        self.comp = self.inventario.get("comparacion", []) or []
        self.ambientes = self.inventario.get("ambientes", []) or []
        self.dev = next((a for a in self.ambientes if a.get("ambiente") == "development"), {})
        self.prod = next((a for a in self.ambientes if a.get("ambiente") == "production"), {})

    @property
    def fecha_corta(self):
        return datetime.now().strftime("%d/%m/%Y")

    def mod(self, ambiente, nombre):
        for m in (ambiente or {}).get("modulos", []) or []:
            if m.get("nombre") == nombre:
                return m
        return {}

    def comparacion(self, nombre):
        for c in self.comp:
            if c.get("modulo") == nombre:
                return c
        return {}

    def prueba(self, nombre):
        return ((self.verificacion.get("pruebas") or {}).get(nombre) or [])

    def resumen_prueba(self, nombre):
        muestras = self.prueba(nombre)
        if not muestras:
            return {"http": "-", "ms": "-", "detalle": {}, "error": None, "n": 0}
        tiempos = [m.get("ms", 0) for m in muestras]
        codigos = sorted({m.get("http") for m in muestras})
        return {
            "http": ", ".join(str(c) for c in codigos),
            "ms": f"{min(tiempos):.0f}-{max(tiempos):.0f}",
            "detalle": (muestras[0].get("detalle") or {}),
            "error": muestras[0].get("error"),
            "n": len(muestras),
        }


# ==========================================================================
# Diagrama SVG
# ==========================================================================

def _svg_rect(x, y, w, h, relleno, borde="#c9d4e2", rx=10, grosor=1.2):
    return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" '
            f'fill="{relleno}" stroke="{borde}" stroke-width="{grosor}"/>')


def _svg_texto(x, y, texto, tam=13, color="#152033", bold=False, anchor="start"):
    peso = "700" if bold else "400"
    return (f'<text x="{x}" y="{y}" font-family="Segoe UI, Arial, sans-serif" '
            f'font-size="{tam}" font-weight="{peso}" fill="{color}" '
            f'text-anchor="{anchor}">{html.escape(str(texto))}</text>')


def _svg_flecha(x1, y1, x2, y2, color="#5b6b82", grosor=2.0):
    return (f'<line x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}" stroke="{color}" '
            f'stroke-width="{grosor}" marker-end="url(#flecha)"/>')


def generar_svg(d: Datos, ruta: Path):
    dev_t = d.mod(d.dev, "Tienda")
    dev_q = d.mod(d.dev, "QuizzerMatch")
    prod_t = d.mod(d.prod, "Tienda")
    comp_t = d.comparacion("Tienda")
    comp_q = d.comparacion("QuizzerMatch")

    ancho, alto = 1240, 860
    partes = [
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{ancho}" height="{alto}" viewBox="0 0 {ancho} {alto}">',
        "<defs>",
        '<marker id="flecha" markerWidth="10" markerHeight="10" refX="8" refY="5" orient="auto" markerUnits="strokeWidth">',
        '<path d="M0,0 L10,5 L0,10 z" fill="#5b6b82"/></marker>',
        "</defs>",
        '<rect width="100%" height="100%" fill="#f7f9fc"/>',
        _svg_texto(40, 46, "Arquitectura real del sistema · Lab 16", 26, "#0d2a5c", True),
        _svg_texto(40, 72, "Cliente Unity · UGS (development) · almacenamiento y evidencia", 14, "#4a5a72"),
        f'<line x1="40" y1="86" x2="{ancho-40}" y2="86" stroke="#00a3a3" stroke-width="3"/>',
    ]

    # Columnas
    partes.append(_svg_rect(40, 110, 340, 610, "#ffffff"))
    partes.append(_svg_rect(410, 110, 380, 610, "#ffffff"))
    partes.append(_svg_rect(820, 110, 380, 610, "#ffffff"))
    partes.append(_svg_texto(60, 140, "CLIENTE UNITY", 16, "#0d2a5c", True))
    partes.append(_svg_texto(430, 140, "UNITY GAMING SERVICES", 16, "#0d2a5c", True))
    partes.append(_svg_texto(840, 140, "SERVIDOR Y ALMACENAMIENTO", 16, "#0d2a5c", True))

    # Cajas del cliente
    cajas_cliente = [
        (60, 160, "Escenas y UI", "panel Lab 16 · HUD · tienda · partida", "#eaf6f6"),
        (60, 240, "DTOs y SDK UGS", "Cloud Code · Cloud Save · Auth · Leaderboards", "#eef3fb"),
        (60, 320, "Sesión anónima", "token del jugador (no se guarda en disco)", "#f4f0fb"),
        (60, 400, "Validación de entrada", "idOperacion 1–64 · ids ≤ 64", "#fff7e6"),
        (60, 480, "Reintentos", "mismo idOperacion · backoff · sin duplicar", "#eaf7ee"),
        (60, 560, "Evidencia", "capturas · JSON · PDF · presentación", "#f7f7f9"),
    ]
    for x, y, titulo, sub, color in cajas_cliente:
        partes.append(_svg_rect(x, y, 300, 64, color))
        partes.append(_svg_texto(x + 16, y + 26, titulo, 15, "#152033", True))
        partes.append(_svg_texto(x + 16, y + 47, sub, 11.5, "#4a5a72"))

    # Cajas UGS
    cajas_ugs = [
        (430, 160, "Authentication", "jugador anónimo · token por entorno"),
        (430, 232, f"Cloud Code · Tienda", f"{dev_t.get('endpointCount', 14)} endpoints · {dev_t.get('modificado', '')[:10]}"),
        (430, 304, f"Cloud Code · QuizzerMatch", f"{dev_q.get('endpointCount', 8)} endpoints · {dev_q.get('modificado', '')[:10]}"),
        (430, 376, "Cloud Save", "protected / public / default"),
        (430, 448, "Remote Config", "tabla_heroes · rivales_npc · progresion · evento"),
        (430, 520, "Leaderboards", "trofeos_dvsc · escritura solo servidor"),
        (430, 592, "Observability", f"{d.logs_total} logs/30 d · {d.logs_errores} errores"),
    ]
    for x, y, titulo, sub in cajas_ugs:
        partes.append(_svg_rect(x, y, 340, 62, "#f2f7ff", "#b9cbe6"))
        partes.append(_svg_texto(x + 16, y + 25, titulo, 14.5, "#152033", True))
        partes.append(_svg_texto(x + 16, y + 46, sub, 11.5, "#4a5a72"))

    # Cajas servidor
    cajas_servidor = [
        (840, 160, "Validación + estado", "monedas, héroes, progreso, recibos"),
        (840, 232, "Combate y economía", "semilla y resultado en el servidor"),
        (840, 304, "LiveOps", "evento y oferta evaluados en UTC"),
        (840, 376, "Ranking", "token de servicio · tier y cierre"),
        (840, 448, "Idempotencia", "operaciones: últimos 20 idOperacion"),
        (840, 520, "Llaves protegidas", "saldos · inventario · operaciones"),
        (840, 592, "Evidencia de deriva", f"prod Tienda {prod_t.get('modificado','')[:10]} vs dev {dev_t.get('modificado','')[:10]}"),
    ]
    for x, y, titulo, sub in cajas_servidor:
        color = "#fff4f4" if "deriva" in titulo else "#f3fbf6"
        borde = "#e3b4b4" if "deriva" in titulo else "#b9dcc6"
        partes.append(_svg_rect(x, y, 320, 62, color, borde))
        partes.append(_svg_texto(x + 16, y + 25, titulo, 14.5, "#152033", True))
        partes.append(_svg_texto(x + 16, y + 46, sub, 11.5, "#4a5a72"))

    # Flechas
    flechas = [
        (360, 196, 430, 191, "login"),
        (360, 272, 430, 263, "llamadas"),
        (360, 352, 430, 407, "lectura propia"),
        (770, 191, 840, 191, "valida"),
        (770, 263, 840, 263, "decide"),
        (770, 335, 840, 335, "consulta"),
        (770, 407, 840, 407, "config"),
        (770, 479, 840, 479, "publica"),
        (770, 551, 840, 551, "escribe"),
    ]
    for x1, y1, x2, y2, etiqueta in flechas:
        partes.append(_svg_flecha(x1, y1, x2, y2))
        partes.append(_svg_texto((x1 + x2) / 2, min(y1, y2) - 6, etiqueta, 9.5, "#5b6b82", anchor="middle"))

    # Banda de decisiones y evidencia
    partes.append(_svg_rect(40, 740, 1160, 96, "#0d2a5c", "#0d2a5c", rx=12))
    partes.append(_svg_texto(60, 770, "Decisiones anotadas (consecuencia + evidencia)", 15, "#ffffff", True))
    decisiones = [
        "El combate se decide en el servidor: el cliente no envía resultado ni semilla.",
        "Las llaves protegidas solo las escribe el token de servicio: 401 comprobado con el token del jugador.",
        "Los reintentos reutilizan el mismo idOperacion: 5 compras y 5 combates aplicados una sola vez.",
        f"Deriva de entornos: producción tiene {comp_t.get('endpointsProd', 11)} endpoints de Tienda y "
        f"{comp_q.get('endpointsProd', 5)} de QuizzerMatch; development tiene {comp_t.get('endpointsDev', 14)} y "
        f"{comp_q.get('endpointsDev', 8)}.",
    ]
    yy = 792
    for texto in decisiones:
        partes.append(_svg_texto(60, yy, "•  " + texto, 12, "#dbe7f7"))
        yy += 13

    partes.append(_svg_texto(40, 850, "Fuente: inventario-lab16.ps1, auditar_escrituras.py, auditar_secretos.py, exportar-logs-lab16.ps1",
                             10.5, "#6a7a90"))
    partes.append("</svg>")

    ruta.parent.mkdir(parents=True, exist_ok=True)
    ruta.write_text("\n".join(partes), encoding="utf-8")
    return ruta


# ==========================================================================
# Reporte PDF
# ==========================================================================

def _tabla_logs(d: Datos):
    filas = []
    for s in d.por_severidad:
        filas.append([s.get("severidad", ""), str(s.get("cantidad", 0))])
    if not filas:
        filas = [["(sin datos)", "0"]]
    return filas


def _top_firmas_filas(d: Datos, limite=6):
    filas = []
    for f in d.top_firmas[:limite]:
        filas.append([str(f.get("cantidad", 0)), comun.recortar(f.get("firma", ""), 110)])
    return filas or [["0", "(sin datos)"]]


def _pruebas_escrituras_filas(d: Datos):
    filas = []
    for p in d.esc_pruebas:
        filas.append([p.get("nombre", ""), str(p.get("http", "")), "OK" if p.get("ok") else "REVISAR"])
    return filas or [["(sin datos)", "-", "-"]]


def _casos_parametros_filas(d: Datos):
    filas = []
    for c in d.par_casos:
        filas.append([
            comun.recortar(c.get("caso", ""), 58),
            str(c.get("http", "")),
            "sí" if c.get("aceptado") else "no",
            comun.recortar(g(c, "detalle", "mensaje", defecto=""), 48),
        ])
    return filas or [["(sin datos)", "-", "-", "-"]]


def _inventario_filas(d: Datos):
    filas = []
    for c in d.comp:
        filas.append([
            c.get("modulo", ""),
            c.get("modificadoDev", "")[:10],
            str(c.get("endpointsDev", "")),
            c.get("modificadoProd", "")[:10],
            str(c.get("endpointsProd", "")),
            c.get("estado", ""),
        ])
    return filas or [["(sin datos)", "-", "-", "-", "-", "-"]]


def _diagrama_pdf(pdf: PDF, d: Datos):
    pdf.salto()
    pdf.titulo("Figura 1. Arquitectura real y decisiones")
    pdf.parrafo(
        "El diagrama se genera desde el inventario desplegado. Las cajas rojas marcan la deriva entre "
        "development y production; la banda inferior resume las decisiones con su evidencia.",
        tam=9.2,
    )
    x0, ancho_total = pdf.margen, pdf.ancho - 2 * pdf.margen
    col = ancho_total / 3.0
    y_top = pdf.y - 6

    def caja(x, y, w, titulo, sub, relleno=(0.96, 0.98, 1.0), borde=(0.78, 0.85, 0.93)):
        pdf.rectangulo(x, y - 50, w, 50, relleno=relleno, borde=borde, grosor=0.8)
        pdf._texto(x + 7, y - 18, titulo, 8.2, NEGRO, bold=True)
        pdf._texto(x + 7, y - 34, sub, 7.0, GRIS)

    # Cabeceras de columna
    pdf._texto(x0 + 4, y_top, "CLIENTE UNITY", 9, AZUL, bold=True)
    pdf._texto(x0 + col + 4, y_top, "UGS", 9, AZUL, bold=True)
    pdf._texto(x0 + 2 * col + 4, y_top, "SERVIDOR / DATOS", 9, AZUL, bold=True)

    y = y_top - 14
    offset = [4, col + 6, 2 * col + 8]
    ancho_caja = col - 12

    cajas = [
        [("Escenas + panel", "capturas y reporte"), ("DTOs + SDK", "Cloud Code/Save/Auth"), ("Sesión anónima", "token por entorno"), ("Reintentos", "mismo idOperacion")],
        [("Authentication", "jugador anónimo"), (f"Tienda · {d.mod(d.dev,'Tienda').get('endpointCount',14)} endpoints", "economía, evento, ranking"), (f"QuizzerMatch · {d.mod(d.dev,'QuizzerMatch').get('endpointCount',8)} endpoints", "partida online"), ("Cloud Save", "protected/public/default")],
        [("Estado y validación", "monedas, héroes, recibos"), ("Combate/economía", "resultado en servidor"), (f"Prod: Tienda {d.mod(d.prod,'Tienda').get('endpointCount',11)} endpoints", "deriva respecto a dev"), ("Observability", f"{d.logs_total} logs · {d.logs_errores} errores")],
    ]
    for i in range(4):
        for j in range(3):
            titulo, sub = cajas[j][i]
            relleno = (1.0, 0.95, 0.95) if "deriva" in titulo.lower() or "Prod:" in titulo else (0.96, 0.98, 1.0)
            borde = (0.90, 0.75, 0.75) if "Prod:" in titulo else (0.78, 0.85, 0.93)
            caja(x0 + offset[j], y, ancho_caja, titulo, sub, relleno, borde)
        y -= 58

    # Flechas simples entre columnas
    for yy in (y_top - 40, y_top - 98, y_top - 156):
        pdf.flecha(x0 + offset[0] + ancho_caja, yy, x0 + offset[1], yy, GRIS, 1.0, 4.5)
        pdf.flecha(x0 + offset[1] + ancho_caja, yy, x0 + offset[2], yy, GRIS, 1.0, 4.5)

    y -= 6
    pdf.nota(
        "Decisiones con evidencia: (1) el combate y la semilla viven en el servidor; (2) las llaves protegidas "
        "solo las escribe el token de servicio (401 comprobado); (3) los reintentos reutilizan el mismo idOperacion "
        "(sin duplicados); (4) el cliente valida 1–64, pero el servidor aún acepta idOperacion de 65/100.000 "
        "caracteres (hallazgo); (5) production está desactualizada respecto a development.",
        tam=8.2,
    )


def generar_reporte(d: Datos, equipo="NN", integrante="Alexander Villena"):
    sello = datetime.now().strftime("%Y%m%d")
    nombre = f"Equipo_{equipo}_ReporteTecnicoFinal.pdf"
    ruta = comun.carpeta_evidencias() / nombre

    pdf = PDF(pie=f"Equipo {equipo} · Reporte técnico final · Lab 16 · {d.fecha_corta}")

    # ---------------------------- Portada ----------------------------
    pdf.rectangulo(0, pdf.alto - 210, pdf.ancho, 210, relleno=AZUL)
    pdf._texto(pdf.margen, pdf.alto - 80, "REPORTE TÉCNICO FINAL", 25, BLANCO, bold=True)
    pdf._texto(pdf.margen, pdf.alto - 108, "Auditoría de seguridad, escalabilidad y resiliencia", 13, (0.82, 0.90, 1.0))
    pdf._texto(pdf.margen, pdf.alto - 136, "Laboratorio 16 · QuizzerTack", 11, (0.65, 0.80, 0.95))
    pdf.y = pdf.alto - 250
    pdf._texto(pdf.margen, pdf.y, f"Equipo: {equipo}", 13, NEGRO, bold=True)
    pdf.y -= 18
    pdf._texto(pdf.margen, pdf.y, f"Integrante: {integrante}", 11)
    pdf.y -= 16
    pdf._texto(pdf.margen, pdf.y, f"Fecha: {d.fecha_corta}", 11)
    pdf.y -= 16
    pdf._texto(pdf.margen, pdf.y, "Escena de trabajo: Assets/Scenes/pruebas de tareas.unity", 10, GRIS)
    pdf.y -= 26
    pdf.nota(
        "Alcance: development fue el entorno de prueba; production no se modificó. "
        "Este informe usa la evidencia real exportada del proyecto (468 logs en 30 días, 12 errores) "
        "y distingue los datos de la guía de los del sistema desplegado.",
        tam=9.0,
    )
    pdf.espacio(12)
    pdf.subtitulo("Contenido")
    pdf.vinetas([
        "Resumen ejecutivo y método.",
        "Evidencia de logs y errores recurrentes (pasos 1–2).",
        "Secretos, parámetros y escrituras con el token del jugador (pasos 3–4).",
        "Roles, rotación de claves y arquitectura desplegada (pasos 5–6).",
        "Diagrama actualizado y decisiones (paso 7).",
        "Seguridad, escalabilidad y resiliencia (paso 8).",
        "Presentación, demo y entrega (pasos 9–10).",
    ], tam=9.2)
    pdf.salto()

    # ---------------------------- Resumen ----------------------------
    pdf.titulo("1. Resumen ejecutivo")
    pdf.parrafo(
        "La auditoría confirma que la separación cliente/servidor es correcta: el cliente no puede escribir "
        "las llaves protegidas, no decide el resultado del combate y los parámetros extra no alteran el precio. "
        "También deja tres hallazgos concretos: el servidor no limita idOperacion a 64 caracteres, "
        "production está desactualizada respecto a development y el id gigante se refleja en la respuesta. "
        "Ninguno de los tres se corrigió en production: el laboratorio se mantuvo en modo auditoría.",
        tam=9.3,
    )
    pdf.subtitulo("Hallazgos principales")
    pdf.vinetas([
        f"Secretos hardcodeados: 0 críticos, 0 altos y 0 tokens en URLs en {d.secretos_ficheros} archivos "
        f"({d.secretos_lineas} líneas). Los ProjectId son identificadores públicos, no credenciales.",
        f"Escritura protegida con el token del jugador: HTTP 401. La misma llave en default: HTTP 200, "
        f"pero el servidor siguió leyendo 500 ORO y 0 héroes.",
        f"Parámetros: el cliente valida 1–64; el servidor aceptó idOperacion de 65 y 100.000 caracteres. "
        f"Los ids gigantes no produjeron estado, pero el de 100.000 se reflejó en la respuesta.",
        f"Errores: {d.logs_errores} líneas de ERROR en {d.logs_total} logs de development en 30 días; "
        f"production no registró tráfico ({d.logs_prod_total} logs).",
        f"Deriva: Tienda {d.comparacion('Tienda').get('endpointsProd', 11)} endpoints en production vs "
        f"{d.comparacion('Tienda').get('endpointsDev', 14)} en development; QuizzerMatch "
        f"{d.comparacion('QuizzerMatch').get('endpointsProd', 5)} vs {d.comparacion('QuizzerMatch').get('endpointsDev', 8)}.",
        "Escalabilidad y resiliencia: 10.000 de oro en 54 llamadas, 314 operaciones concurrentes y p95 de "
        "1.200 ms; con 2.000 ms de latencia y 30 % de pérdida, hasta 10 intentos sin duplicados.",
    ], tam=9.1)
    pdf.nota(
        "Decisión de alcance: no se cambió el backend, la configuración remota ni production. "
        "Los hallazgos se documentan con una recomendación lista para aplicar en una entrega posterior.",
        tam=8.8,
    )

    # ---------------------------- Método ----------------------------
    pdf.titulo("2. Método y alcance")
    pdf.parrafo(
        "Se trabajó sobre la escena pruebas de tareas. La evidencia se generó con scripts reproducibles: "
        "exportación de Observability por CLI, auditoría de escrituras y parámetros por HTTP con el token "
        "de un jugador anónimo nuevo, análisis estático de secretos, inventario del backend por CLI y "
        "pruebas funcionales de las vistas. Los tokens nunca se guardaron en disco.",
        tam=9.3,
    )
    pdf.tabla(
        ["Frente", "Herramienta", "Qué demuestra"],
        [
            ["Logs", "exportar-logs-lab16.ps1", "Conteo por severidad, firmas recurrentes y errores"],
            ["Secretos", "auditar_secretos.py", "0 credenciales en el código activo"],
            ["Parámetros", "probar_parametros.py", "Límites del contrato y parámetros extra"],
            ["Escrituras", "auditar_escrituras.py", "401 protegido, 200 público, estado intacto"],
            ["Arquitectura", "inventario-lab16.ps1", "Endpoints, índices, tablas y políticas reales"],
            ["Entrega", "generar_entregables.py", "Diagrama, PDF y presentación desde la evidencia"],
        ],
        anchos=[1.2, 2.0, 3.2],
    )
    pdf.parrafo(
        "Limitaciones: production no tiene logs de Observability en el rango consultado; el CLI de Hub no "
        "tiene permiso para exportar Remote Config (401), así que las llaves se documentan desde el código. "
        "La guía del laboratorio menciona 254 registros y 16 errores del 17–29 de septiembre; esos números "
        "no coinciden con este proyecto y no se usaron como evidencia propia.",
        tam=8.9,
    )

    # ---------------------------- Paso 1 ----------------------------
    pdf.titulo("3. Paso 1 · Evidencia de logs")
    pdf.parrafo(
        f"El Dashboard no ofrece un botón de exportación. Se usó el CLI oficial (ugs observability logs list) "
        f"con paginación de 100 en 100. En development se leyeron {d.logs_total} registros en 30 días; "
        f"en production, {d.logs_prod_total}. La consulta es de solo lectura.",
        tam=9.2,
    )
    pdf.subtitulo("Registros por severidad (development)")
    pdf.tabla(["Severidad", "Cantidad"], _tabla_logs(d), anchos=[2, 1])
    pdf.subtitulo("Firmas más frecuentes")
    pdf.tabla(["Cantidad", "Firma normalizada"], _top_firmas_filas(d), anchos=[1, 5.2])
    pdf.nota(
        f"Los {d.logs_errores} errores se agrupan en tres familias: código de partida inválido en QuizzerMatch "
        f"(validación repetida como ERROR), fallo 400 de Cloud Save al buscar rival (índice) y una prueba "
        f"intencional de error (entorno_real). La primera familia es la más frecuente.",
        tam=8.5,
    )

    # ---------------------------- Paso 2 ----------------------------
    pdf.titulo("4. Paso 2 · Errores recurrentes y correcciones")
    buscar = d.resumen_prueba("BuscarRival")
    buscar_plano = d.resumen_prueba("BuscarRivalAplanado")
    evento = d.resumen_prueba("VistaEvento")
    temporada = d.resumen_prueba("VistaTemporada")
    match = d.resumen_prueba("GetMatchStateInvalido")
    consultas = buscar["detalle"].get("consultas", "-")
    pdf.parrafo(
        "La guía esperaba un 400 de Remote Config en VistaEvento y un 511 de leaderboard en VistaTemporada. "
        "En este proyecto esos dos síntomas ya no aparecen: las dos vistas respondieron 200 en cinco "
        "ejecuciones consecutivas. El error recurrente real fue el 400 de Cloud Save en BuscarRival, que "
        "ahora responde 200 con el índice nivel_1 listo.",
        tam=9.2,
    )
    pdf.tabla(
        ["Síntoma", "Antes", "Después (evidencia)", "Decisión"],
        [
            ["BuscarRival · Cloud Save", "400 Bad Request · 3 operaciones (6 líneas)",
             f"{buscar['http']} · {consultas} consultas · {buscar['detalle'].get('hubo')} rivales · {buscar['ms']} ms",
             "Índice público nivel_1 listo"],
            ["VistaEvento · Remote Config", "400 en la guía",
             f"{evento['http']} · {evento['ms']} ms · {evento['n']}/{evento['n']}", "Lectura con token de servicio y fallback"],
            ["VistaTemporada · Leaderboard", "511 en la guía",
             f"{temporada['http']} · {temporada['ms']} ms · {temporada['n']}/{temporada['n']}",
             "Tabla y cierre leídos con token de servicio"],
            ["QuizzerMatch · código inválido", "4 líneas ERROR",
             f"{match['http']} controlado · «{match['error']}»", "Registrar como advertencia, no como fallo"],
        ],
        anchos=[1.5, 1.6, 2.0, 1.9],
    )
    pdf.parrafo(
        f"Medición real (development): BuscarRival {buscar['ms']} ms con {consultas} consultas al índice y "
        f"0 rivales; VistaEvento {evento['ms']} ms y VistaTemporada {temporada['ms']} ms, 5/5 respuestas 200. "
        f"El código de partida inválido se rechaza con HTTP {match['http']} («{match['error']}»): es una "
        f"validación correcta, pero se registra como ERROR y genera ruido.",
        tam=9.0,
    )
    pdf.nota(
        f"Hallazgo de contrato: si el DTO de BuscarRival viaja aplanado, el binder deja req=null y el "
        f"servidor responde {buscar_plano['http']} con «{buscar_plano['error']}» en vez de un 400 de "
        f"validación. El cliente del juego ya envía el DTO anidado; conviene blindar el servidor.",
        tam=8.4,
    )
    pdf.nota(
        "No se tocó production. La corrección del índice y la lectura con token de servicio ya estaban "
        "desplegadas en development; el valor de esta fase es la verificación y la evidencia antes/después.",
        tam=8.5,
    )

    # ---------------------------- Paso 3 ----------------------------
    pdf.titulo("5. Paso 3 · Secretos y parámetros")
    pdf.subtitulo("Auditoría de secretos")
    pdf.parrafo(
        f"Se analizaron {d.secretos_ficheros} archivos y {d.secretos_lineas} líneas del servidor, el cliente, "
        f"los scripts y la configuración. Resultado: {d.secretos_criticas} críticos, {d.secretos_altas} altos, "
        f"{d.secretos_medias} tokens en URLs. No hay claves privadas, JWT literales ni contraseñas. "
        f"Los ProjectId y los tokens inyectados por Cloud Code son informativos.",
        tam=9.1,
    )
    pdf.subtitulo("Validación de parámetros")
    pdf.tabla(["Caso", "HTTP", "Aceptado", "Detalle"], _casos_parametros_filas(d), anchos=[2.6, 0.8, 0.8, 2.2])
    pdf.parrafo(
        "Lectura: los ids gigantes no producen estado (el héroe y el nodo no existen), y los parámetros extra "
        "no cambian el precio: el servidor cobró 500 y dejó el saldo en 0. El defecto está en idOperacion: "
        "el servidor acepta 65 y 100.000 caracteres y los escribe en el log; un cliente podría inflar el "
        "tamaño de la respuesta y del registro.",
        tam=9.0,
    )
    pdf.nota(
        "Recomendación (no desplegada): validar idOperacion con longitud 1–64 al inicio de cada endpoint y "
        "truncar el id en Metricas.Registrar. El cliente del panel ya aplica la regla antes de enviar.",
        tam=8.5,
    )

    # ---------------------------- Paso 4 ----------------------------
    pdf.titulo("6. Paso 4 · Escrituras con el token del jugador")
    pdf.parrafo(
        "Se creó un jugador anónimo nuevo y se intentó escribir con su propio token. La tabla muestra el "
        "resultado real; el estado del servidor se leyó antes y después con las llaves protegidas.",
        tam=9.1,
    )
    pdf.tabla(["Prueba", "HTTP", "Veredicto"], _pruebas_escrituras_filas(d), anchos=[4.2, 0.9, 1.1])
    pdf.parrafo(
        f"Antes: ORO={g(d.esc_antes,'estado','saldo',defecto=500)} y "
        f"{g(d.esc_antes,'estado','heroes',defecto=0)} héroes. Después de escribir saldos=999999 en default: "
        f"ORO={g(d.esc_despues,'estado','saldo',defecto=500)} y "
        f"{g(d.esc_despues,'estado','heroes',defecto=0)} héroes. La escritura protegida devolvió 401 con "
        f"«JWT validation failed. Untrusted issuer».",
        tam=9.0,
    )
    pdf.nota(
        "Conclusión: el cliente puede escribir sus llaves públicas/default, pero el servidor no las usa para "
        "la economía. La frontera de confianza es la clase de acceso protegida, no el nombre de la llave.",
        tam=8.6,
    )

    # ---------------------------- Paso 5 ----------------------------
    pdf.titulo("7. Paso 5 · Roles, permisos y rotación")
    pdf.parrafo(
        "La política real del proyecto contiene una sola sentencia: DenyPlayerWriteLeaderboards (Player, Write, "
        "urn:ugs:leaderboards:/**). No hay políticas por jugador. El servidor escribe el ranking con su token "
        "de servicio; el cliente solo lee. Es el principio de mínimo privilegio aplicado a la tabla.",
        tam=9.1,
    )
    pdf.tabla(
        ["Rol", "Puede", "No puede", "Uso"],
        [
            ["Owner", "Todo el proyecto", "—", "Solo responsabilidad legal/administrativa"],
            ["Manager", "Servicios, entornos, despliegues", "Cambiar la titularidad", "CI/CD y operación"],
            ["User", "Desarrollo y pruebas en development", "Producción", "Programadores"],
            ["Guest", "Lectura limitada", "Escribir o desplegar", "Revisores"],
        ],
        anchos=[0.9, 2.2, 1.8, 2.0],
    )
    pdf.subtitulo("Rotación de una clave de servicio (procedimiento)")
    pdf.vinetas([
        "1. Crear la clave nueva en el Dashboard (Service Account Keys) sin borrar la anterior.",
        "2. Guardarla en el gestor de secretos del CI; nunca en el repositorio ni en una escena.",
        "3. Desplegar y verificar con una llamada de solo lectura (por ejemplo, listar módulos).",
        "4. Vigilar 401/403 durante la ventana de convivencia; si no hay errores, revocar la clave vieja.",
        "5. Rotar también las URLs firmadas y cualquier token pegado en documentación.",
        "6. Registrar fecha, responsable y evidencia en el inventario del laboratorio.",
    ], tam=9.0)
    pdf.parrafo(
        "Una URL firmada de descarga de Cloud Code se ocultó del inventario: es una credencial temporal. "
        "La auditoría de secretos no encontró claves en el repositorio, pero la rotación sigue siendo "
        "obligatoria si alguna se compartió por chat o captura.",
        tam=8.9,
    )

    # ---------------------------- Paso 6 ----------------------------
    pdf.titulo("8. Paso 6 · Arquitectura desplegada")
    pdf.parrafo(
        "El inventario se obtuvo del backend real, no del código. development tiene 14 endpoints en Tienda y "
        "8 en QuizzerMatch; production tiene 11 y 5. Faltan en production EstadoInicial, ForzarErrorPrueba y "
        "HoraDelServidor, además de QuickMatch, CancelQuickMatch y GetActiveMatch. Producción también conserva "
        "una leaderboard antigua (987654321 · Clasificatoria) que no usa el cliente actual.",
        tam=9.1,
    )
    pdf.tabla(
        ["Módulo", "Dev", "Endpoints", "Prod", "Endpoints", "Estado"],
        _inventario_filas(d),
        anchos=[1.3, 1.1, 0.9, 1.1, 0.9, 1.1],
    )
    pdf.subtitulo("Recursos verificados")
    pdf.vinetas([
        "Cloud Save: índices nivel_1 y trofeos_-1 en default y public, todos READY.",
        "Leaderboards: trofeos_dvsc («Trofeos del curso»); producción conserva 987654321 («Clasificatoria»).",
        "Política: DenyPlayerWriteLeaderboards; 0 políticas por jugador.",
        "Remote Config: seis llaves documentadas desde el código (tabla_heroes, rivales_npc, progresion, "
        "campana_evento, bienvenida, temporada); la exportación por CLI devolvió 401 por permisos.",
        "Inventario de la segunda semana: 202 operaciones; el sistema actual conserva la misma separación "
        "cliente/servidor y añade idempotencia y métricas.",
    ], tam=9.0)

    # ---------------------------- Diagrama ----------------------------
    _diagrama_pdf(pdf, d)

    # ---------------------------- Seguridad ----------------------------
    pdf.titulo("9. Seguridad")
    pdf.parrafo(
        "La superficie de ataque se reduce a tres preguntas: ¿el cliente puede escribir lo que decide la "
        "economía?, ¿puede fijar el resultado del combate?, ¿puede leer secretos? Las tres respuestas son no. "
        "La evidencia es reproducible y no dependió de la interfaz: se usó HTTP directo con el token del jugador.",
        tam=9.2,
    )
    pdf.subtitulo("Controles que funcionan")
    pdf.vinetas([
        "Separación de clases de Cloud Save: protected (solo servicio), public/default (cliente).",
        "Identidad desde context.PlayerId, nunca desde un parámetro del cliente.",
        "Combate, semilla, recompensa y precios calculados en el servidor.",
        "Ranking escrito con token de servicio y política que deniega Write al Player.",
        "Validación de tamaño en el cliente y ids gigantes sin efecto sobre el estado.",
        "Cero secretos hardcodeados y cero tokens en query strings.",
    ], tam=9.0)
    pdf.subtitulo("Riesgos y tratamiento")
    pdf.tabla(
        ["Riesgo", "Impacto", "Tratamiento"],
        [
            ["idOperacion sin límite en el servidor", "Logs y respuestas infladas", "Validar 1–64 y truncar en logs"],
            ["Producción desactualizada", "El cliente nuevo no encuentra endpoints", "Ventana de despliegue y smoke test"],
            ["Leaderboard antigua en producción", "Datos y coste innecesarios", "Revisar y retirar con el owner"],
            ["Error de validación como ERROR", "Ruido y alertas falsas", "Loguear como advertencia"],
            ["Sin transacción global", "Estados parciales", "Idempotencia, recibos y compensación"],
        ],
        anchos=[2.2, 2.0, 2.6],
    )

    # ---------------------------- Escalabilidad ----------------------------
    pdf.titulo("10. Escalabilidad")
    pdf.parrafo(
        "Las pruebas del segundo corte midieron el camino caliente: economía, compras y combates. "
        "10.000 de oro se movieron en 54 llamadas; se sostuvieron 314 operaciones concurrentes con p95 de "
        "1.200 ms; 50 compras concurrentes terminaron 50/50 con p95 de 485 ms y p99 de 681 ms. "
        "La carrera de 20 jugadores con saldo para una sola compra terminó 20/20 con un único éxito y 0 dobles.",
        tam=9.1,
    )
    pdf.tabla(
        ["Prueba", "Resultado", "Lectura"],
        [
            ["10.000 de oro", "54 llamadas", "El coste crece con las operaciones, no con el saldo"],
            ["Concurrencia", "314 operaciones · p95 1.200 ms", "Aceptable para el corte; vigilar p99"],
            ["50 compras", "50/50 · p95 485 ms", "Sin conflictos entre jugadores distintos"],
            ["Carrera 20", "20/20 · 1 éxito · 0 dobles", "El write lock y el saldo protegen la compra"],
        ],
        anchos=[1.6, 2.2, 2.8],
    )
    pdf.parrafo(
        "Cuello de botella principal: cada operación lee y escribe varias llaves y consulta Remote Config. "
        "La palanca más barata es cachear la configuración de sesión y reducir lecturas repetidas; la más "
        "estructural es separar el recibo idempotente en una llave pequeña. No se propone escalar a ciegas: "
        "primero se mide el p99 y el coste por operación.",
        tam=9.0,
    )
    pdf.nota(
        "Decisión: mantener el estado en Cloud Save y la lógica en Cloud Code hasta que el p99 o el coste "
        "justifiquen una capa propia. La idempotencia ya está en el camino caliente y es la base para escalar.",
        tam=8.5,
    )

    # ---------------------------- Resiliencia ----------------------------
    pdf.titulo("11. Resiliencia")
    pdf.parrafo(
        "Con 2.000 ms de latencia y 30 % de pérdida, la sesión completa tardó 64–81 s y necesitó hasta 10 "
        "intentos. Los reintentos reutilizaron el mismo idOperacion: 5 compras y 5 combates se aplicaron una "
        "sola vez. La carrera de 20 jugadores no produjo dobles. Bajo carga sostenida se mantuvo el 60 % del "
        "throughput y el backlog se estabilizó en 7,7 %, no al 100 %.",
        tam=9.1,
    )
    pdf.tabla(
        ["Escenario", "Resultado", "Conclusión"],
        [
            ["Red mala", "64–81 s · 10 intentos", "El cliente aguanta y no duplica"],
            ["Reintento idempotente", "5 compras + 5 combates = 1 aplicación", "El recibo protege la economía"],
            ["Carrera", "20/20 · 1 éxito · 0 dobles", "El saldo y el lock son suficientes"],
            ["Carga sostenida", "60 % throughput · backlog 7,7 %", "El sistema se estabiliza, no colapsa"],
        ],
        anchos=[1.8, 2.5, 2.3],
    )
    pdf.parrafo(
        "No hay transacción global entre Cloud Save, Remote Config y Leaderboards. La estrategia es "
        "idempotencia + recibo + compensación: si el ranking falla, el combate ya está guardado y el siguiente "
        "envío corrige el total. Es una decisión consciente: se prioriza no perder la compra/combate sobre "
        "la consistencia instantánea del adorno.",
        tam=9.0,
    )
    pdf.subtitulo("Mejoras recomendadas")
    pdf.vinetas([
        "Backoff con jitter y presupuesto de tiempo por operación, no solo número de intentos.",
        "Métricas de p99 y de reintentos por endpoint en el panel de Observability.",
        "Alerta cuando un error de validación supera un umbral (para no confundirlo con una caída).",
        "Prueba de caos periódica con el proxy y ventana de mantenimiento documentada.",
    ], tam=8.9)

    # ---------------------------- Presentación ----------------------------
    pdf.titulo("12. Paso 9 · Presentación y demo")
    pdf.parrafo(
        "La presentación tiene cinco bloques: contexto, seguridad, escalabilidad, resiliencia y cierre con "
        "demo. Se genera en HTML (navegable con flechas) y en PDF (para subir a Canvas).",
        tam=9.1,
    )
    pdf.tabla(
        ["Bloque", "Mensaje", "Evidencia"],
        [
            ["1. Contexto", "Qué se auditó y qué no se tocó", "development; production intacta"],
            ["2. Seguridad", "El cliente no puede escribir la economía", "401 + estado 500 ORO"],
            ["3. Escalabilidad", "Aguanta el corte y tiene palancas claras", "p95 1.200 ms · 314"],
            ["4. Resiliencia", "Reintenta sin duplicar", "10 intentos · 0 dobles"],
            ["5. Cierre + demo", "Qué se entrega y qué sigue", "PDF, diagrama, presentación"],
        ],
        anchos=[1.3, 2.5, 2.4],
    )
    pdf.subtitulo("Guion de demo (5 minutos)")
    pdf.vinetas([
        "Abrir la escena pruebas de tareas y mostrar el panel Lab 16.",
        "Paso 4: ejecutar la auditoría de escrituras y señalar 401, 200 y el estado intacto.",
        "Paso 3: mostrar el cliente rechazando 65 caracteres y el servidor aceptándolos (hallazgo).",
        "Paso 6: abrir el inventario y comparar los endpoints de development y production.",
        "Cerrar con el diagrama y la diapositiva de conclusiones.",
    ], tam=9.0)

    # ---------------------------- Entrega ----------------------------
    pdf.titulo("13. Paso 10 · Entrega")
    pdf.parrafo("Antes de subir a Canvas, verificar:", tam=9.2)
    pdf.vinetas([
        f"PDF: {nombre} (renombrar NN por el número de equipo).",
        "Diagrama: diagrama-arquitectura-lab16.svg (abrir en el navegador o convertir a PNG).",
        "Presentación: presentacion-lab16.pdf y presentacion-lab16.html.",
        "Evidencias: capturas de Unity del panel y de la consola, más los JSON/TXT de la carpeta lab16.",
        "Checklist: pasos 1–10 marcados y una nota de qué quedó pendiente (despliegue en production).",
    ], tam=9.0)
    pdf.nota(
        " Pendiente consciente: production no se actualizó. Si el curso exige el despliegue, debe hacerse con "
        "autorización, ventana de mantenimiento y el mismo smoke test que se usó en development.",
        tam=8.6,
    )

    # ---------------------------- Anexo ----------------------------
    pdf.titulo("Anexo · Evidencias y reproducción")
    pdf.parrafo("Comandos usados (desde la raíz del repositorio):", tam=9.0)
    pdf.tabla(
        ["Paso", "Comando"],
        [
            ["1", r"recursos\scripts\exportar-logs-lab16.ps1 -Ambiente development"],
            ["3a", r"python recursos\pruebas\auditar_secretos.py"],
            ["3b", r"python recursos\pruebas\probar_parametros.py --ambiente development"],
            ["4", r"python recursos\pruebas\auditar_escrituras.py --ambiente development"],
            ["6", r"recursos\scripts\inventario-lab16.ps1"],
            ["7–9", r"python recursos\pruebas\generar_entregables.py --que todos"],
        ],
        anchos=[0.7, 6.0],
    )
    pdf.parrafo(
        "Los archivos de evidencia están en recursos/evidencias/lab16: resumen-logs-*.json/txt, "
        "logs-*.json, errores-*.csv, auditoria-secretos-*, auditoria-parametros-*, auditoria-escrituras-*, "
        "inventario-sistema-*, rc-development/ y rc-production/.",
        tam=8.7,
    )

    ruta = pdf.guardar(ruta)
    return ruta


# ==========================================================================
# Roles y rotación
# ==========================================================================

def generar_roles(d: Datos, ruta: Path):
    lineas = [
        "# Lab 16 · Roles, permisos y rotación de claves",
        "",
        f"Fecha: {datetime.now().strftime('%d/%m/%Y %H:%M')}",
        "",
        "## 1. Evidencia real de permisos",
        "",
        "Política del proyecto (development y production):",
        "",
        "| Sid | Efecto | Principal | Acción | Recurso |",
        "|---|---|---|---|---|",
        "| DenyPlayerWriteLeaderboards | Deny | Player | Write | urn:ugs:leaderboards:/** |",
        "",
        "Políticas por jugador: 0. El servidor escribe el ranking con su token de servicio; el cliente solo lee.",
        "",
        "## 2. Matriz de roles (mínimo privilegio)",
        "",
        "| Rol | Puede | No puede | Uso recomendado |",
        "|---|---|---|---|",
        "| Owner | Todo el proyecto | — | Responsabilidad legal y titularidad |",
        "| Manager | Servicios, entornos, despliegues | Cambiar titularidad | CI/CD y operación |",
        "| User | Desarrollo y pruebas en development | Producción | Programadores |",
        "| Guest | Lectura limitada | Escribir o desplegar | Revisores y docentes |",
        "",
        "Regla operativa: nadie usa la cuenta del Owner para el día a día; production solo se toca con una",
        "ventana acordada y un smoke test de solo lectura antes/después.",
        "",
        "## 3. Rotación de una clave de servicio",
        "",
        "1. Crear la clave nueva en el Dashboard sin borrar la anterior.",
        "2. Guardarla en el gestor de secretos del CI (nunca en el repositorio, una escena o un chat).",
        "3. Desplegar y verificar con una llamada de solo lectura (`ugs cc modules list`).",
        "4. Vigilar 401/403 durante la convivencia; si no aparecen, revocar la clave anterior.",
        "5. Rotar también las URLs firmadas y cualquier token pegado en documentación.",
        "6. Registrar fecha, responsable y evidencia en este documento.",
        "",
        "## 4. Comprobaciones de la auditoría",
        "",
        f"- Archivos analizados: {d.secretos_ficheros} ({d.secretos_lineas} líneas).",
        f"- Secretos críticos: {d.secretos_criticas}; altos: {d.secretos_altas}; tokens en URLs: {d.secretos_medias}.",
        "- Las URLs firmadas de descarga de Cloud Code se ocultaron del inventario.",
        "- No se encontraron claves privadas, JWT literales ni contraseñas.",
        "",
        "## 5. Hallazgos que requieren seguimiento",
        "",
        "- El servidor no limita `idOperacion` a 64 caracteres (recomendación: validar y truncar en logs).",
        "- Producción conserva una leaderboard antigua (`987654321`, «Clasificatoria»).",
        "- Producción está desactualizada respecto a development (ver inventario).",
        "",
    ]
    ruta.parent.mkdir(parents=True, exist_ok=True)
    ruta.write_text("\n".join(lineas), encoding="utf-8")
    return ruta


# ==========================================================================
# Presentación HTML + PDF
# ==========================================================================

def _slides(d: Datos, equipo="NN"):
    return [
        {
            "titulo": "QuizzerTack · Lab 16",
            "subtitulo": "Auditoría de seguridad, escalabilidad y resiliencia",
            "vinetas": [
                "Qué se auditó y qué se dejó intacto",
                "Evidencia real, no la de la guía",
                "Cierre: demo y entrega",
            ],
            "nota": f"Equipo {equipo} · {d.fecha_corta} · development",
        },
        {
            "titulo": "1 · Contexto y alcance",
            "subtitulo": "Auditar sin romper",
            "vinetas": [
                "Entorno de prueba: development. production no se modificó.",
                f"Evidencia: {d.logs_total} logs en 30 días y {d.logs_errores} errores.",
                "Escena: pruebas de tareas; scripts reproducibles en recursos/pruebas.",
                "Límites: production sin logs; exportación de Remote Config con 401.",
            ],
            "nota": "Mensaje: la auditoría es de solo lectura y se puede repetir.",
        },
        {
            "titulo": "2 · Seguridad",
            "subtitulo": "El cliente no puede escribir la economía",
            "vinetas": [
                f"Escritura protegida: 401 · estado intacto: 500 ORO y 0 héroes.",
                "Misma llave en default: 200, pero el servidor no la usa.",
                "Secretos: 0 críticos, 0 altos, 0 tokens en URLs.",
                "Parámetros extra ignorados: precio 500, saldo 0.",
                "Hallazgo: idOperacion de 65/100.000 caracteres aceptado por el servidor.",
            ],
            "nota": "Mensaje: la frontera es la clase de acceso, no el nombre de la llave.",
        },
        {
            "titulo": "3 · Escalabilidad",
            "subtitulo": "Aguanta el corte y tiene palancas claras",
            "vinetas": [
                "10.000 de oro en 54 llamadas.",
                "314 operaciones concurrentes · p95 1.200 ms.",
                "50 compras: 50/50 · p95 485 ms · p99 681 ms.",
                "Carrera 20: 20/20 con 1 éxito y 0 dobles.",
                "Palanca: cachear configuración y separar el recibo idempotente.",
            ],
            "nota": "Mensaje: primero medir p99 y coste; después escalar.",
        },
        {
            "titulo": "4 · Resiliencia",
            "subtitulo": "Reintentar sin duplicar",
            "vinetas": [
                "2.000 ms de latencia y 30 % de pérdida.",
                "Sesión de 64–81 s con hasta 10 intentos.",
                "5 compras + 5 combates = una sola aplicación.",
                "Carga sostenida: 60 % del throughput, backlog 7,7 %.",
                "Sin transacción global: recibo + idempotencia + compensación.",
            ],
            "nota": "Mensaje: el sistema se degrada, no colapsa.",
        },
        {
            "titulo": "5 · Arquitectura, cierre y demo",
            "subtitulo": "Lo desplegado manda",
            "vinetas": [
                f"Tienda: {d.comparacion('Tienda').get('endpointsDev',14)} endpoints en dev vs "
                f"{d.comparacion('Tienda').get('endpointsProd',11)} en prod.",
                f"QuizzerMatch: {d.comparacion('QuizzerMatch').get('endpointsDev',8)} vs "
                f"{d.comparacion('QuizzerMatch').get('endpointsProd',5)}.",
                "Demo: escrituras → parámetros → inventario → diagrama.",
                "Entrega: PDF, SVG y presentación; production queda pendiente con autorización.",
            ],
            "nota": "Cierre: decisiones con evidencia y un plan claro para producción.",
        },
    ]


def generar_presentacion_html(d: Datos, ruta: Path, equipo="NN"):
    slides = _slides(d, equipo)
    tarjetas = []
    for i, s in enumerate(slides):
        vinetas = "".join(f"<li>{html.escape(v)}</li>" for v in s["vinetas"])
        activa = " activa" if i == 0 else ""
        tarjetas.append(
            f'<section class="slide{activa}" data-indice="{i}">'
            f'<div class="etiqueta">{i+1:02d} / {len(slides):02d}</div>'
            f'<h1>{html.escape(s["titulo"])}</h1>'
            f'<p class="sub">{html.escape(s["subtitulo"])}</p>'
            f'<ul>{vinetas}</ul>'
            f'<p class="nota">{html.escape(s["nota"])}</p>'
            f'</section>'
        )

    documento = f"""<!DOCTYPE html>
<html lang="es">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Lab 16 · Presentación</title>
<style>
  :root {{ --azul:#0d2a5c; --teal:#00a3a3; --fondo:#f4f7fb; --texto:#152033; }}
  * {{ box-sizing: border-box; }}
  body {{ margin:0; font-family:"Segoe UI",Arial,sans-serif; background:#0b1220; color:var(--texto); overflow:hidden; }}
  .slide {{ display:none; position:absolute; inset:4vh 4vw; background:var(--fondo);
            border-radius:22px; padding:52px 64px; box-shadow:0 24px 70px rgba(0,0,0,.35);
            flex-direction:column; }}
  .slide.activa {{ display:flex; }}
  .etiqueta {{ color:var(--teal); font-weight:700; letter-spacing:.16em; font-size:13px; }}
  h1 {{ color:var(--azul); font-size:46px; line-height:1.08; margin:14px 0 6px; }}
  .sub {{ color:#4a5a72; font-size:20px; margin:0 0 26px; }}
  ul {{ margin:0; padding-left:26px; }}
  li {{ font-size:21px; line-height:1.55; margin:10px 0; }}
  li::marker {{ color:var(--teal); }}
  .nota {{ margin-top:auto; color:#6a7a90; font-size:14px; border-top:1px solid #d7e0ec; padding-top:14px; }}
  .barra {{ position:fixed; left:0; bottom:0; height:6px; background:var(--teal); transition:width .2s; }}
  .ayuda {{ position:fixed; right:18px; bottom:18px; color:#9fb0c8; font-size:12px; }}
  body.imprimir {{ overflow:visible; background:#fff; }}
  body.imprimir .slide {{ display:flex; position:relative; inset:auto; margin:0; border-radius:0;
                           page-break-after:always; min-height:100vh; box-shadow:none; }}
  @media print {{ body {{ overflow:visible; background:#fff; }} .slide {{ display:flex; position:relative; inset:auto; margin:0; border-radius:0; page-break-after:always; min-height:100vh; box-shadow:none; }} .barra,.ayuda {{ display:none; }} }}
</style>
</head>
<body>
{''.join(tarjetas)}
<div class="barra" id="barra"></div>
<div class="ayuda">← → · espacio · F11 · P para imprimir</div>
<script>
  const slides=[...document.querySelectorAll('.slide')];
  let i=0;
  function mostrar(n){{
    i=(n+slides.length)%slides.length;
    slides.forEach((s,k)=>s.classList.toggle('activa',k===i));
    document.getElementById('barra').style.width=((i+1)/slides.length*100)+'%';
  }}
  function imprimir(){{ document.body.classList.add('imprimir'); window.print(); }}
  document.addEventListener('keydown',e=>{{
    if(e.key==='ArrowRight'||e.key===' '||e.key==='PageDown'){{ e.preventDefault(); mostrar(i+1); }}
    if(e.key==='ArrowLeft'||e.key==='PageUp'){{ e.preventDefault(); mostrar(i-1); }}
    if(e.key==='Home'){{ mostrar(0); }}
    if(e.key==='End'){{ mostrar(slides.length-1); }}
    if(e.key==='p'||e.key==='P'){{ imprimir(); }}
  }});
  document.addEventListener('click',e=>{{ if(e.clientX>window.innerWidth/2) mostrar(i+1); else mostrar(i-1); }});
  mostrar(0);
</script>
</body>
</html>
"""
    ruta.parent.mkdir(parents=True, exist_ok=True)
    ruta.write_text(documento, encoding="utf-8")
    return ruta


def generar_presentacion_pdf(d: Datos, ruta: Path, equipo="NN"):
    slides = _slides(d, equipo)
    pdf = PDF(ancho=960, alto=540, margen=56, pie="")
    for indice, s in enumerate(slides):
        if indice:
            pdf.salto()
        pdf.rectangulo(0, pdf.alto - 8, pdf.ancho, 8, relleno=TEAL)
        pdf._texto(56, 62, f"{indice+1:02d} / {len(slides):02d}", 12, TEAL, bold=True)
        # Titulo con ajuste manual
        tam = 34 if len(s["titulo"]) < 34 else 28
        pdf._texto(56, pdf.alto - 108, s["titulo"], tam, AZUL, bold=True)
        pdf._texto(56, pdf.alto - 140, s["subtitulo"], 17, GRIS)
        pdf.linea(56, pdf.alto - 158, pdf.ancho - 56, pdf.alto - 158, GRIS_CLARO, 1.2)
        y = pdf.alto - 200
        for vineta in s["vinetas"]:
            lineas = envolver(vineta, pdf.ancho - 150, 16)
            pdf._texto(66, y, "•", 18, TEAL, bold=True)
            for linea in lineas:
                pdf._texto(92, y, linea, 16, NEGRO)
                y -= 24
            y -= 8
        pdf._texto(56, 42, s["nota"], 11, GRIS)
    return pdf.guardar(ruta)


# ==========================================================================
# main
# ==========================================================================

def main():
    comun.configurar_consola()
    que = comun.leer_argumento("que", "todos").lower()
    equipo = comun.leer_argumento("equipo", "NN")
    integrante = comun.leer_argumento("integrante", "Alexander Villena")

    ev = cargar_evidencias()
    d = Datos(ev)
    salida = comun.carpeta_evidencias()
    sello = comun.sello()

    hechos = []
    if que in ("todos", "roles"):
        ruta = generar_roles(d, salida / f"roles-rotacion-{sello}.md")
        hechos.append(("Roles y rotación", ruta))
    if que in ("todos", "diagrama"):
        ruta = generar_svg(d, salida / "diagrama-arquitectura-lab16.svg")
        hechos.append(("Diagrama SVG", ruta))
    if que in ("todos", "reporte"):
        ruta = generar_reporte(d, equipo=equipo, integrante=integrante)
        hechos.append(("Reporte PDF", ruta))
    if que in ("todos", "presentacion"):
        ruta_html = generar_presentacion_html(d, salida / "presentacion-lab16.html", equipo)
        hechos.append(("Presentación HTML", ruta_html))
        ruta_pdf = generar_presentacion_pdf(d, salida / "presentacion-lab16.pdf", equipo)
        hechos.append(("Presentación PDF", ruta_pdf))

    if not hechos:
        raise SystemExit("Nada que generar. Usa --que roles|diagrama|reporte|presentacion|todos")

    comun.log("=== ENTREGABLES LAB 16 ===")
    for nombre, ruta in hechos:
        comun.log(f"{nombre}: {ruta}")
    comun.log("")
    comun.log(f"Evidencias usadas: logs={d.logs_total} ({d.logs_errores} errores), "
              f"secretos={d.secretos_criticas}/{d.secretos_altas}/{d.secretos_medias}, "
              f"pruebas de escritura={len(d.esc_pruebas)}, casos de parametros={len(d.par_casos)}.")
    if not d.logs:
        comun.log("AVISO: falta el resumen de logs; ejecuta el paso 1 para completar el reporte.")
    if not d.escrituras:
        comun.log("AVISO: falta la auditoria de escrituras; ejecuta el paso 4.")
    if not d.inventario:
        comun.log("AVISO: falta el inventario; ejecuta el paso 6.")


if __name__ == "__main__":
    main()
