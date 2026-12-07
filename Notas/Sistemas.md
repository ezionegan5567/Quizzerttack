# Sistemas del juego

> Actualizado 2026-12-01 — verificado contra `Assets/Scripts/`.

## Organización de scripts (carpetas separadas)
- `Assets/Scripts/Combate/`: los 10 del juego de cartas (Moneda, Gestor, Temporizador, MazoFaccion, DatosFacciones, CartaSeleccion, CartaHover, Peleador, QuizHabilidades, GaleriaArte).
- `Assets/Scripts/Online/`: capacidades de base de datos compartida (RegistroDefensivo, ClienteNube, SimuladorBatalla, PanelRegistros) y los clientes de los Labs 08–11 (UgsRival, UgsDefensa, ProgresionCliente, RankingCliente, ReproductorCombate, paneles y demos). Ver sección de abajo.
- `Assets/Scripts/Online/Partida/`: la **partida online por turnos** (`PartidaDto`, `PartidaOnlineService`, `PanelPartidaOnline`, `EscenaOnline`, `ModoOnline`), que habla con el módulo Cloud Code `QuizzerMatch` (`PartidaOnline/`). Detalle en [[PartidaOnline]].
- `Assets/Scripts/Ui y Extras/`: menú y mazos (`SceneManager`, `CardItem`, `DeckManager`, `MazosGuardados`, `PauseManager`). El editor de mazo guarda en `PlayerPrefs`.

## Online (Scripts/Online) — base de datos compartida
- `RegistroDefensivo.cs`: registro de escuadrón defensivo (id, jugador, facción, fecha, 5 peleadores con stats). No es MonoBehaviour. `ToJson` / `ListaDesdeJson` (parsea el mapa `{id:{...}}` de Firebase cortando por balance de llaves) / `DesdeCartas` (lee tus 5 CartaSeleccion) / `Sanear`.
- `ClienteNube.cs`: habla con Firebase RTDB por REST (no SDK). `urlBase` en Inspector (PASO 4 del plan). `PUT registros/{id}.json` para publicar mi escuadrón; `GET registros.json` para descargar la lista. id = nombre saneado en minúsculas → republicar sobrescribe tu propio registro.
- `SimuladorBatalla.cs`: batalla automática REUSANDO el motor real de Peleador. Raíz temporal "BatallaSimulada" que se destruye. Peleadores con `esSimulacion=true`: sin panel/barra (`Peleador.Start` corta si esSimulacion), aislados de los peleadores reales (filtro en EnemigoEnCarril, EquipoAliado/Enemigo, HayTaunt, HayEnemigoEnCarril). `PrepararSimulacion(idx)` marca habilidad sin quiz. `MejorIndiceSimulacion` elige daño > área > dúples > cura. Hasta 40 rondas (atacan → tick dots → reinicio). Mi lado: cartas P1 de escena (o roster F1 default).
- `PanelRegistros.cs`: panel UI (sortingOrder 250), se abre con F9. Botones: Actualizar registros / Publicar mi escuadrón; por cada registro: Simular → `SimuladorBatalla.Simular` con resultado en texto; Combatir → carga el escuadrón como P2 real (llena `cartasPlayer2` + facción + `ReiniciarContraRegistro`). Montaje: GameObject vacío "Registros" + este script (ClienteNube se añade solo si falta).
- `GestorTurnos.ReiniciarContraRegistro()`: destruye peleadores, resetea cartas, fase 1.
- `CartaSeleccion.RefrescarSprite()`: re-lee sprite tras cambiar nombre (lo usa Combatir).
- Nota: probado 2026-10-19 — publicar, listar, simular y combatir funcionando con Firebase (`https://quizzerttack-default-rtdb.firebaseio.com`, us-central1, reglas solo en nodo `registros/*`). Sin URL configurada el panel avisa y no crashea. F9 usa `Keyboard.current.f9Key` si el proyecto está en Input System (legacy `Input.GetKeyDown` solo en modo Both/Old).

## Partida online (Scripts/Online/Partida) — turnos contra Cloud Code

Detalle completo en [[PartidaOnline]]. Todo compila bajo `#if UGS_ON` (Standalone) salvo el DTO.

