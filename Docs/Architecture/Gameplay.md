# Gameplay y reglas efectivas

La partida opera a 60 ticks/s con seis columnas, doce filas visibles y doce de reserva. Puzzle Core posee ocupación, relojes, puntuación, procedencia de cadenas y ataques. La UI observa IPuzzleReadView. El preset de producción Learning usa 0,10 filas/s, +0,05 cada 35 s y máximo 0,90. El hover tiene un intervalo independiente de 22 s. Raise corre a 8 filas/s y consume Stop Time cuando se acepta. Consulta [configuración](../Guides/Configuration.md) y [manual](../Guides/INSTRUCCIONES_GAMEPLAY.txt).

## Matches y defensas

Un match comprende líneas horizontales y verticales de al menos tres paneles iguales y elegibles. El tick agrupa celdas únicas. El combo exige al menos cuatro celdas. La cadena exige una causa heredada. Los pops de un lote son escalonados. El último libera soporte y confirma puntuación. Los paneles pueden bajar, recibir ayuda por swaps compatibles y continuar una cadena. Hay aviso en la penúltima fila y gracia de 2 s en techo. La protección durante una resolución es distinta de Stop Time.

Locked Panels son paneles ordinarios con contador de lotes. Se mueven por gravedad y ascenso. Mientras tengan contador, el comando de intercambio se rechaza. AllowLockedPanelsInMatches controla únicamente su participación en la detección. Cada lote confirmado descuenta uno en paneles que siguen en tablero. El contador inicial es 3.

## Formas, materiales y conversión

GarbageSize contiene dimensiones y GarbageKind. La huella pertenece a un único rectángulo. Anchos 1–6 y alturas 1–12 son válidos. La conversión se decide al comenzar el clear. El modo directo es predeterminado. EnableClassicGarbagePropagation amplía el contacto a rectángulos ortogonales, en reposo y del mismo tipo Normal o Metal. Metal se convierte con un solo contacto. Chained necesita contacto directo. Primero se vuelve Normal sin cambiar la huella ni el ID. Un lote posterior puede convertirlo. Una conversión revela una capa inferior y genera paneles con la causa del lote. Las capas restantes conservan tipo e identidad.

Shock es un PanelKind independiente. EnableShockPanels admite su colocación y ShockPanelPercent ajusta su aparición en filas generadas. El preset usa 0 %. EnableMetalGarbage habilita ataques de Shock. Un lote con al menos tres Shock emite una fila Metal 6×1 por cada Shock del tercero en adelante. Combo y Chain mantienen puntuación y formas ya vigentes. EnableChainedGarbage convierte la forma de cadena en Chained al alcanzar ChainedGarbageMinimumChainDepth, entre ×4 y ×10. El preset usa umbral ×4 y generación desactivada.

## Ataques y autoridad

AttackPrepared comunica formas previstas. AttackConfirmed comunica las formas generadas al cierre causal, con cadena primero, Metal de Shock y combos. AttackCancelled comunica potencia retirada de la cola. AttackExcess comunica potencia ofensiva restante. AttackTransferred confirma formas entregadas al participante real. SurvivalPressure puede posponer su próxima emisión mediante RivalDelayed. Las oleadas programadas mantienen sus tiempos.

EnableAttackCancellation desactivado conserva la cola original. Activado, cada celda vale una unidad. La ofensiva consume la cola FIFO antes de GarbageEntered. Un rectángulo recortado conserva tipo, anchura de filas completas y una fila corta sobrante cuando corresponda. 1 y 2 unidades producen 1×1 y 2×1. En versus cada tablero cancela su cola preexistente y MatchAuthority enruta excedentes después de los dos ticks. Si ambas opciones están activas, solo el excedente retrasa SurvivalPressure.

ReadyTick es el primer tick elegible. NextAttackWaitReason refleja gracia, resolución, swap, puerta ocupada y separación tras aterrizaje. El HUD muestra pausa y espera a partir de esos datos. GarbageEntered y GarbageImpact confirman etapas diferentes.

## Generación y competición

`PanelRowGenerator` elige uniformemente entre colores ordinarios permitidos. Los streams PCG son 1 para filas, 2 para presión, 3 para Shock y 67 para conversiones. Este último conserva el contraataque de la semilla 24. Cambiaron otras secuencias previas. Learning conserva AABA al inicio. Versus varía posición y sentido del patrón y usa una semilla compartida al crear la partida. Las siguientes filas pueden divergir al cambiar la ocupación.

`MatchAuthority.TrySubmit` admite en Versus hasta tres swaps y un Raise por slot y tick. Se mantienen las restricciones de solapamiento. El gesto actual rastrea una pareja y un paso en buffer. Core expira el Raise pendiente incluso durante peligro. El preset competitivo habilita cancelación sobre una copia de la configuración normal. Propagación clásica, Shock 3 %, Chained ×4 y Locked son variantes de laboratorio. Conservar puntuación, curva Learning y protección de techo hasta demostrar un defecto.

## Referencias

- [Manual original de Tetris Attack](https://www.world-of-nintendo.com/manuals/super_nes/tetris_attack.shtml)
- [Panel de Pon de Nintendo](https://www.nintendo.co.jp/wii/vc/vc_pa/vc_pa_05.html)
- [Panel Attack, reglas de metal, conversión y cierre](https://raw.githubusercontent.com/sharpobject/panel-attack/master/engine.lua)
- [SEGA, Offset Garbage Puyo](https://www.sega.jp/genesismini2/assets/manual/pdf/EN_Puyo-Puyo-Sun.pdf#page=4)

Las [campañas de balance](../Guides/Balance.md) preservan el preset individual en Solo y habilitan cancelación en la copia de Versus antes de aplicar overrides. Se registran por separado top-out, empate simultáneo y fin por presupuesto. El último es una condición del simulador.
