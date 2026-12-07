# Lab 15 · Pruebas unitarias, resiliencia y carga

> **Proyecto:** Quizzerttack · **Módulo:** `Tienda` (Cloud Code) · **Escena de la demo:** `Assets/Scenes/pruebas de tareas.unity`
> **Fecha:** 2026-12-06 · **Estado:** pruebas locales en verde (92/92) y backend de `development` ejecutado (pasos 6, 7, 9 y 10). Falta la captura del panel de Unity para el Paso 6 y armar el ZIP.

---

## 1. Qué se pidió y dónde está

| Paso | Qué pide | Dónde está | Estado |
|---|---|---|---|
| 1 | Entorno de pruebas del módulo, `dotnet test` + `Release` | `Tienda.Pruebas/Tienda.Pruebas.csproj` (xUnit, net8.0) | ✅ 92/92 · 57 ms |
| 2 | Seis casos de combate con entrada/salida conocida | `Tienda.Pruebas/CombateCasosPruebas.cs` (Casos 1–7) | ✅ |
| 3 | Límites (equipo vacío, empate) y entradas inválidas | `CombateCasosPruebas.cs`: `Limite_*`, `Error_*` | ✅ |
| 4 | Provocar un fallo y comprobar que el pipeline se detiene | Mutación de `Math.Max(1, …)` → `Math.Max(0, …)` en `Tienda/Batalla.cs` | ✅ evidencia en `recursos/evidencias/lab15-paso4-mutacion-*.log` |
| 5 | Ejecutar las pruebas dentro del despliegue | `recursos/scripts/desplegar.ps1`, fase 1 (`dotnet test -c Release`) | ✅ integrado |
| 6 | Red mala: 2000 ms y 30 % de pérdida, reintentos reutilizando `idOperacion` | `recursos/pruebas/red_mala.py` + panel de la escena | ✅ backend validado · ⏳ falta captura de Unity |
| 7 | Idempotencia: misma compra/combate repetidos | Panel de la escena + `bot_carga.py --escenario repetir` | ✅ ejecutado (serie y paralelo) |
| 8 | Retención de recibos con límite | `Tienda.Pruebas/ResilienciaPruebas.cs` | ✅ |
| 9 | Carga: 50 compras concurrentes y percentiles | `recursos/pruebas/bot_carga.py --escenario compra --peticiones 50` | ✅ 50/50 · p95 485 ms · p99 681 ms |
| 10 | Carrera: 20 jugadores, saldo para una sola compra | `bot_carga.py --escenario carrera --peticiones 2 --jugadores 20` | ✅ 20/20 con 1 éxito, 0 dobles |
| 11 | ZIP con pruebas, bot, informe y capturas | pendiente de las capturas del panel | ⏳ |

> **Diferencia con la plantilla del curso:** el proyecto ya tenía xUnit sobre `net8.0`; se mantuvo para no romper las 92 pruebas. El laboratorio pide NUnit 4 / .NET 9 como ejemplo, pero lo que evalúa es que las pruebas existan, sean deterministas y estén en el pipeline.

---

## 2. Resultado actual de las pruebas

```text
dotnet test Tienda.Pruebas/Tienda.Pruebas.csproj -c Release --nologo -v q

Correctas! - Con error: 0, Superado: 92, Omitido: 0, Total: 92, Duración: 57 ms
```

Evidencia guardada en:

- `recursos/evidencias/lab15-pruebas-20261206-170705.log`
- `recursos/evidencias/lab15-paso4-mutacion-20261206-170655.log`

### Reparto de pruebas