- `PartidaDto.cs`: **espejo del contrato** con el módulo `QuizzerMatch` (`Core/Vista.cs` y `Core/GameProtocol.cs`). `GameProtocol.Version = 3` (handshake: si el servidor devuelve otra, el panel no pinta nada) y `TipoPush.MatchUpdated = "match_updated"`. Contiene `VistaPartidaDto` y los DTO de la vista; **no** depende de Unity (por eso la compila también `TestProject`).
- `PartidaOnlineService.cs`: las llamadas (`CreateMatch`, `JoinMatch`, `GetMatchState`, `PlayMove`, `BuscarRival`/`QuickMatch`, `CancelarBusqueda`, `ReanudarActiva`) con `CloudCodeService.Instance.CallModuleEndpointAsync<T>("QuizzerMatch", ...)`. `Llamar()` inyecta `matchId` y **custodia el `requestId`** de la operación pendiente (reintentar reenvía el mismo, para la idempotencia del servidor); `Mover()` manda **siempre** los 10 parámetros de `PlayMove` porque los que el `tipo` no usa el servidor los ignora. `SuscribirPushAsync()` → `SubscribeToPlayerMessagesAsync` con `MessageReceived` (levanta `HayAvisoPush`), `ConnectionStateChanged`, `Kicked` (`NecesitaResuscribir`) y `Error`. `Reanudar(codigo)` = reconexión: sólo el código.
- `PanelPartidaOnline.cs`: sala/lobby IMGUI (**F7**), en el GameObject `Registros`. Crear / unirse / consultar / reanudar / buscar rival / cancelar, cambio de perfil seguro (cancela la cola antes) y **sondeo de respaldo cada ~10 s** (`IntervaloSondeoSeg`) mientras la partida esté activa. Entra desde **Jugar Online** (búsqueda manual) o desde **CAMPO DE BATALLA** (búsqueda automática). No decide reglas: cuando la vista llega a `EnJuego`, llama a `EscenaOnline.Activar()` y se oculta.
- `EscenaOnline.cs`: pinta la `VistaPartidaDto` en la escena real. Silencia `GestorTurnos`, `Temporizador` y `MonedaInicial`; prepara las manos con `MazoFaccion.PrepararManosOnline(MiFaccion, RivalFaccion)`; coloca/actualiza/quita peleadores y manda los clics al servidor. El quiz sale de la vista del servidor. `ModoOnline.cs` son los ganchos estáticos que usan `CartaSeleccion` y `Peleador`.
- El servidor está en `PartidaOnline/` (`Core` compartido + `Project` módulo + `TestProject`). Se despliega con `ugs deploy PartidaOnline/QuizzerMatch.sln` y necesita su `Project/Properties/PublishProfiles/main.pubxml`. Development está en protocolo **3**; production sigue en **1**. Pruebas actuales: 69 OK, 2 fallan, 1 omitida.

## Estructura gameplay (estilo PvZ Heroes)
- **Moneda inicial** (`MonedaInicial.cs`): fase 0, cartas apagadas y timer pausado. Gira `duracionGiro 2.5s` a `720°/s`, texto quién primero/segundo, espera `pausaResultado 1.5s`, luego oculta texto + moneda y llama `IniciarJuego(primero)`. Auto-crea `TextoMoneda` si falta.
- **Fase 1**: coloca el primero (cartas). Botón Pasar o timer 30s → Fase 2.
- **Fase 2**: coloca el segundo. Pasar/timer → Fase 3 (cartas apagadas con `SetCartas(...,false)`).
- **Fase 3**: habilidades del primero (hover panel, clic fija, quiz ±10%): solo PREPARA (`multGuardado + indice`), no daña.
- **Fase 4**: habilidades del segundo (igual). Pasar → Fase 5.
- **Fase 5**: PELEA AUTOMÁTICA con lo preparado. Orden: P1 por `indiceCasilla`, luego P2 (`Sort` por `jugadorDueno` + `indiceCasilla`). Solo ejecuta si `HabilidadLista() && PuedePelear()` (vivo + sin Parálisis/Incapacitar). Carril/taunt/invisible respetados (`EnemigoEnCarril`: taunt > mismo carril > primero vivo). Pasar = verificar. Timer pausado en Fase 5.
- **Verificación** (`VerificarFin`): pierde quien quede sin cartas sin usar Y sin peleadores vivos (5 cartas por jugador). Gana quien aún tenga cartas o luchadores. Empate si ninguno sigue. Si ambos siguen → nueva ronda Fase 1 (vida se mantiene, ataque/color/habilidad se restauran con `TickRonda() + ReiniciarPeleador()`, estáticos limpiados).
- **Timer** (`Temporizador.cs` 30s `tiempoInicial`): pausado en moneda y Fase 5, se reinicia cada fase (`IniciarTemporizador`), al agotarse `PasarTurno()`. Formato `tiempo: mm:ss`.

