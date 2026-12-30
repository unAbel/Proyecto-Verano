# Configuración de ChainFall

Abre `Assets/Game/Scenes/Puzzle.unity`. Las rutas de esta guía parten de la raíz del proyecto. El objeto raíz `GameBootstrap` referencia el preset de gameplay, el tema y las vistas. Duplica el asset de configuración o el de tema y cambia su referencia en `GameBootstrap` para comparar variantes.

## Escena, prefabs y recursos

| Recurso | Ruta exacta | Qué se edita |
| --- | --- | --- |
| Escena jugable | `Assets/Game/Scenes/Puzzle.unity` | Composición portrait, referencias al preset y al tema, HUD, avisos, botones y modales. |
| Cámara | `Assets/Game/Scenes/Puzzle.unity` → `GameplayCamera` | Camera ortográfica activa en Display 1 (`targetDisplay = 0`), viewport completo sin RenderTexture, fondo sólido y un AudioListener. La cámara dibuja el fondo de pantalla. El Canvas Overlay dibuja el juego. |
| Panel | `Assets/Game/Features/Puzzle/Presentation/Panel.prefab` | Cuerpo y marca independientes. Los sprites de cada familia y sus colores vienen del tema. |
| Garbage | `Assets/Game/Features/Puzzle/Presentation/GarbageBlock.prefab` | Carcasa continua de nueve cortes, juntas, fractura y sprites de la capa que se convierte. |
| Gameplay | `Assets/Game/Features/Puzzle/Authoring/EndlessPuzzleConfig.asset` | Reloj, resolución, velocidad, protección, puntuación y presión. |
| Tema | `Assets/Game/Features/Puzzle/Authoring/PuzzleTheme.asset` | Sprites y tintes por familia, estilos de aviso, curvas y duraciones. |
| Arte | `Assets/Game/Features/Puzzle/Presentation/Art/` | Cinco pares `{Coral,Amber,Mint,Azure,Violet}{Panel,Mark}.png`. `PortraitInk.png`, `BoardFrame.png`, `CellRecess.png`, `RailPlate.png`, `InterfacePlate.png`, `ControlKey.png`, `GarbageShell.png`, `GarbageFracture.png`, `SelectionCorners.png`, `DangerSegments.png`, `PauseMark.png`, `RaiseMark.png`, `ImpactRing.png`, `SignalStroke.png` y `Shard.png`. |
| Atlas | `Assets/Game/Features/Puzzle/Presentation/Art/PuzzleArt.spriteatlas` | Agrupación de sprites. Conserva los bordes de importación para superficies de nueve cortes. |
| Audio | `Assets/Game/Features/Puzzle/Presentation/Audio/` | `Swap.wav`, `Pop.wav`, `Combo.wav`, `Chain.wav`, `Incoming.wav`, `Attack.wav`, `Impact.wav`, `Convert.wav`, `Danger.wav`, `Defeat.wav`. Recursos originales del proyecto. |
| Input System | `Assets/Settings/InputSystem_Actions.inputactions` | Acciones `Point` y `Click` del `EventSystem`. |
| Arranque | `ProjectSettings/EditorBuildSettings.asset` y `ProjectSettings/ProjectSettings.asset` | Primera escena habilitada y orientación Portrait. |
| Autoría | `Assets/Game/Features/Puzzle/Authoring/Editor/PuzzleSceneAuthoring.cs` | Reconstruye escena, atlas y prefabs desde el arte. Preserva los ajustes del preset y tema existentes, salvo las referencias de arte de paneles que vuelve a resolver. Para conservar ajustes manuales de escena o prefab al regenerar, trasládalos a este script. |

La composición está bajo `PuzzleCanvas/SafeArea`. `Board` contiene marco, líneas de amenaza y el área enmascarada con una raíz de contenido para desplazamientos cortos. `Hud/CompetitionRail` contiene la carga real del rival y los carriles de entrada y salida. `Controls` aloja Raise, el estado de ascenso, combo y cadena. `PuzzleEffects` aloja figuras y fragmentos reutilizados. La fuente de la escena es `LegacyRuntime.ttf`, integrada en Unity.

