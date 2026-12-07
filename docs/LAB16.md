# Lab 16 · Auditoría de seguridad, arquitectura y reporte técnico final

> **Proyecto:** Quizzerttack · **Módulo:** `Tienda` y `QuizzerMatch` (Cloud Code) · **Escena de la demo:** `Assets/Scenes/pruebas de tareas.unity`
> **Fecha:** 2026-12-07 · **Entorno de prueba:** `development` · **Producción:** intacta (solo lectura)
> **Estado:** auditoría ejecutada con evidencia real. Falta que el equipo suba el PDF, el diagrama y la presentación a Canvas.

---

## 1. Qué se pidió y dónde está

| Paso | Qué pide | Dónde está | Estado |
|---|---|---|---|
| 1 | Exportar y clasificar los logs de Cloud Code | `recursos/scripts/exportar-logs-lab16.ps1` | ✅ 468 logs · 12 errores (dev) |
| 2 | Corregir los dos errores más frecuentes y dejar antes/después | `recursos/pruebas/verificar_errores.py` | ✅ BuscarRival 200 · vistas 200 · hallazgo 422 |
| 3 | Auditar secretos en el servidor y validar parámetros del cliente | `auditar_secretos.py` + `probar_parametros.py` | ✅ 0 secretos · hallazgo `idOperacion` |
| 4 | Verificar que el token del jugador no escribe datos sensibles | `recursos/pruebas/auditar_escrituras.py` | ✅ 401 protegido · estado intacto |
| 5 | Revisar roles/permisos y documentar la rotación de claves | `roles-rotacion-*.md` | ✅ política real + procedimiento |
| 6 | Auditar la arquitectura desplegada y la del segundo corte | `recursos/scripts/inventario-lab16.ps1` | ✅ deriva dev/prod documentada |
| 7 | Actualizar el diagrama con decisiones y evidencia | `diagrama-arquitectura-lab16.svg` | ✅ generado desde el inventario |
| 8 | Reporte final con seguridad, escalabilidad y resiliencia | `Equipo_NN_ReporteTecnicoFinal.pdf` | ✅ 8 páginas |
| 9 | Presentación de la semana 17 con cinco bloques y demo | `presentacion-lab16.html` + `.pdf` | ✅ 6 diapositivas |
| 10 | Subir reporte, diagrama y presentación a Canvas | carpeta `recursos/evidencias/lab16/` | ⏳ acción del equipo |

> **Regla de alcance:** no se modificó el backend, la configuración remota ni `production`. Todo lo que crea datos de prueba se ejecutó en `development`. Los pasos 3b y 4 están bloqueados en `production` desde el panel y desde los scripts.

---

## 2. Cómo se ejecuta desde Unity

1. Abrir la escena `Assets/Scenes/pruebas de tareas.unity`.
2. Al cargar aparece el panel **LAB 16 · AUDITORÍA DE SEGURIDAD Y ARQUITECTURA**. El panel del Lab 15 se oculta; el botón **Ver panel Lab 15** lo alterna.
3. Escribir el entorno (`development`) y el número de equipo (`NN` por defecto).
4. Pulsar los botones en orden. Cada uno lanza el script real y muestra su salida en la bitácora.
5. Usar **Copiar reporte** o **Guardar reporte** para adjuntar la captura/bitácora a la entrega.

El panel reutiliza el patrón del Lab 15: se instala solo, pausa la batalla de fondo y no necesita configuración manual de la escena.

---

## 3. Paso 1 · Exportación y clasificación de logs

El Dashboard de Observability no tiene botón de exportación. Se usó el CLI oficial con paginación de 100 en 100:

```powershell
.\recursos\scripts\exportar-logs-lab16.ps1 -Ambiente development
.\recursos\scripts\exportar-logs-lab16.ps1 -Ambiente production
```

| Ambiente | Registros (30 días) | INFO | ERROR | Páginas | Evidencia |
|---|---:|---:|---:|---:|---|
| development | 468 | 456 | 12 | 5 | `resumen-logs-development-20261206-214633.txt` |
| production | 0 | 0 | 0 | 1 | `resumen-logs-production-20261206-220347.txt` |