## Scripts en Assets/Scripts/Combate/
- `MonedaInicial.cs`: moneda UI dentro del Canvas + texto, se ocultan al elegir. Tiempos editables en Inspector. `EsperarSeleccionDeMazo` permite que el selector de mazo retrase la tirada; `ReiniciarTirada()` la relanza cuando el jugador ya eligió.
- `GestorTurnos.cs`: fases 0-5, `jugadorInicial`, `IniciarJuego()`, `PasarTurno()`, `IniciarPelea()`, `VerificarFin()`, `NuevaRonda()` (tick efectos + reinicio), `TerminarJuego()` (texto turno + resultado, apaga timer y botón). Dueño auto por array + nombre (`AsignarDuenos`), conteo escena (`ContarCartasEscena`). `faccionP1/faccionP2` (default F1/F2) + `PuedeUsarCarta()`.
- `DatosFacciones.cs`: base de datos 20 peleadores x4 habilidades (`InfoHabilidad`: efecto, objetivo, valor, duración, efecto2, robo, fuego) + pasivas (`ContadorDevolver` en Lanza, `ContadorSangre` en Vampiro) + stats. `Get()`, `GetStats()`, `Clave()`, `SpriteDe()` (carga `Resources/Arte/`).
- `MazoFaccion.cs`: `F1-F4/Random` por grupo (`faccionP1/faccionP2`, `cartasP1/cartasP2`), `Resolver()` + `CargarMazo()` en `Awake`. Llena las 5 cartas (nombre, stats, dueño, facción). `PrepararMazoLocal(nombres, faccionMano, faccionRival)` carga las cartas guardadas del jugador y completa la mano; `PrepararManosOnline(faccionLocal, faccionRival)` prepara las dos manos del PvP con lo que asigna el servidor.
- `SelectorMazoBatalla.cs`: pantalla **CAMPO DE BATALLA** creada en runtime al entrar en local. Opciones: mazo guardado, F1–F4, aleatorio y (con `UGS_ON`) **Jugar contra un jugador online**. Pausa `GestorTurnos`/`MonedaInicial` mientras se elige.
- `CartaSeleccion.cs`: clic spawnea en primer punto libre (hijo del punto, `indiceCasilla=i`), roja + bloqueada, valida `Button.interactable` + fase 1/2 + turno + facción. Punto ocupado = `childCount>0` o `OverlapCircle 0.4` con Peleador. Tinte F1-F4, sprite auto vía Galería (arte de campo según `jugadorDueno`: P1 izquierda / P2 derecha).
- `CartaHover.cs`: panel `sortingOrder 100`, sube 100, trae al frente. Muestra vida/ataque + 4 Habs desde `DatosFacciones`. Sin fortalezas/debilidades; bloqueado si usada o apagada.
- `Peleador.cs`: motor de efectos + esquiva por Velocidad (máx 40%, Puntería la ignora, Lentitud la quita) + barra de vida encima (WorldSpace, sorting 50, verde/amarillo/rojo). Stats y 4 Habs desde `DatosFacciones` (también en Inspector con `OnValidate`). Panel auto sorting 100 (240x170 +34 por hab), hover/clic fija y bloquea otros (`seleccionadoActual`), gris al preparar, quiz ±10%, pelea Fase 5. `TickRonda()` aplica dots/Hot y baja duraciones.
- `QuizHabilidades.cs`: banco editable (40 preguntas en código), panel sorting 200 (400x350), pregunta random, 4 botones, callback `bool correcta`. Sin banco → auto-correcta.
- `Temporizador.cs`: 30s, `gestor` auto (`FindFirstObjectByType`), `TiempoAgotado()` → `PasarTurno()`, `Iniciar/Pausar/Reanudar`.
- `GaleriaArte.cs`: singleton `Instance` en objeto "Galeria" escena. 20 sprites carta + 20 campo P1 "izquierda" (`XxxCampo`) + 20 campo P2 "derecha" (`XxxCampoP2`). `Get(nombre, enCampo, jugador)` + `Buscar(nombre, enCampo, jugador)` con fallback: campo P2 vacío → campo P1 → carta → `Resources/Arte/`. El jugador que invoca decide el lado (1=izq, 2=der).

