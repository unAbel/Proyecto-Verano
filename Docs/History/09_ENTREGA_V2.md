# PanelRise · Segunda implementación

La escena inicial es [Puzzle.unity](../../Assets/Game/Scenes/Puzzle.unity), con orientación portrait. La demo tiene un tablero de supervivencia, récord local y un rival simulado que aumenta la presión. El marcador, la cola de ataques y el estado de la pila están en pantalla.

## Qué cambió

- El drag confirma el intercambio antes de levantar el dedo. Las dos vistas conservan identidad durante el cruce. Hay histéresis, una intención anticipada, swaps disjuntos y desplazamiento hacia huecos.
- El tablero resuelve el swap de cuatro ticks, la anticipación de 26 ticks, los pops escalonados, el hover de 9 a 6 ticks y la caída de una celda cada dos. Se pueden preparar cadenas activas y clears independientes. Las causas sobreviven a caídas y conversiones hasta la primera oportunidad válida de match.
- El garbage rectangular entra por arriba, aterriza como conjunto y convierte la capa inferior por clear ortogonal. Los rectángulos conectados pueden reaccionar en una misma oleada. Combos y cadenas generan ataques con tamaños propios. Los salientes aplazan la próxima emisión del rival simulado y la cola entrante se mantiene FIFO.
- La pantalla usa fondo tinta, celdas hundidas, cinco siluetas con iconos originales, carcasa de garbage por capas, preview, cola con siluetas de tamaños, HUD, controles y modales. El Canvas concentra los efectos de selección, cruce, aterrizaje, cascada, pop, combo, cadena, pausa de ascenso, ataque, conversión, peligro y resultado.
- Se incluyen diez clips PCM originales y un pool de hasta seis voces. Las formas son sprites dibujados por código y empaquetados. La fuente integrada de Unity se usa tras fallar la disponibilidad por DNS de la descarga opcional de Barlow.

Las reglas y diferencias con SNES están en [el contrato de gameplay](../Architecture/Gameplay.md). La demo usa ventanas táctiles propias, soporte hasta el final del lote, una curva propia de stop-time y un único rival productor de ataques. El score conserva la escala previa y el récord usa el JSON local v1 existente.

## Ajustes editables

- [EndlessPuzzleConfig](../../Assets/Game/Features/Puzzle/Authoring/EndlessPuzzleConfig.asset) contiene las reglas, tiempos de resolución, ascenso, top-out y presión.
- [PuzzleTheme](../../Assets/Game/Features/Puzzle/Authoring/PuzzleTheme.asset) contiene paneles, colores, curvas, intensidad, escala, duración de efectos y límite de fragmentos.
- En la escena se editan umbral e histéresis de entrada, repetición de Raise, límites de pools, volumen y capacidad de voces, posiciones de HUD y tamaños de safe area.
- [PuzzleSceneAuthoring](../../Assets/Game/Features/Puzzle/Authoring/Editor/PuzzleSceneAuthoring.cs) reproduce la autoría inicial a partir de los recursos locales. Invocarlo regenera la escena y los prefabs, por lo que debe usarse cuando se quiera reconstruir esa composición.

## Coste y ownership

Core concentra el estado de tablero y sesión. Los rectángulos tienen una huella en la cuadrícula y una geometría por identidad. El código de presentación usa lecturas de structs, interpolación y eventos, con colecciones reutilizadas. Vistas y partículas viven en pools acotados. Los paneles y la interfaz comparten sprites de un atlas, y los elementos decorativos carecen de raycast. El Canvas realiza trabajo durante animaciones. Su coste real de rebuild y GPU queda pendiente de revisión en dispositivo.

La documentación contractual de [Canvas](../Architecture/Presentation.md) y [VFX de gameplay](../Architecture/Presentation.md) detalla los flujos temporales, ownership y parámetros. El [contrato base](../Architecture/Overview.md) resume las dependencias entre Core, Runtime, Editor y tests.

## Inspección manual del usuario

La verificación automatizada abarca reglas y referencias en Unity EditMode. La calidad visual y táctil definitiva sigue pendiente de observar la partida en un móvil. En esa prueba conviene comprobar arrastres seguidos con el pulgar, lectura del tablero durante cadenas fuertes, alcance del botón de subida, contraste de las cinco marcas, anticipación de ataques, volumen y claridad de cada capa de garbage.

## Evidencia de entrega

Unity 6000.6.9f1 guardó y reabrió la escena y devolvió código 0. EditMode ejecutó y aprobó 57 casos, con 0 fallos y 0 omitidos y código de salida 0. Se conservaron los 34 nombres originales y se añadieron 23 casos. Las expectativas temporales históricas se ajustaron al swap reservado de cuatro ticks, el pop escalonado, la gravedad por celda, la gracia pre-clear y el Raise animado. Los fixtures nuevos comprueban simultaneidad, buffer e histéresis de drag, continuidad del panel, cadenas activas, garbage, conversión, oposición, top-out, pausa y reinicio, montaje de la escena, audio y layout en tres proporciones portrait.

El inventario mantuvo los GUID de la escena, el panel y la configuración, y no detectó metadatos faltantes ni cambios persistentes a Packages o ProjectSettings. La validación se hizo sin Play Mode y sin builds. La evidencia reside en `.codex-runs/panelrise-v2/01a23168-81f0-7861-af11-7da4b0c212d4` con `authoring-atlas.log`, `editmode.log`, `editmode.xml`, `validation-summary.json` e `inventory-diff.json`.
