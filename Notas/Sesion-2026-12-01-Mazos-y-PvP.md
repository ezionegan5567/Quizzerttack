# Sesión 2026-12-01 · Mazos, campo de batalla y PvP online

> Nota de sesión. Relacionado: [[Avances del juego]] · [[PartidaOnline]] · [[Sistemas]] · [[Lab01-Autenticacion]].

**Tema:** dejar usable el flujo **Editar Mazo → guardar → pelear**, elegir el mazo al entrar al campo de batalla y poder jugar un **PvP real contra otra persona** desde esa misma pantalla.
**Fecha:** 2026-12-01.
**Estado:** el código compila con **0 errores**; falta la prueba visual en Unity y la partida completa con dos jugadores. Sin commit, sin push y sin despliegues.

---

## 1. Resumen

| Antes | Ahora |
|---|---|
| Las 20 cartas de `SeleccionaMazo` solo tenían imagen y sonido: no se podían seleccionar. | Cada carta reconoce su héroe y su facción; al pulsarla se coloca en un espacio del mazo. |
| **Guardar Mazo**, **Borrar Mazo** y **Mazo Aleatorio** estaban sin conectar. | Los tres botones funcionan y muestran un aviso en pantalla. |
| El mazo no se guardaba en ningún lado. | Se guarda en `PlayerPrefs` (`QuizzerAttack.MazoJugador`) y se recarga al volver al editor. |
| `campo de batalla` no sabía qué mazo usar. | Al entrar en local muestra **CAMPO DE BATALLA** con el mazo guardado, las facciones F1–F4 y “Mazo aleatorio”. |
| Desde el campo de batalla solo se podía practicar en local. | Se añadió **“Jugar contra un jugador online”**: deja el modo local, abre el PvP y busca rival real. |

**La verdad sobre el modo local:** no es entrenamiento online. Es una práctica **a dos lados** (tú mueves Player 1 y Player 2 con el mismo mouse), sin IA y sin servidor. Sirve para aprender las mecánicas, no para simular a un rival humano.

**La verdad sobre el PvP:** es online y contra otra persona, pero **por turnos**, no en tiempo real simultáneo. Cada jugada la valida el servidor.

---

## 2. Flujo de escenas

```text
Lab01-Autenticacion
  ├── Jugar como invitado / Crear cuenta / Ya tengo cuenta
  └── JUGAR → OpeningMainScene   (escenaSiguiente = OpeningMainScene)

OpeningMainScene
  ├── Jugar        → SelectorMazoBatalla.EntrarEnModoLocal = true  → campo de batalla
  ├── Jugar Online → modo local = false
  │                   ├── sin sesión → Lab01-Autenticacion
  │                   └── con sesión → PanelPartidaOnline.PrepararEntradaDesdeMenu() → campo de batalla
  └── Editar Mazo  → SeleccionaMazo
```

- `Assets/Scripts/Ui y Extras/SceneManager.cs` (`ScenesManager`): `Map1()` es **Jugar** local; `JugarOnline()` es la entrada al PvP; `MazoScene()` abre el editor.
- `JugarOnline()` comprueba `Application.CanStreamedLevelBeLoaded("campo de batalla")` antes de cargar.
- `PanelAuthLab01` ya no vuelve a `SampleScene`: el botón **JUGAR** del lobby va a `OpeningMainScene` (campo `escenaSiguiente` de la escena `Lab01-Autenticacion`).

---

## 3. Editor de mazo (`SeleccionaMazo`)

| Archivo | Qué hace |
|---|---|
| `Assets/Scripts/Ui y Extras/CardItem.cs` | Identidad de la carta (`nombreHeroe`, `faccion`), clic → `DeckManager.TryAddCard`, y estado visual de “seleccionada”. |
| `Assets/Scripts/Ui y Extras/DeckManager.cs` | Los **6 espacios** del mazo, quitar carta, guardar, borrar, cargar y llenar al azar. |
| `Assets/Scripts/Ui y Extras/MazosGuardados.cs` | Persistencia en `PlayerPrefs`, clave `QuizzerAttack.MazoJugador`, máximo 6 cartas, sin duplicados. |

Detalles:

- Los botones se conectan **por nombre** de GameObject: `Guardar Mazo Boton`, `Borrar Mazo Boton`, `Mazo Aleatorio Boton` (`DeckManager.ConectarBotones`). No dependen de eventos puestos a mano en la escena.
- **Guardar Mazo** guarda los héroes elegidos y avisa “Mazo guardado (N cartas)”.
- **Borrar Mazo** limpia los espacios, borra la clave y avisa.
- **Mazo Aleatorio** elige 6 cartas distintas del carrusel y avisa “Pulsa Guardar Mazo”.
- Al volver a `SeleccionaMazo`, `DeckManager` repinta el mazo guardado en los espacios.
- Los nombres de héroe se normalizan igual que en `DatosFacciones` (`Guerrero del hacha`, `Curandero`, `Muñeco poseído`, etc.) para que las stats y las facciones coincidan.