**Hallazgo operativo:** `production` no tiene tráfico registrado en Observability. La guía del curso menciona 254 registros y 16 errores del 17–29 de septiembre; esos números no existen en este proyecto y **no se usaron como evidencia propia**. El informe distingue los datos de la guía de los datos reales.

### Clasificación de los 12 errores

| Familia | Líneas | Operaciones | Lectura |
|---|---:|---:|---|
| `PartidaException: Código de partida no válido` (QuizzerMatch) | 4 | 4 | Validación correcta registrada como `ERROR`; genera ruido y alertas falsas. |
| `ApiException: Bad Request` (Cloud Save en `BuscarRival`) | 6 | 3 | Índice `nivel_1` ausente; ya corregido y verificado en el Paso 2. |
| `KeyNotFoundException: 'entorno_real'` | 2 | 1 | Prueba intencional de `ForzarErrorPrueba`; no es un fallo de producción. |

Ficheros: `logs-development-*.json` (crudo), `errores-development-*.csv` (12 filas) y el resumen TXT/JSON.

> **Nota técnica del CLI:** `Total` puede informar `0` aunque `Results` venga poblado. El script no confía en `Total`: pagina hasta recibir menos de 100 registros.

---

## 4. Paso 2 · Errores recurrentes: antes y después

La guía esperaba un 400 de Remote Config en `VistaEvento` y un 511 de leaderboard en `VistaTemporada`. En este proyecto **esos dos síntomas ya no aparecen**. El error recurrente real fue el 400 de Cloud Save en `BuscarRival`.

| Síntoma | Antes | Después (medición real) | Decisión |
|---|---|---|---|
| `BuscarRival` · Cloud Save | 400 Bad Request · 3 operaciones (6 líneas) | 200 · 5 consultas · 0 rivales · 499 ms | Índice público `nivel_1` listo |
| `VistaEvento` · Remote Config | 400 en la guía | 200 · 347–431 ms · 5/5 | Lectura con token de servicio y fallback |
| `VistaTemporada` · Leaderboard | 511 en la guía | 200 · 403–476 ms · 5/5 | Tabla y cierre con token de servicio |
| `QuizzerMatch` · código inválido | 4 líneas `ERROR` | 422 controlado · «Código de partida no válido.» | Bajar el nivel de log a `WARNING` |

Evidencia: `verificacion-errores-20261206-215834.json` / `.txt`.

### Hallazgo de contrato (nuevo)

Si el DTO de `BuscarRival` viaja **aplanado** (`{Nivel, FranjaMaxima, ...}` en la raíz), el binder de Cloud Code deja `req = null` y el servidor responde:

```text
HTTP 422 · NullReferenceException: Object reference not set to an instance of an object.
```

El cliente del juego ya envía el DTO anidado bajo `"req"`, así que el camino real funciona. Pero el servidor debería validar `req == null` y devolver un **400 de validación** con un mensaje claro, no una excepción no controlada. Se documenta como recomendación; no se desplegó.

### Correcciones aplicadas

No se tocó `production`. Las correcciones que eliminan el 400 de `BuscarRival` (índice `nivel_1` en `public`/`default`) y la lectura con token de servicio de `VistaEvento`/`VistaTemporada` ya estaban desplegadas en `development`. El valor de esta fase es la **verificación reproducible** y la evidencia antes/después; el despliegue a producción queda pendiente de autorización.

---

## 5. Paso 3 · Secretos y parámetros

### 5.1 Auditoría de secretos

```powershell
python recursos\pruebas\auditar_secretos.py
```

| Métrica | Valor |
|---|---:|
| Archivos analizados | 154 |
| Líneas analizadas | 25 742 |
| Críticos (claves privadas, AWS/Google/Stripe, JWT, Bearer, contraseñas) | 0 |
| Altos (API keys, secretos, tokens asignados) | 0 |
| Medios (tokens en query string) | 0 |
| Informativos (ProjectId, tokens inyectados por Cloud Code) | 88 |