## Configuración de juego

| Asset o tipo | Ubicación y valores |
| --- | --- |
| PuzzleConfigAsset · Learning | Assets/Game/Features/Puzzle/Authoring/EndlessPuzzleConfig.asset. InitialRiseRowsPerSecond 0,10, RiseIncrementRowsPerSecond 0,05, RiseIncreaseIntervalSeconds 35, MaximumRiseRowsPerSecond 0,90, ManualRaiseRowsPerSecond 8. |
| Preset anterior | Assets/Game/Features/Puzzle/Authoring/PreviousBalance.asset. Referencia 0,24 filas/s, +0,06 cada 22 s, máximo 0,90. |
| SurvivalPressureConfigAsset | Assets/Game/Features/Puzzle/Authoring/DefaultSurvivalPressure.asset. Automatic. Primer aviso a 12 s. Intervalos 12/9/7 s, etapas 40/80 s, máximos combo 5/7/9, probabilidades Chain 50/75 %, profundidades 2 y 2–4. Admisión 12 antes de la oleada y Counterattack Delay 10 ticks/celda, máximo 2 s. AutomaticShockPercent 0 y AutomaticShockPanelCount 3 permiten controlar Metal automático. |
| GameplayScenarioConfigAsset | Assets/Game/Features/Puzzle/Authoring/Resources/GameplayScenarios. BoardSeed, filas, preview, secuencia de generación, bloqueos, rectángulos y avisos ordenados. |
| PuzzleTheme | Assets/Game/Features/Puzzle/Authoring/PuzzleTheme.asset. Color Shock, MetalGarbage, ChainedGarbage y LockAccent junto al arte existente. |

PuzzleTuning define timings en ticks o segundos, puntuación y GarbageDeliverySettings. Preset inicial: InitialRows 5, SwapTicks 4, ClearTicks 22, PopIntervalTicks 4, FastPopAfter 12, FastPopIntervalTicks 2, HoverTicks 9, MinimumHoverTicks 6, HoverReductionIntervalSeconds 22, FallTicks 2, ConversionTicks 18, GraceSeconds 2. Puntuación 10 por panel, 20 por panel extra de combo, 50 por nivel adicional de chain por lote. Aviso inicial 1,80 s, normal 1,45 s y gap 0,80 s desde el impacto.

PuzzleExperimentRules concentra EnableComboAttacks, EnableChainAttacks, EnableGarbageConversion, EnableStopTime, EnableAutomaticRise, EnableProgressiveRiseSpeed y EnableManualRaise, todos activos por defecto. EnableShockPanels y EnableMetalGarbage están activos, con ShockPanelPercent 0. EnableClassicGarbagePropagation, EnableAttackCancellation, EnableChainedGarbage y AllowLockedPanelsInMatches están apagados. ChainedGarbageMinimumChainDepth 4 y LockedPanelClearBatches 3. PressureTuning controla Off, Automatic o Scheduled, semilla separada opcional y EnableCounterattackDelay.

GameBootstrap carga el borrador aplicado desde gameplay-lab.json al abrir el laboratorio. Apply & Restart valida el borrador y crea otra autoridad. Restore Defaults prepara los valores Inspector en el borrador y necesita Apply para usarlos. Normal vuelve al preset de producción con una sesión nueva. Para editar la cuenta atrás de una oleada Scheduled, ajusta AtSeconds y WarningSeconds desde Scenario.

## Controles, composición, efectos y audio

