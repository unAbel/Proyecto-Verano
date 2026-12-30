# Arquitectura de ChainFall

Demo indie móvil portrait en desarrollo temprano. No existen usuarios en producción ni una edición comercial publicada. ChainFall es la identidad técnica y el nombre visible de esta etapa. El nombre comercial puede evolucionar de forma independiente. La base de Tetris Attack sostiene el MVP y evolucionará con mecánicas originales, modos y multiplayer competitivo. Podemos corregir deuda y convenciones en esta etapa manteniendo comportamiento y assets útiles. Reevaluaremos la política al publicar.

La prioridad es corrección, legibilidad, simplicidad, responsabilidades claras, mantenimiento y evolución. KISS, YAGNI, DRY y SOLID se aplican cuando reducen riesgo o facilitan leer el sistema. La raíz de composición conecta dependencias explícitas. No hay contenedor, event bus global, motor genérico de reglas ni dependencias de red en Core.

| Bloque | Dueño y dependencias |
| --- | --- |
| `ChainFall.Puzzle.Core` | C# puro. El tablero es dueño de la ocupación. La sesión resuelve cada tablero. La autoridad coordina comandos y participantes. El controlador local convierte tiempo de frame en ticks. |
| `ChainFall.Runtime` | Depende de Core, los assemblies de multiplayer, uGUI e Input System. Bootstrap compone Puzzle y Profile. Presentación mantiene estado de UI y animaciones. Profile mantiene el récord local. |
| `ChainFall.Multiplayer.Protocol` | Canal C# puro de comandos y confirmaciones. Depende de Core. |
| `ChainFall.Multiplayer.Unity` | Sesiones, identidad, Relay y Unity Transport. Depende del protocolo y Core. |
| `ChainFall.Puzzle.Editor` | Assembly exclusivo del Editor. Usa APIs de authoring para generar escena, prefabs y atlas cuando se decide reconstruirlos. La escena guardada vive en `Assets/Game/Scenes/Puzzle.unity`. |
| `ChainFall.Tests.EditMode` | Pruebas C# de dominio y autoridad, guardado en directorio aislado y escena/prefabs en EditMode. |

Los presets contienen datos de diseño. El dominio contiene el comportamiento y el estado autoritativo. Un snapshot visual es una proyección. Las reglas de nomenclatura aplican a todo cambio, también a pruebas. Los namespaces y assemblies actuales son identidad técnica y su eventual evolución se decide por claridad.

## Patrones que usa el proyecto

La raíz de composición crea las dependencias en Bootstrap. Los comandos expresan intenciones explícitas y conservan la respuesta síncrona que exige el drag. El tablero usa fases por celda y un paso fijo para resolver transiciones en orden. Los eventos semánticos salen por participante. Presentación reutiliza vistas y efectos mediante pools. El perfil usa una frontera de almacenamiento que permite comprobar fallos de escritura sin depender del ciclo de escena.

- [Recorrido del código](../Guides/Read-the-Code.md)
- [Reglas de gameplay](Gameplay.md)
- [Autoridad y determinismo](MatchAuthority.md)
- [Presentación](Presentation.md)
- [Perfil local](Persistence.md)
- [Configuración](../Guides/Configuration.md)
- [Servicios futuros](../Guides/Future-Services.md)

## Modos

`GameBootstrap` crea el menú en la misma escena. Solo Individual entrega puntuaciones al perfil. Lab conserva su borrador. Versus usa dos sesiones con cancelación y sin presión automática. [IA](ArtificialIntelligence.md) y [multiplayer](Multiplayer.md) comparten la autoridad de Core. El arranque offline no inicializa los servicios.

La assembly de Editor contiene [validación y autoría](../Guides/Configuration.md), [simulación](../Guides/Balance.md) y MobileBranding. Las tres herramientas son locales. Consulta la [preparación móvil](../CONFIGURACION_IOS_ANDROID.txt) antes de exportar.