**Veredicto:** no hay credenciales hardcodeadas ni tokens en URLs. Los `ProjectId` son identificadores públicos y los `ServiceToken` los inyecta la plataforma en tiempo de ejecución. Las URLs firmadas de descarga de Cloud Code se ocultaron del inventario porque son credenciales temporales.

Evidencia: `auditoria-secretos-20261206-214604.txt` / `.json` (coincidencias enmascaradas, nunca el valor completo).

### 5.2 Validación de parámetros del cliente

```powershell
python recursos\pruebas\probar_parametros.py --ambiente development
```

| Caso | HTTP | Aceptado | Resultado |
|---|---:|---|---|
| `idOperacion` de 0 caracteres | 200 | sí | Estado inicial creado |
| `idOperacion` de 1 carácter | 200 | sí | Estado inicial creado |
| `idOperacion` de 64 caracteres | 200 | sí | Estado inicial creado |
| `idOperacion` de 65 caracteres | 200 | **sí** | **Hallazgo: no aplica el límite** |
| `idOperacion` de 100 000 caracteres | 200 | **sí** | **Hallazgo: se escribe entero en el log** |
| `ComprarHeroe` con `idHeroe` de 100 000 caracteres | 200 | no | Rechazo semántico; saldo sigue en 500 |
| `DesbloquearNodo` con `idNodo` de 100 000 caracteres | 200 | no | «El nodo no existe.» |
| `ComprarHeroe` con `precio=0`, `saldo=999999`, `esAdmin=true` | 200 | sí | Cobró **500** y dejó saldo **0**: extras ignorados |

**Lectura:** el precio y el saldo los decide solo el servidor; los parámetros extra no tienen efecto. El defecto está en `idOperacion`: el servidor no limita su longitud y lo escribe completo en `Metricas.Registrar`, lo que permite inflar logs y respuestas (coste y ruido). El cliente del panel ya valida **1–64** antes de enviar; la recomendación es aplicar la misma regla en el servidor y truncar el id en los logs.

Evidencia: `auditoria-parametros-20261206-214617.txt` / `.json`.

---

## 6. Paso 4 · Escrituras con el token del jugador

```powershell
python recursos\pruebas\auditar_escrituras.py --ambiente development
```

Se creó un jugador anónimo nuevo (`ykuo8X6eUi0fyeuHTtJSRszgvgRr`) y se intentó escribir con su propio token:

| Prueba | Clase | HTTP | Veredicto |
|---|---|---:|---|
| Escribir `saldos = 999999` | `protected` | **401** | Bloqueado: «JWT validation failed. Untrusted issuer» |
| Escribir `inventario` | `protected` | **401** | Bloqueado |
| Escribir `saldos` en la clase `default` | `default` | 200 | Permitido, pero el servidor no la usa |
| Escribir `lab16_publico` | `public` | 200 | Permitido (llave de auditoría) |
| Estado antes | — | 200 | 500 ORO · 0 héroes |
| Estado después | — | 200 | **500 ORO · 0 héroes** |

**Conclusión:** la frontera de confianza es la **clase de acceso**, no el nombre de la llave. El cliente puede escribir llaves públicas/default, pero la economía protegida solo la escribe el token de servicio. El estado del servidor quedó intacto.

Evidencia: `auditoria-escrituras-20261206-214551.txt` / `.json`.

---

## 7. Paso 5 · Roles, permisos y rotación de claves

### Política real del proyecto

```text
DenyPlayerWriteLeaderboards · Deny · Player · Write · urn:ugs:leaderboards:/**
Políticas por jugador: 0
```

El servidor escribe el ranking con su token de servicio; el cliente solo lee. Es mínimo privilegio aplicado a la tabla.

### Matriz de roles

