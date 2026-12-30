# PanelRise · Entrega del MVP

Abre `Assets/Game/Scenes/Puzzle.unity` en Unity **6000.6.9f1**. La escena está registrada como inicial y la orientación de Player Settings es portrait. El mapa `UI` del proyecto suministra touch y mouse.

## Implementación

- Endless offline, tablero 6 × 12 de cinco tipos, preview, ascenso continuo, dificultad por tiempo y raise manual.
- Swaps horizontales hacia un panel o un hueco, sin requisito de match. Clear, caída y swaps simultáneos en celdas compatibles. El modelo reserva la trayectoria de cada panel en caída y atribuye una cadena cuando un panel que cae por un clear participa en el siguiente match.
- Puntuación, combo, chain, stop-time, peligro con gracia, pausa, reinicio y récord guest en JSON v1 con recuperación de backup.
- Un Canvas uGUI con safe area, HUD, máscaras, símbolos y botones. La vista deriva estado y tiempo del modelo. Instancia una cantidad fija de paneles al arrancar.
- Core C# puro, Profile aislado por el contrato de disco `IProfileStore` y composición en Bootstrap. Los contratos 01–05 corresponden a la implementación. El script temporal de autoría se retiró.

El timing, score y stop-time son propios de PanelRise. La caída usa intervalos discretos y evalúa matches al aterrizar. Los clears escalonados, ventanas de hover y técnicas dependientes de frames de SNES quedan fuera del MVP.

## Verificación

- Autoría batchmode con código de salida **0**. Unity reabrió la escena en Edit Mode y comprobó referencias, Canvas, módulo de entrada y orientación. La revisión estática comprobó los GUID de escena, prefab, configuración y scripts y el inventario con hashes desde la fase 1.
- NUnit EditMode, assembly `PanelRise.Tests.EditMode`. **34 casos ejecutados y aprobados, 0 fallos, 0 omitidos**, código de salida **0**. Incluye cadenas activas preparadas durante clear y caída, intercambio hacia vacío que prepara una cadena, clears independientes y recuperación real de archivos temporales.
- Evidencia en `.codex-runs/panelrise/01a23143-af6a-7a01-8fce-8dcd38232250/`: `authoring-verified.log`, `editmode.log`, `editmode.xml`, `inventory-diff.json` y `checkpoint.md`. El runner también emitió su copia estándar de resultados en su ruta de Application Support. El primer arranque bajo sandbox falló por IPC local de Package Manager. Se completó tras la revisión automática autorizada y una corrección de orden en la autoría.
- Comparación estática sin Git. Los únicos cambios a ProjectSettings son escena inicial y portrait. Manifest, lock y assets preexistentes de la plantilla conservan sus hashes.
- Las pruebas cubren la IO de macOS en el Editor. La durabilidad en iOS/Android, el aspecto en distintos tamaños y la interacción real quedan para smoke manual. La fase 2 se limitó a autoría, inspección estática y NUnit EditMode.

## Smoke manual

1. Abre la escena y pulsa Play. Selecciona un Game View portrait corto y uno alto. Comprueba que el tablero mantiene celdas cuadradas, la preview se distingue y los modales y controles quedan dentro de la pantalla.
2. Desliza hacia el vecino con mouse o touch. Comprueba un intercambio sin match y otro hacia un hueco. Durante un clear o caída, mueve una pareja estable fuera de las celdas afectadas.
3. Haz combo o cadena. Comprueba que STOP congela el ascenso y permite swaps estables. Al terminar, usa RAISE. En pausa no debe avanzar la partida. Resume y comprueba el reinicio desde pausa.
4. Lleva el tablero al techo. Intenta despejarlo durante la gracia y, en otra llegada, deja vencer la cuenta. Comprueba resultado y reinicio. Tras un nuevo récord, cierra y reabre para confirmar que persiste.
