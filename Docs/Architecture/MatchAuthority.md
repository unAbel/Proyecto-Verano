# Autoridad de partida

`MatchAuthority` es código de producción de Puzzle Core. `PuzzleSessionController` construye la autoridad de supervivencia, convierte delta de tiempo a pasos y entrega una vez su resultado. `PuzzlePlayerInput` está asociado a un slot. La vista usa su capacidad para solicitar swap o raise y consume `IPuzzleReadView`. `PuzzleSession` es interna a Core. Un consumidor visual carece de acceso normal a mutación o avance del reloj.

```text
Solicitud + slot → MatchAuthority.TrySubmit → PuzzleSession → BoardState
                                              ↓
                               lecturas y eventos confirmados
```

La aceptación local es síncrona en el límite del tick actual. Conserva el buffer de arrastre. Un rechazo deja el estado y la cola de eventos intactos. Un raise aceptado puede quedar pendiente y expirar. El orden de aceptación se conserva llamando a la entrada desde un único dueño. En línea, la sesión verifica al peer y el Host aplica cada solicitud al tick abierto. Un slot en sí mismo carece de prueba de identidad.

## Modos

Supervivencia usa un tablero y `SurvivalPressure`, que agenda oleadas y ajusta su reloj al recibir contraataque. La sesión mantiene el orden cierre de cadenas → emisión de presión → entrega pendiente. Versus usa el mismo Core con dos tableros, recepción explícita y sin presión simulada. Avanza ambos en orden fijo antes de transferir los lotes salientes. Los eventos de HUD describen esos lotes, mientras la transferencia usa los tamaños emitidos por las reglas. Si uno pierde por techo gana el otro. Un top-out simultáneo es empate. Son condiciones del versus inicial, no un contrato universal para otros modos. El coordinador local o de red posee la creación de cada revancha.

## Reproducibilidad y límites

`MatchRandom` fija PCG-XSH-RR 64/32, operaciones sin signo y estado explícito. Las filas y la presión usan streams distintos. Cambiaron las secuencias que antes dependían de `System.Random`. Se conservan restricciones, ventanas y probabilidades de diseño. Los tests comprueban la secuencia PCG y comparan una cinta de comandos por tick, estado lógico, ataques, score, eventos y resultado. El ascenso acumula millonésimas de fila por segundo cada tick. Una fila son 60000000 unidades. La fracción visual se deriva del acumulador. Stop Time combina duraciones en microsegundos y redondea la duración conjunta a ticks. La conversión inicial de los valores de diseño se hace en Core.

## Capturas y cinta técnica

`CaptureState` hace una copia profunda de los dos tableros y la sesión, incluyendo reserva, IDs, fases, causas, clears, colas, presión, streams, límites de admisión y resultado. Los datos de escenario ya compuestos se tratan como inmutables. `MatchState.Restore` devuelve una copia independiente. Las cachés y los eventos pendientes de presentación se descartan para evitar feedback duplicado. `BoardSnapshot` sigue siendo visual.

`CaptureReplay` registra partidas competitivas creadas por semilla. Formato 2, reglas 2, configuración efectiva, dos semillas, tick final, comandos aceptados con slot y tick en orden, resultado y SHA-256 de estado y de integridad. La identidad en la cinta es el slot, sin tokens ni IDs de cuenta. El comando del tick T precede al avance hacia T+1. `TryRestoreReplay` exige el mismo contrato de configuración y reconstruye una autoridad nueva desde el inicio. El límite de lectura es 4 MiB y una hora de ticks. Para red se aplica además el límite de [multiplayer](Multiplayer.md). La cinta vive en memoria y no se escribe automáticamente en disco. Los hashes de comprobación online usan los primeros 16 bytes de SHA-256. No se ha certificado igualdad entre Android e iOS IL2CPP.

- [Referencia de PCG](https://www.pcg-random.org/using-pcg-c-basic.html)
- [Validación y límites](../Workflows/Validation.md)
- [Opciones de transporte y ranking](../Guides/Future-Services.md)

## Gameplay Lab y colas

GameplayLabDraft valida un preset de reglas, presión y escenario y crea un PuzzleSessionController nuevo por Apply & Restart. El controlador crea MatchAuthority. ScenarioSetup define entradas reproducibles antes del tick inicial. El Core convierte posiciones, bloqueos y oleadas en estado y colas propios. Los arrays y el borrador de UI quedan fuera del estado autoritativo. La cancelación actúa antes de GarbageEntered. La transferencia de excedentes se hace después de avanzar ambas sesiones. Consulta [Gameplay](Gameplay.md) para orden y materiales.

CreatePrediction omite historial y eventos previos, conserva entrega para calcular CompetitiveHash y rechaza CaptureReplay. La marca de predicción persiste si se vuelve a clonar. CompetitiveChannel usa esa copia para prevalidar un lote antes de modificar la partida confirmada.
