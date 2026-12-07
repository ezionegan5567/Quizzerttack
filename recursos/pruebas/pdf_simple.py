#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Generador de PDF minimo (sin dependencias) para el reporte y las diapositivas
del Lab 16. Soporta texto, vinetas, tablas, notas, lineas, cajas y flechas.

No pretende ser un motor tipografico: usa Helvetica con WinAnsiEncoding
(acentos y signos de apertura incluidos) y paginacion automatica.
"""

from __future__ import annotations

from pathlib import Path

ANCHO_A4 = 595.28
ALTO_A4 = 841.89

NEGRO = (0.10, 0.12, 0.16)
GRIS = (0.42, 0.46, 0.52)
GRIS_CLARO = (0.90, 0.92, 0.95)
AZUL = (0.07, 0.20, 0.42)
TEAL = (0.00, 0.52, 0.52)
VERDE = (0.05, 0.45, 0.25)
ROJO = (0.70, 0.15, 0.15)
AMBAR = (0.85, 0.58, 0.05)
BLANCO = (1.0, 1.0, 1.0)


def _rgb(color):
    return f"{color[0]:.3f} {color[1]:.3f} {color[2]:.3f}"


def _pdf_texto(texto: str) -> bytes:
    datos = str(texto).encode("cp1252", "replace")
    datos = datos.replace(b"\\", b"\\\\").replace(b"(", b"\\(").replace(b")", b"\\)")
    datos = datos.replace(b"\r", b" ").replace(b"\n", b" ")
    return datos


def ancho_texto(texto: str, tam: float, bold: bool = False) -> float:
    # Aproximacion suficiente para envolver lineas y alinear a la derecha.
    factor = 0.535 if bold else 0.505
    return len(str(texto)) * tam * factor


def envolver(texto: str, ancho: float, tam: float, bold: bool = False):
    lineas = []
    for parrafo in str(texto).split("\n"):
        palabras = parrafo.split()
        if not palabras:
            lineas.append("")
            continue
        actual = ""
        for palabra in palabras:
            prueba = (actual + " " + palabra).strip()
            if not actual or ancho_texto(prueba, tam, bold) <= ancho:
                actual = prueba
            else:
                lineas.append(actual)
                actual = palabra
        if actual:
            lineas.append(actual)
    return lineas or [""]


class PDF:
    def __init__(self, ancho=ANCHO_A4, alto=ALTO_A4, margen=48, pie="Equipo NN · Reporte tecnico final · Lab 16"):
        self.ancho = ancho
        self.alto = alto
        self.margen = margen
        self.pie = pie
        self.paginas = []
        self.actual = []
        self.y = alto - margen

    # ------------------------------------------------------------------
    # primitivas
    # ------------------------------------------------------------------
    def _cmd(self, texto: str):
        self.actual.append(texto.encode("ascii"))

    def _texto(self, x, y, texto, tam=10, color=NEGRO, bold=False, italic=False, anchor="left"):
        fuente = "F2" if bold else ("F3" if italic else "F1")
        if anchor in ("right", "center"):
            w = ancho_texto(texto, tam, bold)
            x = x - w if anchor == "right" else x - w / 2.0
        self.actual.append(
            b"BT /" + fuente.encode() + b" " + f"{tam:.2f}".encode() + b" Tf "
            + _rgb(color).encode() + b" rg 1 0 0 1 " + f"{x:.2f} {y:.2f}".encode()
            + b" Tm (" + _pdf_texto(texto) + b") Tj ET"
        )

    def rectangulo(self, x, y, w, h, relleno=None, borde=None, grosor=0.8):
        if relleno:
            self._cmd(f"{_rgb(relleno)} rg {x:.2f} {y:.2f} {w:.2f} {h:.2f} re f")
        if borde:
            self._cmd(f"{_rgb(borde)} RG {grosor:.2f} w {x:.2f} {y:.2f} {w:.2f} {h:.2f} re S")

    def linea(self, x1, y1, x2, y2, color=GRIS_CLARO, grosor=0.7):
        self._cmd(f"{_rgb(color)} RG {grosor:.2f} w {x1:.2f} {y1:.2f} m {x2:.2f} {y2:.2f} l S")

    def flecha(self, x1, y1, x2, y2, color=GRIS, grosor=1.1, cabeza=6.0):
        self.linea(x1, y1, x2, y2, color, grosor)
        import math
        angulo = math.atan2(y2 - y1, x2 - x1)
        for signo in (0.5, -0.5):
            px = x2 - cabeza * math.cos(angulo + signo)
            py = y2 - cabeza * math.sin(angulo + signo)
            self._cmd(f"{_rgb(color)} rg {x2:.2f} {y2:.2f} m {px:.2f} {py:.2f} l "
                      f"{x2 - cabeza * math.cos(angulo):.2f} {y2 - cabeza * math.sin(angulo):.2f} l f")

    # ------------------------------------------------------------------
    # paginas
    # ------------------------------------------------------------------
    def nueva_pagina(self):
        if self.actual:
            self._cerrar_pagina()
        self.y = self.alto - self.margen

    def _cerrar_pagina(self):
        numero = len(self.paginas) + 1
        if self.pie:
            self._texto(self.margen, 24, self.pie, 7.5, GRIS)
            self._texto(self.ancho - self.margen, 24, f"Pagina {numero}", 7.5, GRIS, anchor="right")
        self.paginas.append(b"\n".join(self.actual))
        self.actual = []

    def asegurar(self, alto_necesario: float):
        if self.y - alto_necesario < self.margen + 18:
            self.nueva_pagina()

    def salto(self):
        self.nueva_pagina()

    def espacio(self, n=8):
        self.y -= n

    # ------------------------------------------------------------------
    # bloques
    # ------------------------------------------------------------------
    def titulo(self, texto, nivel=1):
        if nivel == 1:
            self.asegurar(54)
            self.espacio(6)
            self._texto(self.margen, self.y, texto, 17, AZUL, bold=True)
            self.y -= 7
            self.linea(self.margen, self.y, self.ancho - self.margen, self.y, TEAL, 2.0)
            self.y -= 14
        else:
            self.asegurar(34)
            self.espacio(4)
            self._texto(self.margen, self.y, texto, 12.5, AZUL, bold=True)
            self.y -= 15

    def subtitulo(self, texto):
        self.titulo(texto, 2)

    def parrafo(self, texto, tam=9.6, color=NEGRO, bold=False, italic=False, sangria=0):
        ancho = self.ancho - 2 * self.margen - sangria
        lineas = envolver(texto, ancho, tam, bold)
        alto = len(lineas) * (tam * 1.42)
        self.asegurar(alto + 2)
        for linea in lineas:
            self._texto(self.margen + sangria, self.y, linea, tam, color, bold, italic)
            self.y -= tam * 1.42
        self.y -= 2

    def vinetas(self, items, tam=9.6, sangria=10):
        for item in items:
            lineas = envolver(str(item), self.ancho - 2 * self.margen - sangria - 12, tam)
            alto = len(lineas) * (tam * 1.42)
            self.asegurar(alto + 3)
            self._texto(self.margen + sangria, self.y, "•", tam + 1, TEAL, bold=True)
            for i, linea in enumerate(lineas):
                self._texto(self.margen + sangria + 12, self.y, linea, tam)
                self.y -= tam * 1.42
            self.y -= 2

    def nota(self, texto, color_fondo=(1.0, 0.97, 0.86), color_barra=AMBAR, tam=8.9):
        ancho = self.ancho - 2 * self.margen
        lineas = envolver(texto, ancho - 20, tam)
        alto = len(lineas) * (tam * 1.42) + 10
        self.asegurar(alto + 4)
        y0 = self.y - alto + 2
        self.rectangulo(self.margen, y0, ancho, alto, relleno=color_fondo)
        self.rectangulo(self.margen, y0, 3, alto, relleno=color_barra)
        yy = self.y - 7
        for linea in lineas:
            self._texto(self.margen + 14, yy, linea, tam, NEGRO)
            yy -= tam * 1.42
        self.y = y0 - 8

    def tabla(self, cabeceras, filas, anchos=None, tam=8.3, interlineado=10.6, padding=3.2):
        n = len(cabeceras)
        if anchos is None:
            anchos = [1.0] * n
        total = sum(anchos)
        disponible = self.ancho - 2 * self.margen
        cols = [disponible * a / total for a in anchos]

        def alto_celda(texto, col):
            lineas = envolver(str(texto), col - 2 * padding, tam)
            return len(lineas), lineas

        def dibujar_cabecera():
            alturas = [alto_celda(c, cols[i])[0] for i, c in enumerate(cabeceras)]
            alto = max(alturas) * interlineado + 2 * padding
            self.asegurar(alto + 4)
            y0 = self.y - alto
            self.rectangulo(self.margen, y0, disponible, alto, relleno=(0.90, 0.94, 0.98))
            x = self.margen
            for i, celda in enumerate(cabeceras):
                _, lineas = alto_celda(celda, cols[i])
                yy = self.y - padding - tam * 0.85
                for linea in lineas:
                    self._texto(x + padding, yy, linea, tam, AZUL, bold=True)
                    yy -= interlineado
                x += cols[i]
            self.y = y0

        dibujar_cabecera()
        for indice, fila in enumerate(filas):
            alturas = []
            for i in range(n):
                celda = fila[i] if i < len(fila) else ""
                alturas.append(alto_celda(celda, cols[i]))
            alto = max(a[0] for a in alturas) * interlineado + 2 * padding
            if self.y - alto < self.margen + 18:
                self.nueva_pagina()
                dibujar_cabecera()
            y0 = self.y - alto
            if indice % 2 == 1:
                self.rectangulo(self.margen, y0, disponible, alto, relleno=(0.975, 0.98, 0.99))
            x = self.margen
            for i in range(n):
                _, lineas = alturas[i]
                yy = self.y - padding - tam * 0.85
                for linea in lineas:
                    self._texto(x + padding, yy, linea, tam)
                    yy -= interlineado
                x += cols[i]
            self.linea(self.margen, y0, self.margen + disponible, y0, GRIS_CLARO, 0.6)
            self.y = y0
        self.y -= 8

    # ------------------------------------------------------------------
    # salida
    # ------------------------------------------------------------------
    def guardar(self, ruta):
        if self.actual:
            self._cerrar_pagina()
        if not self.paginas:
            self._cerrar_pagina()

        n_paginas = len(self.paginas)
        ids_paginas = []
        ids_contenido = []
        siguiente = 6
        for _ in range(n_paginas):
            ids_paginas.append(siguiente)
            ids_contenido.append(siguiente + 1)
            siguiente += 2

        objetos = []
        objetos.append(b"<< /Type /Catalog /Pages 2 0 R >>")
        kids = " ".join(f"{i} 0 R" for i in ids_paginas)
        objetos.append(f"<< /Type /Pages /Kids [{kids}] /Count {n_paginas} >>".encode("ascii"))
        objetos.append(b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>")
        objetos.append(b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>")
        objetos.append(b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Oblique /Encoding /WinAnsiEncoding >>")

        for i, contenido in enumerate(self.paginas):
            recursos = "<< /Font << /F1 3 0 R /F2 4 0 R /F3 5 0 R >> >>"
            pagina = (f"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {self.ancho:.2f} {self.alto:.2f}] "
                      f"/Resources {recursos} /Contents {ids_contenido[i]} 0 R >>")
            objetos.append(pagina.encode("ascii"))
            objetos.append(b"<< /Length " + str(len(contenido)).encode() + b" >>\nstream\n" + contenido + b"\nendstream")

        salida = bytearray(b"%PDF-1.4\n%\xe2\xe3\xcf\xd3\n")
        offsets = [0]
        for i, objeto in enumerate(objetos, start=1):
            offsets.append(len(salida))
            salida += f"{i} 0 obj\n".encode("ascii") + objeto + b"\nendobj\n"
        inicio_xref = len(salida)
        salida += f"xref\n0 {len(objetos) + 1}\n".encode("ascii")
        salida += b"0000000000 65535 f \n"
        for offset in offsets[1:]:
            salida += f"{offset:010d} 00000 n \n".encode("ascii")
        salida += (f"trailer\n<< /Size {len(objetos) + 1} /Root 1 0 R >>\n"
                   f"startxref\n{inicio_xref}\n%%EOF\n").encode("ascii")

        ruta = Path(ruta)
        ruta.parent.mkdir(parents=True, exist_ok=True)
        ruta.write_bytes(bytes(salida))
        return ruta
