# Presentación, VFX y audio

`Puzzle.unity` usa una cámara ortográfica con viewport completo, un Canvas Overlay para las vistas uGUI y un EventSystem con Input System. `SafeAreaLayout` ajusta el HUD, controles y tablero rectangular portrait con celdas cuadradas. El viewport enmascara las piezas y la preview. `BoardMotion` mueve el contenido durante impactos. El borde y la zona táctil conservan su posición. La decoración carece de raycasts.

`PuzzleBoardView` vincula las vistas por ID. `PanelView` interpola swap y caída, muestra hover, anticipación de clear y squash al aterrizar. La preview conserva el contraste hasta la inserción y el cambio de color sigue al ID de la pieza. `GarbageView` revela el estrato inferior con colores fijados por Core. La carcasa restante conserva su aspecto de garbage.

`PuzzleEffectsView` reutiliza fragmentos, ondas, trazos y rectángulos de ataque. Los eventos contienen tick y datos semánticos. El HUD conserva información de los ataques independientemente de la capacidad del pool. Los efectos de tablero siguen el tick de presentación y se congelan en pausa. Los modales usan tiempo no escalado. El reinicio limpia vistas, efectos, audio e input. `PuzzleAudio` limita y prioriza voces y tolera fuentes destruidas al deshabilitar.

Tablero y HUD reciben IPuzzleReadView. Input tiene una capacidad PuzzlePlayerInput ligada a su slot. Los eventos identifican explícitamente cantidad de paneles, profundidad, duración en ticks o impacto de entrega. El Wordmark usa Display Name del tema, también al reconstruir la escena.

El ajuste visual se hace con sprites originales, atlas, Images uGUI y el material UI integrado. Las vistas derivan posición y fase de Core. Las animaciones carecen de autoridad para resolver colisiones, marcar puntos o confirmar partidas. Reutiliza vistas y conserva los presupuestos de pools. Ajusta valores en la [guía](../Guides/Configuration.md) y comprueba referencias, clipping y continuidad con el [procedimiento de validación](../Workflows/Validation.md).

GameplayLabView crea el modal uGUI dentro del SafeArea existente y solo posee el borrador y su navegación. ScenarioBoardEditor edita entidades y rechaza solapamientos. Ninguna vista modifica el tablero activo. PieceBadge decora piezas con marca Shock, candado y contador o eslabones estilizados. Estas capas son pasivas, se reutilizan con su vista y el feedback temporal sigue el reloj de presentación. Activity consume eventos y retiene ocho líneas.

## Menú y competición

`MatchMenu` se compone bajo SafeArea. `SafeAreaLayout.FitBackdrop` cubre el Canvas mediante EnvelopeParent sobre PortraitInk. Es una Image Overlay. La cámara ortográfica conserva el viewport completo. El gameplay se dibuja en uGUI. El tablero local reserva un máximo del 63 % de la altura segura para piezas y preview, con controles inferiores. El marco de la cámara queda fijo porque el fondo y los dos tableros están en el Canvas Overlay. La región superior muestra tiempo, actividad y presión de ambas colas a la izquierda y el tablero rival a la derecha. Las dimensiones derivan de 6 × 13.

`PuzzleBoardView.CreatePassiveCopy` clona la jerarquía antes de crear pools. Deshabilita input y raycasts. `GameBootstrap.UpdateCompetition` consume fases y eventos por slot. Solo el local dispara VFX y audio completos. El destino de ataques pasa al rival. `CompetitiveChannel.PresentedBoard` ofrece una proyección predictiva al gesto y la vista local. El resultado siempre procede de la simulación confirmada.

## Señales y controles móviles

MatchMenu reutiliza ControlKey e InterfacePlate de PuzzleTheme. MenuMotion usa tiempo sin escala para entrada y pulsación. Los botones de edición y Activity aparecen al acceder por Gameplay Lab. La selección identifica vecino legal e intención en buffer. PanelView deriva deformación del avance de swap y caída. PuzzleEffectsView conserva sus pools y añade marcas laterales de Raise, pausa del ascenso, convergencia de cancelación y hasta cuatro ondas escalonadas por profundidad. El Client renderiza efectos al tick confirmado, separado de la pose local predicha. Clear libera señales y desplazamiento al reiniciar.

PuzzleAudio reutiliza swap en menú y elige una sola resolución competitiva entre chain, convert y defeat. Faltan clips definitivos de interfaz, empate, victoria y transición. Validar la mezcla y el contraste en hardware. La identidad provisional y su sustitución se detallan en [configuración móvil](../CONFIGURACION_IOS_ANDROID.txt).