| Archivo | Qué cubre |
|---|---|
| `CombateCasosPruebas.cs` | Victoria/derrota en un golpe, daño mínimo 1, rango de daño, vida no negativa, objetivo vivo, empate de velocidad, equipos vacíos, empate al tope de turnos, validaciones de equipo y héroes. |
| `ResilienciaPruebas.cs` | Retención de 20 recibos, contenido original del recibo, 12 inicializaciones simultáneas y el inicializador tardío que no pisa una mutación confirmada. |
| `PruebasCombate.cs`, `BatallaPruebas.cs` | Motor de batalla (`Batalla.Similar`) y determinismo por semilla. |
| `ProgresionPruebas.cs`, `EventoPruebas.cs`, `PruebasTrofeos.cs`, `CatalogoPruebas.cs` | Progresión, evento, trofeos y catálogo. |

---

## 2.1 Resultados reales contra `development` (2026-12-06)

El módulo `Tienda` desplegado en `development` era del **24/11** y no tenía la función `EstadoInicial` (HTTP 404). Se actualizó el **06/12 a las 22:19 UTC** con el código actual. Antes se guardó un respaldo:

```text
recursos/respaldos/tienda-development-20261206-171849.ccmzip
```

### Paso 6 · red mala (validación de backend)

Proxy `red_mala.py` con **2000 ms de latencia** y **30 % de pérdida**. Cada operación se reintentó hasta 12 veces reutilizando el mismo `idOperacion`:

| Operación | Intentos | Resultado |
|---|---:|---|
| Login anónimo | 4 | OK a los 10.1 s |
| `EstadoInicial` | 11 | OK a los 27.8 s · saldo 500 |
| `ComprarHeroe` | 2 | OK a los 4.8 s · saldo 0 |
| `ResolverCombate` | 1 | Victoria falsa, sin doble premio |
| `EstadoInicial` final | 10 | OK a los 24.7 s · 1 héroe, 0 ORO |

Conclusión: los reintentos con el **mismo** `idOperacion` no duplicaron la compra ni el premio. El héroe `escudero` perdió contra el equipo de 3 del NPC, por eso el saldo final es 0; lo importante es que quedó **1 héroe** y **una sola aplicación**.

Log: `recursos/evidencias/lab15-paso6-backend-20261206-172308.log`.

### Paso 6 · red mala en Unity (evidencia visual)

La misma prueba se ejecutó desde la escena `pruebas de tareas` con el proxy del sistema activo. El panel hizo **10 intentos en total** para 5 operaciones y tardó **93.1 s**:

| Operación | Intentos | Resultado |
|---|---:|---|
| Inicio de sesión | 4 | OK a los 26.3 s |
| Config remota (`VistaEvento`) | 3 | 2 fallos `504 Gateway Timeout`, OK a los 62.9 s |
| `EstadoInicial` | 1 | OK · saldo 500 |
| `ComprarHeroe` | 1 | OK · `exito=true`, `repetida=false`, saldo 0 |
| `ResolverCombate` | 1 | Victoria falsa, saldo 0 |
| **Sesión completa** | **10** | **93.1 s** |

Después, los **10 combates seguidos** tardaron 4.3 s y no necesitaron reintentos porque reutilizaron una conexión ya establecida. Eso es esperado: el proxy solo corta conexiones nuevas.

El proxy registró **1445 peticiones** y **611 cortes simulados**, así que Unity sí pasó por él. Capturas:

- `recursos/evidencias/capturas/lab15-paso6-red-mala-unity-20261206-200232.png`
- `recursos/evidencias/capturas/lab15-paso6-proxy-resumen-20261206-200256.png`

Log del proxy: `recursos/evidencias/lab15-red-mala-20261206-185555.log`.

### Paso 7 · idempotencia (serie y paralelo)

```text
[SERIE]    compra -> exito_nuevo=1, repetidas=4, conflicto=0 | combate -> exito_nuevo=1, repetidas=4, rechazados=0 | ORO=0 heroes=1
[PARALELO] compra -> exito_nuevo=1, repetidas=0, conflicto=4 | combate -> exito_nuevo=1, repetidas=1, rechazados=3 | ORO=0 heroes=1
```

