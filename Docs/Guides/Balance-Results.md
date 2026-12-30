# Observaciones de balance · reglas 2

Las campañas Q usan 60 ticks/s y tope de 21600 ticks. Se invirtieron slots manteniendo aperturas. Dos resultados por semilla verifican simetría, sin duplicar el tamaño independiente de la muestra. El [simulador](Balance.md) mide decisiones síncronas. Estos resultados no predicen tiempos de frame ni dificultad frente a personas.

## Duración y presión

En las semillas 17–26 del ensayo anterior, los seis casos Normal/Easy que sobrepasaban 10800 ticks terminaron en 10882–19779 ticks. En ambos órdenes hubo diez victorias adicionales de Normal y dos de Easy. Insane/Easy terminó la semilla 18 en 10820 ticks. El tope explica las 14 partidas antes inconclusas.

Con 80 semillas (17–96), Normal ganó 136 de 160 contra Easy. Insane ganó 156 contra Easy y 148 contra Normal. Contra Normal perdió diez y quedaron dos censuradas en la semilla 67. Al límite ambos seguían activos, con 220 y 166 celdas enviadas y última eliminación a 16 y 79 ticks del cierre. Insane alcanzó cadenas de cuatro en los cruces de dificultad. Mantener la jerarquía actual y evaluar la respuesta humana antes de endurecer perfiles.

Los espejos con un tick de desfase de B son sensibles al orden de reacción. En Normal/Normal hubo cuatro empates reales y 120 límites de 160. En Insane/Insane hubo 62 límites. En las truncadas de ambos grupos hubo una eliminación en los últimos 288 ticks como máximo y medianas de 157 y 364 celdas enviadas entre ambos. La supervivencia simultánea con presión merece más estudio. La actividad observada descarta una parada sostenida al final. No demuestra por sí sola que una estrategia defensiva sea óptima. Alternar también el desfase en estudios de ventaja de iniciativa.

## Variantes

Se compararon 720 resultados por campaña sobre claves comunes. Con propagación clásica, Shock al 3 % y Chained desde ×4 combinados, Normal/Normal bajó de 120 a 86 límites en 160 partidas. Normal/Easy pasó de 136 a 118 victorias de Normal. Insane/Easy pasó de 156 a 144 de Insane. La duración media de Normal/Easy bajó de 10663 a 8409 ticks, mientras que Insane/Easy subió de 4557 a 5393. Mantener las tres reglas experimentales. Para atribuir causalidad ensayar cada opción por separado con las mismas semillas y perfiles. Evitar ajustar la curva global a partir de espejos o computar límites como empates.
