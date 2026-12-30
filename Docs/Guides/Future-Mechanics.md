# Mecánicas futuras · propuestas pendientes

## Blocked Cell

Una celda fija podría existir independientemente de la ocupación y mantenerse durante la partida. Interrumpiría matches e impediría swaps y ocupación directa. La idea del efecto de agujero negro es eliminar un panel jugable que ascienda a su posición. Un panel que cae usaría la celda como soporte. Queda por decidir el tratamiento de garbage rectangular que toque o cruce esa posición. La eliminación automática puede facilitar demasiado la partida y crear una vía de descarte dominante. También requiere definir atribución de cadenas y qué ve la preview.

## Teleport Cell

Propuesta de pares fijos de portales identificados por color. La entrada tiene flecha hacia arriba, a partir de la segunda fila. La salida tiene flecha hacia abajo a su misma altura o más arriba. Se activa exclusivamente cuando un panel jugable asciende desde la celda inferior hacia la entrada. Si la salida está vacía se traslada el panel. Si contiene un panel elegible, ambos se intercambian. Garbage en el destino impide activar el portal. Garbage puede atravesar las posiciones de portal. Gravedad, swaps horizontales y llegada a una salida carecen de activación. Paneles en resolución quedan fuera y se impide recursión. Después se aplican gravedad, matches, cadenas y top-out normales.

El diseño visual propuesto sitúa flechas y glow por encima de los paneles. VFX observa el resultado y carece de autoridad. Quedan pendientes un orden reproducible de ascenso, destinos competidos simultáneamente, atribución causal, matches imprevistos, interacción con bloqueos y otros tipos de garbage, y carga mental al leer las dos posiciones.

## Otras ideas

Armaduras, otros estados de bloqueo, power-ups, materiales y obstáculos nuevos e ideas inspiradas en Candy Crush y Royal Match son líneas pendientes de diseño. Su eventual evaluación depende de si añaden decisiones tácticas legibles y comprobables sin comprometer gravedad, determinismo o tiempos. Estas notas no establecen contratos de implementación.
