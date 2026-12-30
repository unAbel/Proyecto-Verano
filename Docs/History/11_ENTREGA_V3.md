# PanelRise V3 · Entrega de Fase 2

Se rediseñó la pantalla portrait de un tablero competitivo. El plano gráfico usa azul tinta y esmalte mate, cinco pares de silueta y glifo, marco en bajo relieve, capas de garbage legibles y carriles separados para entrada y salida. La escena incluye `GameplayCamera` activa en Display 1 y un único AudioListener. El aviso original era reproducible por configuración, ya que el Canvas Overlay de V2 estaba guardado sin una cámara. `PuzzleAudio` detiene únicamente voces que aún existen en Unity, incluidos los cierres con destrucción previa de un AudioSource.

## Ritmo revisado

| Ajuste | V2 | V3 |
| --- | --- | --- |
| Primer paso, predominio, repetición, reversión | 0,26 / 1,35 / 1,00 / 0,38 celdas o ratio | 0,22 / 1,25 / 0,90 / 0,46 |
| Buffer de swap | 6 ticks | 8 ticks, revalidación por subpaso |
| Swap y anticipación de clear | 4 / 26 ticks | 4 / 22 ticks |
| Hover y caída | 9→6 y 2 ticks/celda | 9→6 y 2 ticks/celda, con feedback del eslabón potencial |
| Ascenso | 0,22 + 0,055 por 25 s, máximo 0,85 filas/s | 0,24 + 0,06 por 22 s, máximo 0,90 filas/s. Continúa durante swaps simples. |
| Raise | 8 filas/s, repetición tras 0,25 s | 8 filas/s, repetición tras 0,20 s y buffer de 6 ticks si solo hay un swap |
| Presión | Primera emisión 14 s. Ritmo 14/10/7,5 s. Tramos 45/90 s. | Primera emisión 12 s. Ritmo 12/9/7 s. Tramos 40/80 s. |
| Aviso de entrada | 1,25 s | 1,80 s para el primer bloque y 1,45 s a partir del siguiente. Separación de 0,80 s tras un impacto. |
| Contraataque | Aplazamiento real con feedback limitado | Aplazamiento real visible en la barra. 10 ticks por celda de área, tope de 2 s por emisión. |

## Cobertura y evidencia

| Mecánica o integración | Estado tras Fase 2 | Evidencia |
| --- | --- | --- |
| Swap horizontal, a hueco, sin match, disjunto y consecutivo | Implementada | NUnit comprueba ID, reservas, promoción durante intercambio y continuidad de pose. Fixtures de puntero verifican confirmación durante arrastre, buffer y reversión. |
| Estados por pieza, clears concurrentes, combo de líneas, hover, caída, preparación y cadenas | Implementada | Clears, registro causal, timing, movimientos disjuntos y jugadas sin match preservan los casos previos. Fixtures de V3 cubren los subpasos y aterrizajes. |
| Cadena activa de estilo arcade | Implementada con una diferencia deliberada | Se permite preparar con piezas estables durante clear, hover o caída de otras piezas. Las coincidencias en pleno vuelo y los movimientos en huecos reservados quedan fuera. |
| Subida automática/manual, stop-time, dificultad y peligro | Implementada | Las pruebas cubren preview, tope de ritmo, no bloqueo por spam de swaps, gracia, rescate y derrota. El prefab tiene rebote y squash verificables en EditMode. |
| Garbage multicelda, gravedad, soporte y conversión | Implementada | Fixtures para entrar, apoyar como rectángulo, generar peligro real al asentarse, convertir en red ortogonal, preservar capas y encadenar. La capa revela los colores exactos que luego aparecen. |
| Ataques, FIFO, aviso, envío, contraataque y rival | Implementada | Tabla matemática, envío por cierre causal, test de ataque 3×1 + 4×1, ventanas de espera y retraso medible. Un swap ajeno a la huella permite entrada. Los swaps solapados en esa huella tienen espera acotada. EditMode verifica saliente y entrante simultáneos en el HUD. |
| Pause, reanudar, reiniciar, resultado y récord local v1 | Implementada | Reloj/colas y duplicación de resultados probados. El fixture de perfil verifica escritura, recuperación y compatibilidad. |
| Inicio, composición, controles y recursos de escena | Integración comprobada en EditMode | La escena reabre en Unity con Camera, Canvas, Input System, preset, sprites, clips, modales y prefabs referenciados. Se verifica primera escena habilitada, Portrait, proporción cuadrada y geometría sobre tres tamaños. |
| Aspecto final, control táctil real, fluidez y mezcla | Pendiente de inspección manual | Los tests ejercitan componentes y poses en tiempo discreto. La evaluación de una partida real corresponde a revisión en Game View y móvil. |
| Tutorial y secuencia de onboarding | Fuera de esta iteración | Se conserva el récord local v1. Se deja el diseño de un flujo de arranque/onboarding para cuando exista una decisión sobre esa secuencia. |
| CPU con segundo tablero, red, modos adicionales y variantes Shock/metal | Fuera del MVP actual | El objetivo es supervivencia de un tablero con presión programada y récord. Las reglas de referencia y las diferencias deliberadas se detallan en el contrato de gameplay. |

## Validación de entrega

Unity 6000.6.9f1 devolvió 0 para autoría y 0 para EditMode. NUnit pasó 69 casos, sin saltos ni fallos. Se conservaron los 57 casos de V2 y se añadieron 12. El primer intento detectó que la entrada podía adelantarse durante un swap en su huella y que una fixture de reversión aún usaba el umbral anterior. Los resultados se preservaron y las regresiones se resolvieron antes de la ejecución final.

El inventario compara hashes contra el baseline. Se conservaron los GUID de la escena, ambos prefabs, los dos assets de configuración y el atlas, y se comprobaron las referencias serializadas. Los paquetes y ajustes del proyecto conservan sus hashes. La salida de Unity headless incluye avisos de licencia recuperada y del paquete de bienvenida existente al intentar abrir una ventana sin dispositivo gráfico. La importación y la compilación concluyeron con éxito.

El tablero conserva autoridad única en C# puro. La presentación usa snapshots de valor, conserva identidad por ID, drena eventos semánticos ordenados y usa pools propios. La caída de rendimiento, el coste de Canvas y la mezcla real de voces se evalúan durante la inspección manual. Para la revisión posterior, abrir Puzzle, comprobar inicio y cierre sin errores, probar un gesto continuo con reversión, preparar una cadena durante una caída y comprobar que un combo muestra sus figuras, aplaza la carga del rival y se distingue visualmente de un impacto entrante. Llevar la pila al techo para revisar legibilidad del aviso y del rescate con el pulgar en pantalla.

- [Guía de rutas y parámetros](../Guides/Configuration.md)
- [Contrato de reglas y adaptaciones](../Architecture/Gameplay.md)
- [NUnit XML](../../.codex-runs/panelrise-v3/editmode.xml)
- [Log de autoría](../../.codex-runs/panelrise-v3/authoring.log)
- [Log de EditMode](../../.codex-runs/panelrise-v3/editmode.log)
- [Auditoría de pruebas, archivos y referencias](../../.codex-runs/panelrise-v3/validation.json)