| Componente y ubicación | Ajustes útiles |
| --- | --- |
| `PuzzleInputView` en `PuzzleCanvas/SafeArea/Board` | First Step Cells 0,22, Horizontal Dominance 1,25, Repeat Step Cells 0,90, Reverse Step Cells 0,46, Vertical Cancel Cells 0,65, Buffer Ticks 8. Disminuir el primer paso adelanta la respuesta. Aumentar el umbral inverso evita deshacer por jitter. Los gestos verticales dominantes se cancelan. |
| `RaiseInputView` en el botón Raise | Repeat Delay Seconds 0,20 y Tap Buffer Ticks 6. La pulsación breve pide una fila. Mantener repite al quedar habilitado. |
| `SafeAreaLayout` en `PuzzleCanvas/SafeArea` | Max Board Width 990, Hud Height 174, Controls Height 91, Spacing 12 en unidades de Canvas. Cambiar alturas altera cuánto espacio queda para el tablero. El layout preserva celdas cuadradas y ajusta el área a la pantalla. |
| `PuzzleTheme` · Panel Art | Panel Faces, Panel Marks, Panel Colors y Mark Colors usan el orden Coral, Amber, Mint, Azure y Violet. Garbage, Conversion, Accent, Danger y Chain separan el significado de carcasa, liberación, jugadas, urgencia y cadenas. |
| `PuzzleTheme` · Preview | Preview Tint RGB (0,53, 0,61, 0,76) tiñe cara y glifo. Preview Opacity 0,65 multiplica sus opacidades durante toda la espera. Preview Promotion Seconds 0,08 s (80 ms) determina la transición al aspecto normal a partir del tick de inserción. La transición sigue al panel durante el swap y no cambia su elegibilidad. |
| `PuzzleTheme` · Motion | Curvas Swap y Fall, Pulse y Decay. Swap Arc Cells 0,043, Hover Lift 0,045, Squash 0,12 y Land Seconds 0,13. Panel Fill 1 y Mark Size 0,89 en el asset. Clear Glow 0,45, Pop Seconds 0,24, Impact Seconds 0,36, Attack Seconds 0,48, Callout Seconds 0,95, Modal Seconds 0,24, Impact Shake Cells 0,041 y Shards Per Pop 4 ajustan cuerpo y lectura de cada efecto. |
| `PuzzleTheme` · Danger and Competition Motion | Danger Pulse Seconds 0,62, Warning Lift Cells 0,062, Critical Lift Cells 0,097, Critical Shake Cells 0,031, Garbage Squash 0,16 y Garbage Settle Seconds 0,18. Attack Readout Seconds 2,10, Attack Part Stagger Seconds 0,065 y Chain Highlight 0,35. Las duraciones visuales se evalúan sobre el tiempo de presentación. |
| `PuzzleHudView` en `PuzzleCanvas/SafeArea/Hud` | Raise Feedback Seconds 0,20. Duración de la confirmación o rechazo de la pulsación. |
| `PuzzleEffectsView` en `PuzzleCanvas/SafeArea/PuzzleEffects` | Referencias de sprite, objetivos de ataque y docks. Particle Capacity 64, Attack Capacity 10. La saturación de efectos decorativos prioriza los avisos e impactos. |
| `PuzzleAudio` en el objeto raíz `PuzzleAudio` | Diez referencias a clips, Voice Count 6, Volume 0,48, Pop Interval Seconds 0,045. Las prioridades de reproducción están en `Assets/Game/Features/Puzzle/Presentation/PuzzleAudio.cs`. |

`GameBootstrap` carga el récord existente desde `Path.Combine(Application.persistentDataPath, "profile.json")`. El formato v1 se conserva y el récord se actualiza al terminar una partida. La ruta física la resuelve Unity según plataforma y aplicación. La implementación está en `Assets/Game/Features/Profile/Persistence/LocalProfileStore.cs`.

[Reglas de gameplay](../Architecture/Gameplay.md) · [Perfil local](../Architecture/Persistence.md)

## Marca e identidad de aplicación

Edita Display Name en `Assets/Game/Features/Puzzle/Authoring/PuzzleTheme.asset` para cambiar el nombre mostrado en el HUD. Bootstrap lo aplica a la etiqueta Wordmark y el authoring usa el mismo campo. El texto guardado de la escena sirve de vista previa.

Product Name y Company Name se editan en Player Settings y quedan en ProjectSettings/ProjectSettings.asset. Hoy son ChainFall y DefaultCompany. Revisa la etiqueta de instalación en Android/iOS y los nombres localizados al preparar la distribución. El título de la ficha se edita en la tienda. El proyecto conserva un identificador explícito de plantilla para Standalone y carece de identificadores comerciales Android/iOS aprobados. Fija estos últimos de forma explícita antes de publicar.

