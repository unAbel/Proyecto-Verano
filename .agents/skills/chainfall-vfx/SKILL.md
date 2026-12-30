---
name: chainfall-vfx
description: Audita o modifica UI, animación, VFX, audio, presentación portrait o autoría de escena de ChainFall.
---

1. Sigue un comando hasta la autoridad y su evento o lectura hasta `GameBootstrap` y la vista. HUD y tablero reciben `IPuzzleReadView`. Input emite intenciones mediante `PuzzlePlayerInput`. Consulta [Presentation](../../../Docs/Architecture/Presentation.md).
2. Identifica el dueño del reloj de vista, la pose y el pool. Comprueba identidad al promover filas o mover piezas, cleanup al reiniciar, orden, clipping y raycasts. Usa campos semánticos de evento y unidades expresas.
3. Usa el valor serializado en [Configuration](../../../Docs/Guides/Configuration.md). Valida la correspondencia de `PanelKind` con arte y los bindings del HUD. El cambio de una referencia debe preservar fileID y GUID. El método de reconstrucción requiere aprobación para reescribir escena y prefabs.
4. Contrasta wiring y poses con EditMode. Registra por separado percepción visual, mezcla y tacto que necesitan revisión manual. Actualiza contratos cuando cambie el flujo. [Validation](../../../Docs/Workflows/Validation.md)

5. Conserva distinción visual de Shock, Metal, Chained y Locked. Usa los tipos y eventos de Core para su representación. El historial de Activity admite ocho acontecimientos y se actualiza al recibir eventos. Diagnostica referencias al inicializar, sin registrar cada jugada.

Verifica la vista pasiva de PuzzleBoardView.CreatePassiveCopy y la predicción local con eventos confirmados según [presentación](../../../Docs/Architecture/Presentation.md).

Verifica los sprites de nueve secciones del tema, el reloj confirmado de efectos, MenuMotion y la limpieza del pool con PuzzleWiringTests. Para la marca consulta [configuración móvil](../../../Docs/CONFIGURACION_IOS_ANDROID.txt).
