# Resumen de Avances del Proyecto Quizzerttack

## Estado general
Proyecto Unity 2D de combate por turnos con cartas, integrado con UGS (Authentication, Cloud Code, Cloud Save, Remote Config, Leaderboards, Observability). Escena principal de pruebas: `Assets/Scenes/pruebas de tareas.unity`.

---

## Escena: "pruebas de tareas"

### Objetos principales
| Objeto | Script | Función |
|--------|--------|---------|
| Gestor de turnos | `GestorTurnos` | Controla fases de colocación, habilidades y pelea |
| Registros | `ClienteNube`, `PanelRegistros`, `DemoLab09-12` | Firebase, nube, registros de jugador |
| Galeria | `GaleriaArte` | Sprites de héroes (carta y campo) |
| Main Camera | `Camera` | Cámara ortográfica |

### Cartas en escena
- **Player 1 (F1)**: Bufeador, Asesino, Guerrero (3 cartas activas)
- **Player 2 (F2)**: Cazador (1 carta, 4 slots vacíos)

---

## Scripts del proyecto

### Combate (`Assets/Scripts/Combate/`)
- `CartaSeleccion.cs` — Selección de carta, spawn de héroe, validación de facción y turno
- `CartaHover.cs` — Hover de carta, panel de info (vida, ataque, habilidades)
- `GestorTurnos.cs` — Gestión de turnos, fases 1-5, IA offline Player 2
- `IAJugador2.cs` — IA para Player 2 (colocación y habilidades)
- `Peleador.cs` — Lógica de peleador (vida, ataque, habilidades)
- `GaleriaArte.cs` — Búsqueda de sprites por héroe y jugador
- `QuizHabilidades.cs` — Sistema de habilidades
- `MazoFaccion.cs` — Mazo por facción
- `MonedaInicial.cs` — Moneda inicial
- `Temporizador.cs` — Temporizador de turno
- `SelectorMazoBatalla.cs` — Selector de mazo
- `DatosFacciones.cs` — Datos de facciones

### Online (`Assets/Scripts/Online/`)
- `PruebaAuditoriaLab16.cs` — Panel Lab 16 con 10 pasos de auditoría
- `ClienteNube.cs` — Cliente Firebase/nube
- `PanelRegistros.cs` — Panel de registros de jugador
- `DemoLab08.cs` a `DemoLab12.cs` — Demos de laboratorio
- `RegistroDefensivo.cs` — Registro defensivo
- `ReproductorCombate.cs` — Reproductor de combate
- `SimuladorBatalla.cs` — Simulador de batalla
- `PruebaResilienciaLab15.cs` — Pruebas de resiliencia Lab 15
- `PruebaAuditoriaLab16.cs` — Auditoría Lab 16
- `Telemetria.cs` — Telemetría
- `RankingCliente.cs` — Ranking cliente
- `PanelConsentimiento.cs` — Consentimiento
- `HudEventoLab12.cs` — HUD evento Lab 12
- `EventoLiveOps.cs` — Evento LiveOps
- `UgsRival.cs`, `UgsDefensa.cs` — UGS rival y defensa
- `ProgresionCliente.cs` — Progresión cliente
- `PanelRival.cs` — Panel rival

### Partida (`Assets/Scripts/Online/Partida/`)
- `EscenaLogica.cs`
- `PartidaOnlineService.cs`
- `PartidaDto.cs`
- `PanelPartidaOnline.cs`
- `ModoOnline.cs`
- `EscenaOnline.cs`

### Auth (`Assets/Scripts/Online/Auth/`)
- `ServiciosBootstrap.cs`
- `PanelAuthLab01.cs`

### Modelo (`Assets/Scripts/Modelos/`)
- `Estado.cs`

### UI y Extras (`Assets/Scripts/Ui y Extras/`)
- `SoundManager.cs`
- `SceneManager.cs`
- `SceneLoadManager.cs`
- `SceneController.cs`
- `PauseManager.cs`
- `MazosGuardados.cs`
- `DeckManager.cs`
- `CardItem.cs`
- `CardCarousel.cs`
- `BrightnessController.cs`

---

## Lab 16 — Auditoría de seguridad y arquitectura

### Estado: COMPLETADO

### Panel Lab 16
Archivo: `Assets/Scripts/Online/PruebaAuditoriaLab16.cs`
- Se instala automáticamente al cargar la escena "pruebas de tareas"
- Pausa la batalla de fondo (GestorTurnos, MonedaInicial, Temporizador)
- Muestra los 10 pasos de auditoría con bitácora
- Guarda reporte de texto y abre carpeta de evidencia

