# Cómo leer y modificar ChainFall

## 1. Mapa mental

Lee primero `GameBootstrap.Awake`, `MatchAuthority.TrySubmit` y `PuzzleSession.AdvanceOneTick`. Es suficiente para ubicar composición, entrada y reglas. Luego abre la vista, el preset o el fixture correspondiente al cambio. [Mapa de assemblies y patrones](../Architecture/Overview.md)

```text
Escena y presets → Bootstrap → controlador local → autoridad → sesión → tablero
Gestos                     → solicitudes ────────────┘
Presentación ← lecturas y eventos
Almacenamiento ← perfil ← resultado local
```

## 2. Flujos reales

1. **Inicio.** `GameBootstrap.Awake` valida el tema y el wordmark, crea el controlador, carga el perfil por el adaptador JSON y enlaza vistas y comandos. `MatchAuthority.CreateSurvival` crea una sesión. `PanelRowGenerator.CreateBoard` siembra la apertura y `CreatePreview` genera la fila siguiente.
2. **Swap y raise.** `PuzzleInputView` interpreta el gesto y su buffer. `RaiseInputView` traduce pulsación y repetición. Ambos usan `PuzzlePlayerInput`. `MatchAuthority.TrySubmit` identifica el slot y pasa el comando al Core. `PuzzleSession.TrySwap` y `BoardState.TrySwap` validan y reservan dos posiciones. `TryRequestRaise` acepta una subida o una intención acotada al buffer.
3. **Tick, match y gravedad.** El controlador local o el coordinador de competición avanza la autoridad. `PuzzleSession.AdvanceOneTick` completa transiciones, convierte capas pendientes, avanza gravedad, confirma clears, detecta nuevos matches y limpia causas asentadas. `BoardState.ScanMatches` identifica líneas. `FindOrMergeChainForCurrentClear` vincula causas. `CommitCompletedClears` suma puntos. El final del tick evalúa stop, techo y ascenso.
4. **Ataques.** `CloseChains` convierte combo y cadena en rectángulos con `AttackRules`. En supervivencia, estos rectángulos demoran la presión del rival. `ScheduleSurvivalPressureVolley` encola presión y `TryDeliverQueuedGarbage` intenta colocar la primera pieza elegible. En Versus, la autoridad mueve los lotes entre tableros una vez resuelto el tick en ambos.
5. **Presentación.** `DispatchEvents` alimenta HUD, tablero, VFX y audio. `RefreshViews` usa reloj interpolado y `IPuzzleReadView`. Una animación muestra un cambio ya decidido por Core.
6. **Resultado.** En supervivencia, `EndRun` emite derrota y un `RunResult` local. El controlador lo entrega una vez. En Versus, la autoridad resuelve victoria o empate por top-out. Bootstrap solo guarda el récord de supervivencia. La suspensión da una oportunidad de flush al perfil, independientemente de la pausa de la simulación.

## 3. Componentes esenciales

Las rutas parten de la raíz. Los contratos de [gameplay](../Architecture/Gameplay.md), [autoridad](../Architecture/MatchAuthority.md), [presentación](../Architecture/Presentation.md) y [perfil](../Architecture/Persistence.md) detallan invariantes y límites.