---

## 4. Campo de batalla local

`Assets/Scripts/Combate/SelectorMazoBatalla.cs` se crea solo al cargar `campo de batalla` en modo local (`RuntimeInitializeOnLoadMethod`), siempre que `EntrarEnModoLocal` sea `true` y exista `GestorTurnos`.

La pantalla **CAMPO DE BATALLA** ofrece:

| Opción | Qué hace |
|---|---|
| **Jugar contra un jugador online** | PvP real (solo con `UGS_ON`). Recarga la escena en modo online y busca rival automáticamente. |
| **Mi mazo guardado** | Usa las cartas guardadas del jugador. |
| **Facción 1 · Roja** … **Facción 4 · Dorada** | Carga los 5 héroes de esa facción. |
| **Mazo aleatorio** | Elige una facción al azar. |

Al elegir una opción local:

1. `MazoFaccion.PrepararMazoLocal()` carga las cartas del jugador en `cartasP1`.
2. El rival recibe otra facción (distinta cuando se puede) en `cartasP2`.
3. Se fija `gestor.faccionP1/faccionP2`.
4. `MonedaInicial.ReiniciarTirada()` lanza la moneda y empieza la partida.

**Límite:** el campo de batalla tiene **5 espacios por jugador**. Si el mazo guardado tiene 6 cartas, se usan las 5 primeras y la pantalla lo avisa.

**Moneda:** `MonedaInicial.EsperarSeleccionDeMazo` evita que la moneda se lance antes de elegir. Al elegir, `ReiniciarTirada()` vuelve a arrancar la rutina.

---

## 5. PvP online desde el campo de batalla

### 5.1 Dos entradas

| Camino | Búsqueda |
|---|---|
| **Jugar Online** del menú | Abre la sala; el jugador pulsa **Buscar rival** (así puede cambiar de perfil antes). |
| **Jugar** → **CAMPO DE BATALLA** → **Jugar contra un jugador online** | Recarga la escena en modo online y **busca rival automáticamente**. |

### 5.2 Piezas

| Archivo | Papel |
|---|---|
| `Assets/Scripts/Online/Partida/PanelPartidaOnline.cs` | Sala/lobby PvP: sesión, buscar rival, crear/unirse por código, reanudar, cancelar, abandonar. Cuando la vista llega a `EnJuego`, llama a `EscenaOnline.Activar()` y oculta la sala. |
| `Assets/Scripts/Online/Partida/EscenaOnline.cs` | Pinta la partida autoritativa en la escena real. Silencia `GestorTurnos`, `Temporizador` y `MonedaInicial`; prepara las manos desde `MiFaccion`/`RivalFaccion`; manda los clics al servidor; dibuja el quiz del servidor. |
| `Assets/Scripts/Online/Partida/ModoOnline.cs` | Ganchos estáticos entre `CartaSeleccion`/`Peleador` y `EscenaOnline`. Si `Activo` es `false`, el juego local no cambia. |
| `Assets/Scripts/Combate/MazoFaccion.cs` | `PrepararManosOnline(faccionLocal, faccionRival)` para el PvP; `PrepararMazoLocal(...)` para la práctica. |
| `Assets/Scripts/Online/Partida/PartidaOnlineService.cs` | Llamadas Cloud Code, `requestId`, handshake y push. |
| `PartidaOnline/Core/GameProtocol.cs` + `Assets/Scripts/Online/Partida/PartidaDto.cs` | Versión del protocolo: **3** en las dos mitades. |

### 5.3 Qué pasa al emparejar

1. El servidor responde con una `VistaPartidaDto` en estado `EnJuego`.
2. `PanelPartidaOnline.IntentarEntrarAlCombate()` llama a `EscenaOnline.Activar(servicio)`.
3. `EscenaOnline` silencia lo local y prepara las dos manos con las facciones que asignó el servidor.
4. Cada clic de carta/habilidad se envía al servidor; la escena solo dibuja la vista que vuelve.
5. El quiz también viene del servidor (el cliente no ve la respuesta correcta).
6. Si el jugador recarga la escena, vuelve al modo local.

### 5.4 Cambio de perfil seguro

`PanelPartidaOnline.CambiarPerfilAsync()` ahora cancela la búsqueda (`CancelQuickMatch`) antes de olvidar la partida y volver a iniciar sesión. Así no queda una búsqueda huérfana en el servidor al cambiar de jugador.

---

## 6. Local vs online (la verdad)

| Punto | Práctica local | PvP online |
|---|---|---|
| Rival | Tú mueves los dos lados; no hay IA | Otra persona conectada |
| Cartas | Mazo guardado o facción elegida | Facción asignada por el servidor |
| Reglas | `GestorTurnos` en el cliente | Cloud Code (`QuizzerMatch`) |
| Quiz | Banco local (`QuizHabilidades`) | Pregunta sorteada por el servidor |
| Progreso/rango | No | Sí, si el servidor lo registra |
| Tiempo | Por turnos locales | Por turnos, con plazo del servidor |

