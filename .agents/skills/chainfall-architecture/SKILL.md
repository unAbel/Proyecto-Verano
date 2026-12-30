---
name: chainfall-architecture
description: Audita o cambia autoridad, reglas, ownership, naming, dependencias, tablero, competición o perfil local de ChainFall.
---

1. Confirma el dueño, el flujo y el `asmdef` en [Overview](../../../Docs/Architecture/Overview.md) y [guía de código](../../../Docs/Guides/Read-the-Code.md). Preserva reglas y assets funcionales. En desarrollo temprano corrige estructura deficiente cuando la ganancia sea concreta.
2. Aplica KISS y nombres en inglés que expliquen intención y unidades. `CanParticipateInMatch` nombra elegibilidad, `DurationTicks` nombra unidades y `TryUpdateBestScore` nombra la operación en memoria. Busca predicados que expliquen la decisión, comandos que indiquen efectos y comentarios sobre invariantes. Evita clases o interfaces que solo reenvíen llamadas. Aplica estos criterios también a fixtures y pruebas.
3. Clasifica el dato como balance, regla, invariante, estado o proyección. Sigue la fuente efectiva en [Configuration](../../../Docs/Guides/Configuration.md). Un campo de Inspector no debe convertirse en una regla paralela. Una configuración requerida se valida al componer.
4. Sigue las solicitudes hasta [la autoridad](../../../Docs/Architecture/MatchAuthority.md), y la regla hasta [Gameplay](../../../Docs/Architecture/Gameplay.md). Mantén visible el orden del tick. Antes de cambiar una transición delicada, añade una regresión de estado y eventos. Para perfil consulta [Persistence](../../../Docs/Architecture/Persistence.md).
5. Revisa la [validación](../../../Docs/Workflows/Validation.md) y actualiza la documentación vigente con los nombres, propietarios y contratos que quedaron en código.

6. Usa identificadores en inglés y documentación en español con sus nombres precisos. Prefiere nombres largos y explícitos. En Runtime, avisa una vez con Debug.LogWarning si hay recuperación y detén el sistema inválido con Debug.LogError si falta configuración obligatoria. Las simulaciones carecen de dependencias de Unity. Valida el borrador de Gameplay Lab antes de aplicar; revisa [Gameplay](../../../Docs/Architecture/Gameplay.md).

Para capturas, replays y competición consulta [autoridad](../../../Docs/Architecture/MatchAuthority.md), [IA](../../../Docs/Architecture/ArtificialIntelligence.md) y [multiplayer](../../../Docs/Architecture/Multiplayer.md).