| Ruta | Dueño, llamadas y momento de cambio |
| --- | --- |
| `Assets/Game/Bootstrap/GameBootstrap.cs` | `Awake`, `BindRun`, `DispatchEvents` y callbacks de aplicación. Depende del enlace serializado, Core y Profile. Modifícalo para componer o conectar; las reglas del juego pertenecen a Core. |
| `Assets/Game/Features/Puzzle/Core/Application/PuzzleSessionController.cs` | Dueño del acumulador por frame, reinicio local y entrega terminal. Bootstrap usa `AdvanceFrame` y `TryTakeResult`. Ajusta integración con el loop Unity aquí; el orden de resolución está en la sesión. |
| `Assets/Game/Features/Puzzle/Core/Application/MatchAuthority.cs` | Dueño de participantes y resultado de versus. Acepta solicitudes y actúa sobre sesiones, entrega lotes y drena eventos. Modifica coordinación y adjudicación aquí; el transporte externo no entra en este archivo. |
| `Assets/Game/Features/Puzzle/Core/Domain/PuzzleSession.cs` | Dueña de relojes, score, clears, causas activas, preview y cola de entrada. `AdvanceOneTick`, `DetectClear`, `CloseChains` y `TryDeliverQueuedGarbage`. Modifica la secuencia o regla de partida aquí; la vista y el formato de disco quedan fuera. |
| `Assets/Game/Features/Puzzle/Core/Domain/BoardState.cs` | Dueño de celdas, huellas y fases. La sesión invoca `TrySwap`, `AdvanceGravity`, `ScanMatches`, `BeginClear` y `CompleteConversions`. Cambia elegibilidad, gravedad o geometría aquí; la adjudicación de partida reside en su autoridad. |
| `Assets/Game/Features/Puzzle/Core/Domain/PanelRowGenerator.cs` | Posee el stream de selección de paneles y usa `MatchRandom`. Crea apertura, preview y colores de conversión. Cambia restricciones de generación aquí; sprites y colores de UI viven en el tema. |
| `Assets/Game/Features/Puzzle/Core/Domain/SurvivalPressure.cs` | Posee agenda, contador, stream y retardo de oleadas de supervivencia. Depende de su preset y `AttackRules`. Edita el asset para ajustar balance. Un oponente humano tiene su propia sesión y usa la autoridad. |
| `Assets/Game/Features/Puzzle/Core/Domain/AttackRules.cs` | Convierte combo y profundidad de cadena en rectángulos válidos. Se usa desde sesión y presión. Cambia formas y tamaños aquí cuando cambie una regla; frecuencia, avisos y retardo se ajustan en el preset. |
| `Assets/Game/Features/Puzzle/Presentation/PuzzleInputView.cs` y `Assets/Game/Features/Puzzle/Presentation/RaiseInputView.cs` | Dueños de captura, umbrales, repetición y ancla de gesto. Solicitan acciones a `PuzzlePlayerInput`. Cambia ergonomía con campos serializados; la legalidad final del movimiento se resuelve en C#. |
| `Assets/Game/Features/Puzzle/Presentation/PuzzleBoardView.cs`, `Assets/Game/Features/Puzzle/Presentation/PuzzleHudView.cs` | Consumen lecturas y eventos. Dueños de vistas por ID, pools, layouts y texto. Cambia composición, lectura del estado o continuidad visual aquí. |
| `Assets/Game/Features/Puzzle/Presentation/PuzzleEffectsView.cs`, `Assets/Game/Features/Puzzle/Presentation/PuzzleAudio.cs` | Poseen efectos efímeros y voces. Bootstrap llama a `Receive` con efectos confirmados. Modifica las señales visuales o clips aquí; no generan ataques ni puntos. |
| `Assets/Game/Features/Puzzle/Authoring/PuzzleConfigAsset.cs` | Traduce los valores autorados de `EndlessPuzzleConfig.asset` a configuración C# validada. Añade un campo cuando sea un ajuste real de balance. La configuración efectiva se congela al componer. |
| `Assets/Game/Features/Puzzle/Authoring/Editor/PuzzleSceneAuthoring.cs` | Entrada de reconstrucción del Editor. Vincula configuración, tema, cámara, prefabs y Canvas. Cambia el generador si quieres reproducir una edición de escena. Regenerar es una operación aparte. |
| `Assets/Game/Features/Profile/Application/ProfileService.cs`, `Assets/Game/Features/Profile/Persistence/LocalProfileStore.cs` | Servicio posee récord y pendiente. El adaptador posee archivos y DTO. Cambia política de progreso en el servicio y validación de disco en el adaptador. |
| `Assets/Game/Tests/EditMode/` | Sesión, competición, autoridad, perfil y wiring. Usa los fixtures que prueben la frontera afectada. [Procedimiento](../Workflows/Validation.md) |

## 4. Guía práctica

- **Timings, dificultad, puntuación y presión.** Empieza por [Configuration](Configuration.md). Ajusta primero el preset. Si cambias una fórmula, el orden de resolución o la tabla de formas, edita Core y añade el fixture de regla.
- **Paneles nuevos y mecánicas originales.** Empieza con un caso determinista. Identifica si la mecánica cambia comando, reglas, transición o adjudicación. Extiende ese dueño y proyecta solo los datos visuales necesarios. Un panel nuevo requiere revisar coincidencias, generación, tema y assets. En BoardSnapshot.cs, PanelKinds concentra el orden de familias y los tres bits por panel revelado. Amplía el formato cuando el nuevo valor no quepa en ese ancho y ajusta el fixture que comprueba caras y marcas del preset. Define qué comparte con los paneles actuales antes de generalizar.
- **Presentación y audio.** Usa el tema para valores de apariencia y asignaciones de escena para art, HUD y audio. Si hace falta una señal nueva, nómbrala por su significado. Verifica wiring y poses en EditMode y deja la percepción para revisión manual.
- **Compatibilidad.** Consulta el apartado de marca antes de cambiar nombres visibles. Conserva las referencias serializadas durante renombrados y verifica por hashes, GUID y FileID.

## Gameplay Lab

En Assets/Game/Bootstrap/GameBootstrap.cs, OpenLab pausa conservando el estado previo y ApplyLab prepara un controlador nuevo antes de intercambiarlo. En Assets/Game/Features/Puzzle/Presentation, GameplayLabView recoge entradas y ScenarioBoardEditor edita entidades completas. GameplayLabDraft en Authoring convierte datos validados a parámetros del Core. ScenarioSetup en Core/Domain valida y materializa el tablero inicial. AttackRules conserva generación y geometría de ataques.

## Competición

Abre `Assets/Game/Bootstrap/GameBootstrap.Competition.cs` para seguir el menú, las dos vistas y los controles. `StartAi` prepara el rival en Core. `Connect` crea `OnlineMatch` solo al solicitar una sala. Sigue la red en `Assets/Game/Multiplayer/Unity` y el canal puro en `Assets/Game/Multiplayer/Protocol`. Consulta [autoridad](../Architecture/MatchAuthority.md), [IA](../Architecture/ArtificialIntelligence.md) y [online](../Architecture/Multiplayer.md).

Para escenarios sigue PuzzleInspectors, GameplayScenarioConfigAsset y ScenarioBoardEditor. Para investigación consulta [BalanceCampaign](Balance.md) y [resultados y recomendaciones](Balance-Results.md). El acceso a Gameplay Lab parte del menú principal.
