---
name: chainfall-multiplayer
description: Sesiones, protocolo, autoridad online y recuperación de ChainFall.
---

1. Consulta [contrato](../../../Docs/Architecture/Multiplayer.md) y [autoridad](../../../Docs/Architecture/MatchAuthority.md).
2. Sigue OnlineMatch, RelayConnection y CompetitiveChannel. Comprueba los paquetes resueltos, la asociación al slot, generación, tick confirmado y limpieza. Repite CompetitiveChannelTests y distingue simulación de UGS real.
3. Aplica [validación](../../../Docs/Workflows/Validation.md). Conserva el Core independiente de Unity y actualiza el contrato afectado.

Comprueba que los lotes inválidos conservan hash, tick y eventos. Revisa cancelación durante desempate y confirmación de revancha según el contrato.
