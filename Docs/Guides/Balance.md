# Campañas de balance

La herramienta de Editor `BalanceCampaign` usa las sesiones reales de Core y el mismo `PuzzleAiPlanner` que Versus IA. Elige **ChainFall > Balance > Run campaign** y abre [Balance.json](Balance.json). El ejemplo usa una semilla, los seis cruces en ambos órdenes y una partida Solo. Se ejecuta de forma síncrona en el Editor. Para campañas largas usa batchmode con el proyecto libre y el [procedimiento de validación](../Workflows/Validation.md).

```sh
export CHAINFALL_CAMPAIGN="$PWD/Docs/Guides/Balance.json"
export CHAINFALL_RESULTS="$PWD/Logs/Balance/prueba-01"
"/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -quit -projectPath "$PWD" \
  -executeMethod ChainFall.Features.Puzzle.Authoring.BalanceCampaign.Run \
  -logFile "$PWD/Logs/balance-01.log"
```

Verifica salida 0, líneas `ChainFall report`, ficheros JSON y resúmenes TXT por pareja. Sin variable de destino usa Logs/Balance y el nombre de la campaña. Quita ambas variables de entorno después de usar la CLI. Las campañas largas quedan fuera de NUnit.

## Diseño

- `FirstSeed` inicia una secuencia de `Seeds` semillas consecutivas (1–10000). `TickLimit` admite de 1 a 216000 ticks a 60 Hz. `Workers` limita cada lote a 1–8 partidas. El hilo de Editor prepara assets, serializa y guarda. Los workers operan únicamente sobre datos de dominio.
- `Pairs` admite Easy, Normal o Insane a cada lado de la barra y Solo a la derecha. Por semilla se ejecutan dos órdenes en Versus y uno en Solo. A conserva la primera dificultad escrita. Side 0 sitúa A en First y Side 1 en Second. Cada pareja reutiliza apertura. Los dos órdenes son controles de simetría y se cuentan como una sola semilla independiente.
- En espejos B usa una sal distinta para Easy y comienza sus decisiones con `MirrorDelayTicks` de desfase (1 por defecto, 0 para simetría estricta). Con ruido cero y desfase cero pueden producirse acciones idénticas y top-out simultáneo. Controla este sesgo antes de interpretar victorias.
- `Preset` es la ruta del PuzzleConfigAsset, por defecto Assets/Game/Features/Puzzle/Authoring/EndlessPuzzleConfig.asset. Usa PreviousBalance.asset en otro directorio para comparar. `OpponentPreset` permite que B use parámetros de búsqueda de otro asset. Ambos tableros siempre comparten reglas.
- `Overrides` indica la ruta de un JSON parcial de GameplayLabDraft. Usa las claves exactas del borrador. Por ejemplo, `{"Puzzle":{"AttackWarningSeconds":1.6,"Rules":{"EnableClassicGarbagePropagation":true,"ShockPanelPercent":3,"EnableChainedGarbage":true}},"Pressure":{"Mode":0}}`. Versus parte con cancelación activa y sin presión automática. Solo conserva el preset y admite Pressure.Mode 0 sin presión, 1 automática o 2 con Scenario.Volleys. La campaña asigna BoardSeed. Los overrides se aplican a copias en memoria.
- `Revision` identifica la variante de código o hipótesis. Cámbiala al variar la búsqueda o el instrumento. campaign.txt guarda revisión, versión de reglas, sistema, Editor, parámetros y borradores efectivos. Para reanudar tras una interrupción usa los mismos archivos y destino. La herramienta comprueba el manifiesto y omite JSON ya publicados. Cada resultado se renombra tras escribirse por completo. Puede repetirse trabajo del lote interrumpido sin publicar. Conserva las campañas terminadas y usa una carpeta distinta cuando cambie el manifiesto.

## Lectura

Win y Loss son relativas a A. Draw exige dos derrotas simultáneas. TopOut identifica la derrota Solo. TickLimit indica censura por duración. Compara sobre las mismas semillas y límite. Los percentiles son de rango más próximo e incluyen partidas censuradas. Divide Ticks entre 60 para segundos. Milliseconds es tiempo transcurrido por partida en un worker, incluye contención. La suma de workers no mide el tiempo de pared de toda la campaña ni el coste en un teléfono.

Cada JSON registra Score, LastClear, Swaps, Combos (lote de cuatro o más), Chains (eventos de cadena), MaxChain, DangerTicks, StopTicks y TopOut. Sent y Received cuentan celdas transferidas y encoladas. Converted cuenta anchura de capas convertidas y Cancelled potencia neutralizada. Normal, Metal y Chained cuentan bloques que entraron al tablero. ShockPops/Pops mide presencia entre paneles eliminados. Unlocked cuenta desbloqueos de panel. Rejected incluye decisiones sin acción aceptable. En Solo ignora B. Examina Ticks menos LastClear junto con presión, ataques y conversiones para distinguir defensa prolongada de inactividad. Las decisiones por tick lógico excluyen retraso de tareas asíncronas, gestos, renderizado y Relay.

Para comparar automáticamente dos directorios ejecuta `python3 -B Tools/compare_balance.py Logs/Balance/base Logs/Balance/variante > Logs/Balance/comparacion.json`. Usa únicamente la intersección de pareja, semilla y lado. El campo excluded cuenta ficheros descartados por campaña. Exige el mismo límite. Cada métrica de A y B es una media por partida, incluido TopOut como proporción. No guardes la comparación dentro de una carpeta de resultados. Consulta los manifiestos para identificar qué parámetros cambiaron.