En serie se ve la idempotencia completa: **1 compra aplicada y 4 repetidas**. En paralelo, los 4 conflictos son **rechazos controlados** por el write lock: ninguna compra se aplicó dos veces. Si el cliente reintenta ese conflicto con el **mismo** `idOperacion`, recibe la respuesta guardada como `repetida=true`; el panel de Unity lo hace secuencialmente para que se vea ese caso. Log: `recursos/evidencias/lab15-bot-paso7-20261206-172648.log`.

### Paso 9 · carga (50 compras concurrentes)

```text
Jugadores anonimos creados: 50 en 8.7 s
Fecha UTC: 2026-12-06 22:22:12 | medio=427 ms | p50=415 ms | p95=485 ms | p99=681 ms | peor=855 ms | exitos=50/50 | conflictos=0 | fallos=0/50 | 56.7 req/s
```

Log: `recursos/evidencias/lab15-bot-paso9-20261206-172141.log`.

### Paso 10 · carrera (20 jugadores, 2 compras simultáneas cada uno)

```text
RESUMEN CARRERA: 1 exito=20/20 | dobles=0 | sin_exito=0
```

Cada jugador terminó con **1 héroe, saldo 0** y un solo éxito; la segunda compra fue rechazada por el lock. Log: `recursos/evidencias/lab15-bot-paso10-20261206-172216.log`.

---

## 3. Paso 4 · el fallo provocado (evidencia real)

Se cambió a propósito la línea 97 de `Tienda/Batalla.cs`:

```csharp
// original
int dano = Math.Max(1, unidad.Ataque + azar.Next(-2, 3) - objetivo.Defensa);

// mutación
int dano = Math.Max(0, unidad.Ataque + azar.Next(-2, 3) - objetivo.Defensa);
```

Resultado:

```text
Tienda.Pruebas.CombateCasosPruebas.Caso3_ElDanoMinimoEsUno [FAIL]
Con error! - Con error: 1, Superado: 0, Omitido: 0, Total: 1, Duración: 5 ms
```

Después se restauró el archivo con `git checkout -- Tienda/Batalla.cs` y la suite volvió a **92/92**. El log completo está en `recursos/evidencias/lab15-paso4-mutacion-20261206-170655.log`.

Esto demuestra lo que pide el laboratorio: **si una prueba falla, el despliegue se detiene antes de tocar el backend** (`desplegar.ps1`, fase 1).

---

## 4. Corrección aplicada a una prueba

La prueba `Caso6_ConVariosHeroesElObjetivoEsElPrimerEnemigoVivo` fallaba porque el `BattleLog` **intercala los ataques de los dos lados**: la segunda entrada era el contraataque del rival, no el segundo ataque propio.

Se corrigió para mirar solo los ataques del héroe propio:

```csharp
var ataquesA1 = r.BattleLog.Where(e => e.Atacante == "A1").ToList();
Assert.Equal("B1", ataquesA1[0].Objetivo);
Assert.Equal("B2", ataquesA1[1].Objetivo);
```

No se cambió la lógica del juego; solo la forma de leer el log.

---

## 5. Cómo usar la escena `pruebas de tareas`

1. Abrir `Assets/Scenes/pruebas de tareas.unity` en Unity.
2. Entrar en **Play**. El panel se instala solo y pausa la batalla de fondo.
3. Botones:
   - **Pasos 1-5 · Todas las pruebas** → lanza `dotnet test -c Release` y muestra el resultado real.
   - **Paso 2-3 · Casos de combate** → filtra `CombateCasosPruebas`.
   - **Paso 8 · Retención de recibos** → filtra `ResilienciaPruebas`.
   - **Paso 6 · Red mala** → sesión completa contra `development` con 12 reintentos y 10 combates.
   - **Paso 7 · Idempotencia (x5)** → repite la misma compra y el mismo combate cinco veces.
   - **Paso 9 · Carga 50 compras** → lanza `bot_carga.py` (solo `development`). Usa el Python portátil de `TEMP` si no hay Python en PATH.
   - **Paso 10 · Carrera 20 jugadores** → lanza `bot_carga.py --escenario carrera` (solo `development`). Igual: usa el Python portátil si hace falta.
   - **Copiar reporte** → copia el resumen y la bitácora al portapapeles para el informe.
   - **Guardar reporte** → escribe el resumen y la bitácora en `recursos/evidencias/lab15-panel-<fecha>.txt`.
   - **Abrir evidencias** → abre `recursos/evidencias`.
   - **Abrir pruebas (bot/red mala)** → abre `recursos/pruebas`.