**Consecuencia:** practicar en local sirve para aprender a colocar, elegir habilidades y pelear; **no** usa tu mazo guardado en online ni simula a un rival humano. Para que el mazo guardado se use en PvP habría que cambiar el servidor, y eso no se hizo.

---

## 7. Verificación y estado

- **Compilación:** `dotnet build Assembly-CSharp.csproj` → **0 errores**. Para compilar los archivos nuevos se añadieron temporalmente a `Assembly-CSharp.csproj`; Unity los regenera al abrir el proyecto.
- **No probado en Unity por el agente:** falta abrir el editor, guardar un mazo y jugar la partida de dos jugadores.
- **Development:** `QuizzerMatch` con **protocolo 3** desplegado; el handshake responde, “Buscar rival” empareja y la partida empieza.
- **Production:** `QuizzerMatch` sigue en **versión 1**; el cliente pide 3. Si se cambia el entorno a `production`, el handshake dirá “cliente 3, servidor 1”. No se desplegó nada.
- **Pruebas locales de `QuizzerMatch`:** 69 OK, **2 fallan** y 1 omitida. Fallan `Lados_CadaJugadorUsaLaManoDeSuFaccion_ConUnMensajeSiNoSePuede` y `Intimidar_BajaElAtaqueDelEnemigoDelCarril`.
- **Escena `Lab01-Autenticacion`:** `entorno: development`, `escenaSiguiente: OpeningMainScene`.

---

## 8. Cómo probarlo

### Prueba de una persona

1. Unity → menú principal → **Editar Mazo**.
2. Elegir cartas → **Guardar Mazo**.
3. Volver → **Jugar**.
4. Debe salir **CAMPO DE BATALLA** → **Mi mazo guardado**.
5. Verificar que aparecen las cartas elegidas y que se lanza la moneda.

### Prueba de PvP (dos identidades)

1. Abrir dos instancias, dos builds o dos PCs.
2. En cada una: menú → **Jugar Online**.
3. En una, cambiar el perfil (por ejemplo `principal` y `jugador2`).
4. Pulsar **Buscar rival** en las dos.
5. Cuando empareje, la sala se cierra y aparece el campo de batalla en las dos.
6. Jugar varios turnos y comprobar que el rival ve sus jugadas.

**Ojo:** si las dos instancias usan el mismo perfil, el servidor las ve como el mismo jugador. Para probar hacen falta identidades distintas. La opción nueva del campo de batalla busca sola con el perfil actual; el camino **Jugar Online** permite cambiar perfil antes de buscar.

---

## 9. Archivos tocados en esta sesión

| Archivo | Cambio |
|---|---|
| `Assets/Scripts/Combate/SelectorMazoBatalla.cs` | **Nuevo.** Pantalla CAMPO DE BATALLA y opción de PvP online. |
| `Assets/Scripts/Ui y Extras/MazosGuardados.cs` | **Nuevo.** Persistencia del mazo en `PlayerPrefs`. |
| `Assets/Scripts/Combate/MazoFaccion.cs` | `PrepararMazoLocal`, `PrepararManosOnline`, carga por lista de nombres. |
| `Assets/Scripts/Combate/MonedaInicial.cs` | Espera la selección de mazo y permite reiniciar la tirada. |
| `Assets/Scripts/Ui y Extras/SceneManager.cs` | Distingue **Jugar** (local) de **Jugar Online** (PvP). |
| `Assets/Scripts/Ui y Extras/CardItem.cs` | Selección de cartas y datos de héroe/facción. |
| `Assets/Scripts/Ui y Extras/DeckManager.cs` | Guardar, borrar, cargar, aleatorio y avisos. |
| `Assets/Scripts/Online/Partida/PanelPartidaOnline.cs` | Entrada desde el campo de batalla, búsqueda automática y cambio de perfil seguro. |
| `Assets/Scripts/Online/Auth/PanelAuthLab01.cs` | El botón JUGAR del lobby va a `OpeningMainScene`. |
| `Assets/Scenes/Lab01-Autenticacion.unity` | `escenaSiguiente = OpeningMainScene`. |
| `Assets/Scenes/OpeningMainScene.unity` | Botones **Jugar** y **Jugar Online** conectados a `ScenesManager`. |

---

## 10. Pendientes

- [ ] Probar en Unity el flujo **Editar Mazo → Guardar → Jugar → Mi mazo guardado**.
- [ ] Probar una partida PvP completa con dos identidades (development).
- [ ] Probar reanudar, cancelar búsqueda y “una partida a la vez”.
- [ ] Corregir las 2 pruebas que fallan en `PartidaOnline/TestProject`.
- [ ] Desplegar `QuizzerMatch` **v3** en `production` y verificar el handshake.
- [ ] Decidir si el PvP online debe usar el mazo guardado (requiere cambios de servidor).
- [ ] Commit y push de los cambios locales.
- [ ] Cerrar Lab14 (despliegue `Tienda` en producción + ZIP) y Lab13 (capturas + ZIP + Canvas).
