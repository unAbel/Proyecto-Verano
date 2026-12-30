---
name: chainfall-ai
description: Rival local, planificación y calibración de dificultad de ChainFall.
---

1. Consulta [contrato](../../../Docs/Architecture/ArtificialIntelligence.md) y [autoridad](../../../Docs/Architecture/MatchAuthority.md).
2. Sigue la observación visible de PuzzleAiPlanner hasta MatchAuthority.TrySubmit. Verifica límites, cancelación, ausencia de información oculta y resultados de CompetitionSimulationTests con ambos slots.
3. Aplica [validación](../../../Docs/Workflows/Validation.md). Conserva el Core independiente de Unity y actualiza el contrato afectado.

Para comparar cambios de perfil sigue [BalanceCampaign](../../../Docs/Guides/Balance.md). Mantén iguales semillas, desfase y límites, y distingue censura de empate.