El panel está en `Assets/Scripts/Online/PruebaResilienciaLab15.cs` y se autoinstala cuando la escena activa se llama `pruebas de tareas`.

La escena también está agregada a **Build Settings** para poder abrirla en una compilación.

---

## 6. Pasos de red: comandos exactos

### Paso 6 · red mala

La forma más confiable en Windows es el **proxy del sistema**. El script lo activa, espera a que corras el Paso 6 y después restaura la configuración anterior:

```powershell
.\recursos\scripts\paso6-con-proxy.ps1 -Latencia 2000 -Perdida 0.3
```

Qué hace:

1. Levanta `red_mala.py` con 2000 ms de latencia y 30 % de pérdida (usa el Python portátil de `TEMP`, no instala nada).
2. Apunta el proxy del usuario a `127.0.0.1:8899`.
3. Te pide que cierres/abras Unity, ejecutes **Paso 6 · Red mala** y captures la consola.
4. Al presionar Enter, restaura el proxy anterior y detiene el proxy local.
5. Muestra cuántas peticiones pasaron por el proxy y cuántos cortes simuló.

> **Importante:** abrí Unity **después** de que el script active el proxy. Si Unity ya estaba abierto, puede seguir usando la conexión directa. Al terminar, cerrá Unity antes de presionar Enter.

**Cómo saber si funcionó:**

- La sesión del Paso 6 tarda bastante más que antes (con 2 s de latencia).
- En la consola de Unity aparecen líneas `fallo intento 1/12`, `OK en intento 2/12`, etc. y la línea final `10 combates seguidos` muestra `reintentos` mayor que 0.
- El script informa `Peticiones que pasaron por el proxy: N` con `N > 0`.

Si el script informa `0` peticiones, Unity no está usando el proxy: cerrá Unity, volvé a ejecutar el script y abrí Unity desde cero. Como alternativa se puede usar Clumsy/Fiddler para agregar latencia y pérdida a nivel de paquete.

Si preferís hacerlo a mano, también sirve:

```powershell
.\recursos\scripts\red-mala.ps1 -Latencia 2000 -Perdida 0.3
```

y configurar **Configuración → Red e Internet → Proxy → Manual** con servidor `127.0.0.1`, puerto `8899`, y `localhost` en excepciones.

El panel muestra:

- tiempo de la sesión completa y **intentos de la sesión** (5 operaciones = sin reintentos),
- intentos por operación (debe reintentar con el **mismo** `idOperacion`),
- los 10 combates seguidos y cuántos reintentos necesitaron.

Si la sesión tarda menos de 10 s y no hubo reintentos, el panel agrega un **AVISO**: probablemente Unity no esté usando el proxy. En ese caso repetí el Paso 6 con el proxy bien activo.

> **Diagnóstico:** la primera captura del Paso 6 mostró `1 intento/s` en todas las operaciones y `reintentos=0`, señal de que Unity no pasó por el proxy. Esa captura quedó en `recursos/evidencias/capturas/diagnostico/` y **no** se usa como evidencia del Paso 6. La evidencia válida es la nueva captura con reintentos.

### Paso 7 · idempotencia

Desde la escena, **Paso 7 · Idempotencia (x5)**. El resultado correcto es **1 héroe** y **una sola aplicación** de cada operación: las compras #2 a #5 y los combates #2 a #5 deben volver con `repetida=true`. El saldo final depende de si el héroe ganó el combate: **150 ORO** si ganó, **0 ORO** si perdió (el premio del `npc_practica_1` es 150 y se acredita una sola vez).