Cambiar marca no requiere mover clases, namespaces, assemblies, GUID ni `profile.json`. En móviles el directorio persistente está ligado a la identidad de aplicación. En macOS Editor Company Name y Product Name también influyen en la ruta. El cambio de Demo a ChainFall conserva el archivo anterior en su ruta. El perfil nuevo se inicia en la ruta de ChainFall. Validar una actualización sobre una instalación existente y comprobar el progreso antes de distribuir cambios de identidad.

- [Ruta de guardado de Unity](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/application/persistentdatapath)
- [Android application ID](https://developer.android.com/build/configure-app-module)
- [Apple Bundle ID](https://developer.apple.com/help/app-store-connect/reference/app-information/app-and-compliance-information)

## Competición

`EndlessPuzzleConfig.asset` conserva Learning y define tres perfiles en `PuzzleConfigAsset`. Los campos son ReactionTicks, Depth, Width, MaxNodes y DecisionNoise.

| Perfil | Reacción | Profundidad | Ancho | Nodos | Ruido |
| --- | ---: | ---: | ---: | ---: | ---: |
| Easy | 42 | 1 | 1 | 40 | 420 |
| Normal | 21 | 3 | 4 | 180 | 0 |
| Insane | 9 | 6 | 7 | 600 | 0 |

`GameBootstrap.CompetitionRules` crea una copia con cancelación habilitada, delivery del preset y sin SurvivalPressure. Para servicios consulta [instrucciones Unity](../INSTRUCCIONES_MULTIPLAYER_UNITY.txt). En Individual se aplica Learning. Los ajustes de Lab se validan al aplicar y conservan su propia persistencia.

## Autoría desde el Inspector

Selecciona EndlessPuzzleConfig o PreviousBalance en Assets/Game/Features/Puzzle/Authoring. Despliega Tuning y Rules para resolución, ascenso, puntuación, entrega y variantes. Los perfiles Easy, Normal e Insane agrupan reacción, profundidad, anchura, nodos y ruido. Los segundos y ticks se identifican en los campos. Un tick equivale a 1/60 s. La presión automática reside en DefaultSurvivalPressure. Multiplayer reutiliza el preset competitivo. Las credenciales y sesiones quedan fuera de estos assets.

Para un escenario selecciona uno de Resources/GameplayScenarios y usa **Duplicar conservando referencias**. Asigna un nombre único. También puedes usar Create > ChainFall > Gameplay Scenario Config. Escribe instrucciones, Board Seed y el preset opcional. La referencia vacía conserva las reglas actuales del borrador. Activa Use Custom Board para editar la cuadrícula. Las coordenadas comienzan abajo a la izquierda en (0,0). Elige un panel, Locked con color, o garbage con ancho y alto. Empty borra el bloque completo al tocarlo. El mismo ScenarioBoardEditor valida posiciones en Lab e Inspector. C, A, M, Z, V y S representan los colores y Shock. El asterisco indica bloqueo. G, MT y CH indican los materiales. Revisa Preview y Generated Rows. Para oleadas usa Scheduled y configura Volleys en segundos, origen, cantidad, material y dimensiones. Valida antes de guardar. Deshacer funciona sobre el asset editado.

**ChainFall > Validate puzzle assets** revisa referencias rotas, identidades por tipo, límites de perfiles, presión, temas y composición de escenarios con Core. Corrige manualmente cada ruta indicada. Usa PuzzleWiringTests para escena, prefabs y controles. El menú no reconstruye la escena.

En PuzzleTheme ajusta Control Key e Interface Plate con bordes de nueve secciones, Pulse y Decay para curvas, Squash para deformación, Impact Seconds para ondas, Shards Per Pop y Chain Highlight para legibilidad. Las capacidades se editan en PuzzleEffectsView. Revisa los cuatro formatos portrait antes de aceptar cambios. Para explorar reglas sin modificar assets consulta [campañas](Balance.md).