## Mazos y menú (Scripts/Ui y Extras)
- `SceneManager.cs` (`ScenesManager`): **Jugar** → `SelectorMazoBatalla.EntrarEnModoLocal = true` y carga `campo de batalla`; **Jugar Online** → modo local `false`, sin sesión manda a `Lab01-Autenticacion`, con sesión llama a `PanelPartidaOnline.PrepararEntradaDesdeMenu()`; **Editar Mazo** → `SeleccionaMazo`.
- `CardItem.cs`: identidad de la carta (`nombreHeroe`, `faccion`) y clic para añadirla al mazo.
- `DeckManager.cs`: 6 espacios, quitar carta, **Guardar Mazo** / **Borrar Mazo** / **Mazo Aleatorio** conectados por nombre de GameObject, avisos en pantalla y recarga del mazo guardado.
- `MazosGuardados.cs`: persistencia en `PlayerPrefs`, clave `QuizzerAttack.MazoJugador`, máximo 6 cartas sin duplicados.
- **Límite:** el campo de batalla tiene 5 espacios por jugador; con 6 cartas guardadas se usan las 5 primeras.

## Datos
- Ver [[Cartas-Heroes]] para cartas y [[Facciones]] para los 20 (stats y efectos verificados).
- Stats: tanques 150 (Lanza/Escudero), DPS frágil 80-85 (Asesino/Cazador/Pistolero/Arquero), medios 100-125, soportes 90-95.
- Quiz banco: 40 preguntas en `QuizHabilidades.banco` (editar en Inspector, campos `pregunta/respuestas[4]/indiceCorrecta`).
- Casillas: `indiceCasilla` 0-2 por lado (3 puntos por jugador en orden izq→der). Carril espejo: `indiceCasilla` igual en ambos lados pelea entre sí, si no hay → primero vivo, taunt roba todo.
- Sorting Canvas: quiz 200 > panel habilidad/carta 100 > barra vida 50.

## Pendientes
- [ ] Push de la partida online con **dos Editores** (actividad 8) y actividades 5–13 de `docs/PRUEBAS.md`
- [x] Partida online en la escena real: `EscenaOnline` pinta la `VistaPartidaDto`; el panel F7 queda como sala/lobby (2026-12-01)
- [ ] Desplegar `QuizzerMatch` protocolo **3** en `production` (hoy v1)
- [ ] Probar en Unity el flujo de mazos y una partida PvP completa con dos identidades (2026-12-01)
- [ ] Fase 5 con animación de pelea (ahora instantánea en `IniciarPelea`)
- [ ] Sonido al seleccionar / quiz correcta
- [ ] Pantalla fin de juego con botón reinicio (ahora solo `textoTurno/textoResultado`)
- [x] Panel habilidad se cierra al responder quiz
- [x] P2 seleccionable cuando moneda lo elige
- [x] 10 cartas con datos F1/F2 puestos en escena + MazoFaccion
- [x] Facción fija por jugador (`faccionP1/faccionP2` + `PuedeUsarCarta`)
- [x] 20 peleadores con 4 habilidades en DatosFacciones + motor de efectos
- [x] Barra de vida + esquiva por velocidad + tinte por facción + Galería arte
