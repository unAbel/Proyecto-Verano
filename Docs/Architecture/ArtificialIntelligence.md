# Rival local

`GameBootstrap.StartAi` crea una partida con dos slots, apertura compartida y presión automática desactivada. El segundo participante usa `PuzzleAiPlanner`. El primer participante conserva los gestos de la demo. La derrota se decide en `MatchAuthority.AdvanceOneTick`.

## Observación y decisión

El constructor copia las 72 celdas visibles, fases y restricciones, los pares legales y el aviso de presión de `IPuzzleReadView`. El trabajo asíncrono recibe esa observación, el perfil validado y una semilla propia. El stream 9 introduce variación en Easy. No se leen el estado PCG del tablero, la reserva, filas futuras ni colores pendientes de conversión.

`Decide` explora por niveles y conserva los mejores candidatos. `MatchScanner` detecta líneas en Core y en el modelo de búsqueda. Se valoran adyacencias, altura, contactos con garbage, combinaciones y cascadas estimadas tras retirar soportes. Las piezas bloqueadas o en movimiento limitan la estimación. El modelo no predice timings exactos, futuras conversiones o todas las trayectorias de garbage. La profundidad de búsqueda cuenta acciones preparatorias y no garantiza una cadena de igual longitud.

El coordinador consume solo la primera acción y vuelve a observar. Revalida contra la autoridad en el hilo de partida. Una sola tarea pendiente por rival, cancelada al salir. El trabajo puede terminar después del tick previsto. La cinta de comandos aceptados permite repetir la partida independientemente de la duración del cálculo.

## Calibración

`PuzzleConfigAsset.AiSettings` lee los perfiles de `EndlessPuzzleConfig.asset`. `AiSearchSettings.ValidatedCopy` comprueba sus límites. Véase [configuración](../Guides/Configuration.md). En `CompetitionSimulationTests` la búsqueda es síncrona por tick lógico para permitir comparaciones por semilla. La campaña extendida intercambia slots. Separar victorias decisivas, empates y partidas truncadas. No interpretar victoria contra otro perfil como validación de dificultad humana, rendimiento o consumo móvil.

La búsqueda reutiliza el candidato desplazado cuando se llena la siguiente frontera. La frontera que se lee permanece intacta. Para campañas independientes de NUnit usa [BalanceCampaign](../Guides/Balance.md). Los controles espejo y la censura por duración se analizan aparte de la dificultad humana.