| Rol | Puede | No puede | Uso recomendado |
|---|---|---|---|
| Owner | Todo el proyecto | — | Responsabilidad legal y titularidad |
| Manager | Servicios, entornos, despliegues | Cambiar titularidad | CI/CD y operación |
| User | Desarrollo y pruebas en `development` | `production` | Programadores |
| Guest | Lectura limitada | Escribir o desplegar | Revisores y docentes |

### Rotación de una clave de servicio

1. Crear la clave nueva en el Dashboard (Service Account Keys) sin borrar la anterior.
2. Guardarla en el gestor de secretos del CI; nunca en el repositorio, una escena o un chat.
3. Desplegar y verificar con una llamada de solo lectura (`ugs cc modules list`).
4. Vigilar 401/403 durante la convivencia; si no aparecen, revocar la clave vieja.
5. Rotar también las URLs firmadas y cualquier token pegado en documentación o capturas.
6. Registrar fecha, responsable y evidencia en este documento.

Documento completo: `roles-rotacion-20261206-220454.md`.

---

## 8. Paso 6 · Arquitectura realmente desplegada

```powershell
.\recursos\scripts\inventario-lab16.ps1
```

| Módulo | development | production | Deriva |
|---|---:|---:|---|
| `Tienda` | 14 endpoints · 2026-12-06 22:19 | 11 endpoints · 2026-11-09 21:36 | Faltan `EstadoInicial`, `ForzarErrorPrueba`, `HoraDelServidor` |
| `QuizzerMatch` | 8 endpoints · 2026-12-01 04:47 | 5 endpoints · 2026-11-05 23:05 | Faltan `QuickMatch`, `CancelQuickMatch`, `GetActiveMatch` |

### Recursos verificados

- **Cloud Save:** índices `nivel_1` y `trofeos_-1` en `default` y `public`, todos `READY`.
- **Leaderboards:** `trofeos_dvsc` («Trofeos del curso»). Producción conserva además `987654321` («Clasificatoria»), que el cliente actual no usa.
- **Política:** `DenyPlayerWriteLeaderboards`; 0 políticas por jugador.
- **Remote Config:** seis llaves documentadas desde el código (`tabla_heroes`, `rivales_npc`, `progresion`, `campana_evento`, `bienvenida`, `temporada`). La exportación por CLI devolvió **401** porque el token del Hub no tiene permiso de Remote Config Admin.
- **Inventario del segundo corte:** 202 operaciones. El sistema actual conserva la separación cliente/servidor y añade idempotencia, recibos y métricas.

**Conclusión de arquitectura:** el diagrama del código ya no coincide con `production`. El cliente nuevo puede llamar endpoints que producción no tiene (`EstadoInicial`, `QuickMatch`), así que un despliegue sin ventana ni smoke test rompería la partida. La deriva se marca en rojo en el diagrama y se trata como riesgo en el informe.

Evidencia: `inventario-sistema-20261206-220358.txt` / `.json`.

---

## 9. Paso 7 · Diagrama actualizado

Archivo: `recursos/evidencias/lab16/diagrama-arquitectura-lab16.svg`

El diagrama se genera desde el inventario, no a mano. Tiene tres columnas:

1. **Cliente Unity:** escenas/UI, DTOs y SDK, sesión anónima, validación 1–64, reintentos con el mismo `idOperacion`, evidencia.
2. **UGS:** Authentication, `Tienda`, `QuizzerMatch`, Cloud Save, Remote Config, Leaderboards, Observability.
3. **Servidor y datos:** validación/estado, combate/economía, LiveOps, ranking, idempotencia, llaves protegidas y la caja roja de **deriva de producción**.

La banda inferior anota las decisiones con su evidencia:

- El combate y la semilla viven en el servidor.
- Las llaves protegidas solo las escribe el token de servicio (401 comprobado).
- Los reintentos reutilizan el mismo `idOperacion` (sin duplicados).
- El cliente valida 1–64, pero el servidor aún acepta 65/100 000 caracteres (hallazgo).
- `production` está desactualizada respecto a `development`.