### Scripts de auditoría
| Paso | Script | Función |
|------|--------|---------|
| 1 | `recursos/scripts/exportar-logs-lab16.ps1` | Exportar y clasificar logs de Cloud Code |
| 2 | `recursos/pruebas/verificar_errores.py` | Verificar errores recurrentes antes/después |
| 3a | `recursos/pruebas/auditar_secretos.py` | Auditoría de secretos (estática) |
| 3b | `recursos/pruebas/probar_parametros.py` | Validación de parámetros del cliente |
| 4 | `recursos/pruebas/auditar_escrituras.py` | Escrituras con token de jugador |
| 5 | `recursos/pruebas/generar_entregables.py --que roles` | Roles, permisos y rotación |
| 6 | `recursos/scripts/inventario-lab16.ps1` | Inventario del sistema desplegado |
| 7 | `recursos/pruebas/generar_entregables.py --que diagrama` | Diagrama de arquitectura |
| 8 | `recursos/pruebas/generar_entregables.py --que reporte` | Reporte técnico final PDF |
| 9 | `recursos/pruebas/generar_entregables.py --que presentacion` | Presentación HTML + PDF |
| 10 | `PruebaAuditoriaLab16.cs` | Abrir carpeta de entrega |

### Evidencia generada (`recursos/evidencias/lab16/`)
- `logs-development-*.json` / `logs-production-*.json` — Logs crudos
- `errores-development-*.csv` — 12 errores clasificados
- `resumen-logs-*.txt / .json` — Resumen de logs
- `verificacion-errores-*.txt / .json` — Verificación de errores
- `auditoria-secretos-*.txt / .json` — 0 secretos encontrados
- `auditoria-parametros-*.txt / .json` — Hallazgo idOperacion sin límite
- `auditoria-escrituras-*.txt / .json` — Protected 401, Default/Public sin efecto
- `roles-rotacion-*.md` — Política de roles y rotación
- `inventario-sistema-*.txt / .json` — Inventario endpoints dev vs production
- `diagrama-arquitectura-lab16.svg` — Diagrama actualizado
- `Equipo_NN_ReporteTecnicoFinal.pdf` — Reporte técnico (8 páginas)
- `presentacion-lab16.html` / `.pdf` — Presentación 6 diapositivas

### Conclusiones del Lab 16

**Seguridad:**
- Cliente NO puede escribir en clase Protected (HTTP 401)
- Cliente puede escribir en Default/Public (HTTP 200) pero sin efecto en el juego
- 10 funciones del servidor no aceptan playerId, precios, saldos ni resultados del cliente
- 2 fallos de validación hallados y corregidos
- 0 secretos hardcodeados en el repositorio

**Escalabilidad:**
- 4 lecturas y 2 escrituras por combate
- 100 combates concurrentes sin fallos (87/seg, p95 1 020 ms)
- 50 compras concurrentes: 50/50 (p95 485 ms, p99 681 ms)

**Resiliencia:**
- Sesión 64-81 s bajo 2 000 ms y 30 % de cortes
- Reintentos con mismo idOperacion sin duplicados
- Carrera de 20 compras: 0 dobles
- No hay transacción global; consistencia por control + recibos + compensación

**Arquitectura:**
- production desactualizada vs development (14 vs 11 endpoints Tienda; 8 vs 5 QuizzerMatch)
- Faltan: alertas, CI, respaldo Cloud Save, límite de ritmo, rotación de claves

---

## Pendiente para entrega en Canvas

1. Renombrar `Equipo_NN_ReporteTecnicoFinal.pdf` con tu número real de equipo
2. Subir a Canvas:
   - PDF del reporte técnico
   - Diagrama (SVG o PNG)
   - Presentación (PDF/HTML)
3. Adjuntar capturas de Unity:
   - Panel Lab 16 abierto
   - Consola Paso 4 (escrituras 401/200)
   - Consola Paso 6 (inventario endpoints)
4. Adjuntar bitácora guardada desde el panel (`lab16-panel-*.txt`)

---

## ZIPs creados

| Archivo | Contenido |
|---------|-----------|
| `Lab16_Entrega_Equipo_NN.zip` | Solo los 3 archivos de entrega (PDF, SVG, presentación PDF) |
| `Lab16_Completo_Entrega.zip` | Todo el Lab 16: scripts, panel C#, documentación y evidencias |

---

## Archivos nuevos del Lab 16 (documentados en docs/LAB16.md)

| Archivo | Función |
|---------|---------|
| `Assets/Scripts/Online/PruebaAuditoriaLab16.cs` | Panel Unity con 10 pasos |
| `recursos/pruebas/comun_lab16.py` | Utilidades HTTP, auth, Cloud Save |
| `recursos/pruebas/auditar_secretos.py` | Análisis estático de credenciales |
| `recursos/pruebas/probar_parametros.py` | Contrato y parámetros extra |
| `recursos/pruebas/auditar_escrituras.py` | Escrituras con token de jugador |
| `recursos/pruebas/verificar_errores.py` | Antes/después de errores |
| `recursos/pruebas/pdf_simple.py` | Generador de PDF sin dependencias |
| `recursos/pruebas/generar_entregables.py` | Roles, SVG, PDF, presentación |
| `recursos/scripts/exportar-logs-lab16.ps1` | Exportación y clasificación de logs |
| `recursos/scripts/inventario-lab16.ps1` | Inventario del sistema desplegado |
| `docs/LAB16.md` | Documentación completa del Lab 16 |

---

**Nota:** Todo el Lab 16 ya está implementado y funcionando en el proyecto. Falta únicamente que el equipo suba los archivos a Canvas.