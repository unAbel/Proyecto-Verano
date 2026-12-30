# Online Versus

## Propiedad y confianza

`GameBootstrap.Connect` crea `OnlineMatch` bajo demanda. `OnlineMatch` inicializa Unity Services, recupera o crea identidad anónima y solicita una sesión para dos jugadores. Una sala privada usa código de sesión. Quick Join público filtra plazas y la huella de reglas indexada en String1. Usa una espera variable y una sola consulta de desempate si se acaba de crear una sala pública vacía. La sala de menor ID tiene prioridad. El otro Host bloquea admisiones y confirma que sigue solo antes de cerrar y tratar de unirse al destino. La convergencia entre dos salas creadas por separado requiere prueba real. El código de sala se trata como información privada.

`RelayConnection` implementa `INetworkHandler` del SDK mediante Unity Transport con DTLS y canal fiable secuenciado. La implementación instalada de MPS 2.5.1 pasa la asignación por `RelayServerData` en ambos roles cuando no se usa Entities. Mantener la comprobación de endpoint y cifrado al actualizar.

El creador ocupa First. El otro miembro ocupa Second. Cada jugador publica el SHA-256 de un nonce aleatorio en su propiedad de miembro proof. El peer envía el nonce sobre Relay. Se contrasta con el miembro autenticado de la sesión y se retiene su identificador para la reconexión. El Host bloquea nuevas admisiones. Los mensajes de input carecen de un campo para escoger slot. Este protocolo asocia la conexión a la sesión bajo confianza en UGS y en el Host. El creador puede modificar su simulación, ignorar entradas o desconectarse. No usar estos resultados como ranking fiable.

## Flujo y formato

La preparación compara versión y configuración. El Host elige la semilla y aumenta la generación. Ready permite estimar medio RTT para ajustar la cuenta atrás de tres segundos. `HostTickClock` acumula tiempo monotónico y ejecuta como máximo ocho pasos por actualización. Una deuda superior a quince segundos interrumpe la partida.

`CompetitiveChannel` pertenece al assembly C# puro de protocolo. Versión 1, enteros little endian, tick inicial inclusivo y final exclusivo. `PuzzleCommand.Encode` usa 0–119 para pares, fila y dirección y 120–132 para Raise. Cada input tiene 15 bytes incluyendo versión, tipo, generación, secuencia, tick observado y acción. El Host deduplica y acepta en el límite actual hasta 120 ticks de antigüedad. La secuencia confirmada incluye rechazos procesados. La aceptación se conoce por las acciones publicadas en el lote.

Cada lote contiene 19 bytes de cabecera, dos por acción y 16 de hash cada 60 ticks y en el resultado. Se publica al ejecutar acciones o al cerrar hasta seis ticks. Solo tras validar el lote se publica el nuevo `ConfirmedTick`. El canal fiable es responsable de las retransmisiones y del orden. Los ataques se derivan en Core. La predicción admite hasta 16 solicitudes pendientes y 12 ticks de adelanto. Solo se drenan los eventos de la simulación confirmada.

## Recuperación y salida

La divergencia pide al Host una cinta verificable de recuperación. Se cierra el tick, se pausa la publicación y se transmiten fragmentos de hasta 900 bytes con un total máximo de 180000. El Client reconstruye fuera del hilo principal, valida la semilla, los hashes y el tick y sustituye la partida de una vez. La confirmación reanuda el reloj. El coste de reconstrucción crece con la partida. Hay dos recuperaciones y una espera acotada de 15 segundos. La reconexión de transporte solo es viable mientras el enlace Relay y la sesión sigan siendo reutilizables. Se intentan hasta dos reconexiones. Si se pierde el Host, se interrumpe la partida. No hay migración.

La revancha requiere dos votos y confirmación del resultado. Abandonar intenta enviar Leave y libera driver y sesión. El Host elimina su sala y el Client la abandona. Una salida comunicada durante el juego concede la victoria al otro participante. La pérdida silenciosa de autoridad produce interrupción. Si el servicio ya no acepta la limpieza, el SDK registra el error y la expiración depende de UGS. Cancelar invalida la operación de apertura. Un cierre pendiente impide abrir una segunda sala. El juego offline permanece disponible. Ver [manual](../INSTRUCCIONES_MULTIPLAYER_UNITY.txt) y [pruebas físicas](../PRUEBAS_FISICAS_ANDROID_IOS.txt). La compilación y el transporte simulado no validan el servicio real.

El Client ensaya cada lote sobre una copia sin registro de replay y verifica acciones, resultado y hash antes de aplicar el mismo lote a la autoridad confirmada. Un fallo no publica eventos parciales. Este aislamiento supone una segunda simulación local de hasta seis ticks por lote. La deuda predictiva se reinicia al instalar una recuperación. OnlineMatch limita cada fragmento a 900 bytes de datos y admite la confirmación de resultado después de ambos votos. El rol de sala se registra antes de esperar el desempate de Quick Join para limpiar una creación cancelada.