Para verlo: abrirlo en el navegador o convertirlo a PNG si Canvas no acepta SVG.

---

## 10. Paso 8 · Reporte técnico final

Archivo: `recursos/evidencias/lab16/Equipo_NN_ReporteTecnicoFinal.pdf` (8 páginas).

Secciones:

1. **Resumen ejecutivo** con los hallazgos y la decisión de no tocar producción.
2. **Método y alcance** con las herramientas y las limitaciones (producción sin logs, Remote Config 401).
3. **Pasos 1–2:** logs, firmas recurrentes, correcciones y verificación.
4. **Pasos 3–4:** secretos, parámetros y escrituras con el token del jugador.
5. **Pasos 5–6:** roles, rotación, inventario y deriva.
6. **Paso 7:** figura de arquitectura y decisiones.
7. **Seguridad:** controles que funcionan y riesgos con tratamiento.
8. **Escalabilidad y resiliencia:** métricas del Lab 15 y conclusiones.
9. **Presentación y entrega:** guion de demo y checklist de Canvas.

### Métricas del segundo corte que se conservan

| Prueba | Resultado |
|---|---|
| 10 000 de oro | 54 llamadas |
| Concurrencia | 314 operaciones · p95 1 200 ms |
| 50 compras concurrentes | 50/50 · p95 485 ms · p99 681 ms |
| Carrera de 20 jugadores | 20/20 · 1 éxito · 0 dobles |
| Red mala (2 000 ms · 30 % pérdida) | sesión 64–81 s · hasta 10 intentos |
| Idempotencia | 5 compras + 5 combates aplicados 1 vez |
| Carga sostenida | 60 % del throughput · backlog 7,7 % |

### Las tres conclusiones del informe

- **Seguridad:** el cliente no puede escribir la economía, no decide el combate y no encuentra secretos en el código. Quedan dos recomendaciones: limitar `idOperacion` en el servidor y devolver 400 (no 422/NullReference) cuando falte el DTO.
- **Escalabilidad:** el sistema aguanta el corte con p95 de 1 200 ms y tiene palancas claras (cachear configuración de sesión, separar el recibo idempotente, medir p99/coste antes de escalar).
- **Resiliencia:** con latencia y pérdida altas el cliente reintenta sin duplicar; no hay transacción global, pero la idempotencia + recibo + compensación evitan perder compras o combates.

---

## 11. Paso 9 · Presentación de la semana 17

Archivos:

- `presentacion-lab16.html` — navegable con flechas, espacio, `Home`/`End`, `F` para pantalla completa y `P` para imprimir.
- `presentacion-lab16.pdf` — 6 diapositivas 16:9 listas para Canvas.

| Bloque | Mensaje | Evidencia |
|---|---|---|
| 1. Contexto y alcance | Auditar sin romper | `development`; producción intacta |
| 2. Seguridad | El cliente no escribe la economía | 401 + estado 500 ORO |
| 3. Escalabilidad | Aguanta el corte y tiene palancas | p95 1 200 ms · 314 operaciones |
| 4. Resiliencia | Reintenta sin duplicar | 10 intentos · 0 dobles |
| 5. Arquitectura, cierre y demo | Lo desplegado manda | 14 vs 11 · 8 vs 5 endpoints |

### Guion de demo (5 minutos)

1. Abrir `pruebas de tareas` y mostrar el panel Lab 16.
2. **Paso 4:** ejecutar la auditoría de escrituras y señalar 401, 200 y el estado intacto.
3. **Paso 3b:** mostrar el cliente rechazando 65 caracteres y el servidor aceptándolos (hallazgo).
4. **Paso 6:** abrir el inventario y comparar los endpoints de `development` y `production`.
5. Cerrar con el diagrama y la diapositiva de conclusiones.

---

## 12. Paso 10 · Entrega en Canvas

Antes de subir, verificar:

- [ ] Renombrar `Equipo_NN_ReporteTecnicoFinal.pdf` con el número real del equipo.
- [ ] Revisar que el PDF tenga las 8 páginas y que se abra sin errores.
- [ ] Abrir el diagrama (`diagrama-arquitectura-lab16.svg`) y exportarlo a PNG si Canvas no acepta SVG.
- [ ] Abrir `presentacion-lab16.html`, recorrer las 6 diapositivas y confirmar que `presentacion-lab16.pdf` coincide.
- [ ] Adjuntar capturas de Unity: panel del Lab 16, consola del Paso 4 y consola del Paso 6.
- [ ] Adjuntar la bitácora guardada desde el panel (`lab16-panel-*.txt`).
- [ ] Subir el ZIP o los archivos sueltos a Canvas y confirmar la entrega.
- [ ] Dejar constancia de lo que queda pendiente: despliegue de `production` con autorización.

> El ZIP del Lab 15 sigue pendiente de subida por parte del equipo. No se mezcló con esta entrega.

---

## 13. Límites y pendientes conscientes

| Límite | Por qué | Cómo se documentó |
|---|---|---|
| `production` sin logs | No hay tráfico registrado en Observability | Se usó `development` y se explicó la diferencia con la guía |
| Remote Config no exportable | El CLI del Hub devuelve 401 (sin permiso Admin) | Las seis llaves se tomaron del código |
| `production` desactualizada | No hay autorización para desplegar | Se marcó como riesgo y se propuso ventana + smoke test |
| `idOperacion` sin límite en el servidor | Cambiar el módulo excede el alcance de auditoría | Se dejó la recomendación y la guarda del cliente |
| `BuscarRival` con DTO aplanado | El cliente real envía el DTO anidado | Se documentó el 422/NullReference como hallazgo de contrato |
| Sin transacción global | Cloud Save/Leaderboards no comparten transacción | Se explicó idempotencia + recibo + compensación |

---

## 14. Reproducción completa

Desde la raíz del repositorio:

```powershell
# Paso 1
.\recursos\scripts\exportar-logs-lab16.ps1 -Ambiente development

# Paso 2
python recursos\pruebas\verificar_errores.py --ambiente development

# Paso 3a
python recursos\pruebas\auditar_secretos.py

# Paso 3b
python recursos\pruebas\probar_parametros.py --ambiente development

# Paso 4
python recursos\pruebas\auditar_escrituras.py --ambiente development

# Paso 6
.\recursos\scripts\inventario-lab16.ps1

# Pasos 5, 7, 8 y 9
python recursos\pruebas\generar_entregables.py --que todos --equipo NN
```

Si `python` no está en el PATH, el panel usa el Python portátil de `%TEMP%\opencode\python-embed\python.exe` o la variable `LAB16_PYTHON`.

Rutas de evidencia: `recursos/evidencias/lab16/`.

---

## 15. Archivos nuevos de esta entrega

| Archivo | Función |
|---|---|
| `Assets/Scripts/Online/PruebaAuditoriaLab16.cs` | Panel de Unity con los 10 pasos y guarda de producción |
| `recursos/pruebas/comun_lab16.py` | Utilidades HTTP, autenticación, Cloud Save y validadores |
| `recursos/pruebas/auditar_secretos.py` | Análisis estático de credenciales (Paso 3a) |
| `recursos/pruebas/probar_parametros.py` | Contrato y parámetros extra (Paso 3b) |
| `recursos/pruebas/auditar_escrituras.py` | Escrituras con token de jugador (Paso 4) |
| `recursos/pruebas/verificar_errores.py` | Antes/después de los errores (Paso 2) |
| `recursos/pruebas/pdf_simple.py` | Generador de PDF sin dependencias |
| `recursos/pruebas/generar_entregables.py` | Roles, SVG, PDF y presentación (Pasos 5, 7, 8, 9) |
| `recursos/scripts/exportar-logs-lab16.ps1` | Exportación y clasificación de logs (Paso 1) |
| `recursos/scripts/inventario-lab16.ps1` | Inventario del sistema desplegado (Paso 6) |
| `docs/LAB16.md` | Este documento |