También se puede repetir con el bot:

```powershell
python recursos/pruebas/bot_carga.py --escenario repetir --peticiones 5
```

### Paso 9 · carga

```powershell
python recursos/pruebas/bot_carga.py --escenario compra --peticiones 50
```

Mide p50, p95, p99, errores y operaciones repetidas. El bot crea jugadores anónimos distintos: no hay conflicto entre ellos.

### Paso 10 · carrera

```powershell
python recursos/pruebas/bot_carga.py --escenario carrera --peticiones 2 --jugadores 20
```

Cada jugador intenta **dos compras a la vez** con saldo para una sola. El resultado correcto es:

- `1 éxito` por jugador,
- `0 dobles`,
- `0 sin éxito`.

La protección real es el **write lock** de Cloud Save y el recibo de operación; no se arregla en el cliente.

---

## 7. Pipeline

`recursos/scripts/desplegar.ps1` ya ejecuta las pruebas **antes** de cualquier cambio:

```powershell
$r = Fase-Inicio 1 $total "PRUEBAS LOCALES (sin nube)"
$salida = Invocar-Dotnet @("test", $pruebas, "-c", "Release", "--nologo", "-v", "m")
```

Si `dotnet test` devuelve un código distinto de 0, `Invocar-Dotnet` lanza una excepción, el script entra en el `catch` y **no ejecuta ninguna fase siguiente**. No hay que tocar nada más.

---

## 8. Pendiente para cerrar la entrega

- [x] Actualizar el módulo `Tienda` en `development` y guardar respaldo.
- [x] Ejecutar el **Paso 7** (idempotencia serie y paralelo).
- [x] Ejecutar el **Paso 7** en Unity y guardar la captura (`lab15-paso7-idempotencia-20261206-181950.png`).
- [x] Ejecutar el **Paso 9** (`--peticiones 50`) y guardar percentiles.
- [x] Ejecutar el **Paso 10** (`--jugadores 20`) y guardar el resumen `1 éxito / 0 dobles`.
- [x] Validar el **Paso 6** a nivel backend con latencia y pérdida.
- [x] Ejecutar el **Paso 6** en Unity con el proxy del sistema y guardar la captura con **reintentos > 0** (`lab15-paso6-red-mala-unity-20261206-200232.png` y `lab15-paso6-proxy-resumen-20261206-200256.png`).
- [x] Captura de `dotnet test` en verde (92/92) guardada como `lab15-paso1-5-dotnet-test-92-20261206-180125.png`.
- [ ] Captura de la mutación en rojo: abrir `recursos/evidencias/lab15-paso4-mutacion-resumen.log` y capturar la línea `[FAIL]` (el log ya está incluido en el ZIP).
- [x] Guardar las capturas válidas en `recursos/evidencias/capturas/` (la carpeta `diagnostico/` no entra en el ZIP).
- [ ] Armar `AlexanderVillena_Lab15.zip` con informe, logs y capturas.
- [ ] Subir el ZIP a Canvas.

> Los pasos 6, 7, 9 y 10 ya se ejecutaron contra `development`. Falta solo la captura de la mutación (opcional: el log ya está en el ZIP) y subir el paquete a Canvas. El módulo actualizado también deja listo el panel para repetir los pasos 6 y 7 desde la propia escena.

### Empaquetar la entrega

1. Guardá las capturas en `recursos/evidencias/capturas/`.
2. Ejecutá:

```powershell
.\recursos\scripts\empaquetar-lab15.ps1
```

El ZIP queda en `recursos/evidencias/AlexanderVillena_Lab15.zip` e incluye el informe, las pruebas, el bot, el proxy, los logs y las capturas. Se puede volver a ejecutar las veces que haga falta: reemplaza el ZIP anterior.
