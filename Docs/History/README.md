# Historial y evidencias

Las cifras corresponden a cada entrega. Los logs, XML, hashes y checkpoints permanecen bajo `.codex-runs` en la raíz.

| Entrega | Evidencia |
| --- | --- |
| [MVP inicial](08_ENTREGA_MVP.md) | [34 casos EditMode](../../.codex-runs/panelrise/01a23143-af6a-7a01-8fce-8dcd38232250/editmode.xml) |
| [V2](09_ENTREGA_V2.md) | [57 casos EditMode](../../.codex-runs/panelrise-v2/01a23168-81f0-7861-af11-7da4b0c212d4/editmode.xml) |
| [V3](11_ENTREGA_V3.md) | [69 casos EditMode](../../.codex-runs/panelrise-v3/editmode.xml) |
| V3 · Contacto directo de garbage y contraste de preview | [79 casos EditMode](../../.codex-runs/panelrise-garbage-preview/editmode.xml) · [log](../../.codex-runs/panelrise-garbage-preview/editmode.log) · [auditoría](../../.codex-runs/panelrise-garbage-preview/validation.json) |
| Autoridad local, determinismo y guardado | [Baseline 79/79](../../.codex-runs/panelrise-authority/baseline.xml) · [Regresiones previas](../../.codex-runs/panelrise-authority/regressions-before.xml) · [Final 92/92](../../.codex-runs/panelrise-authority/verified-editmode.xml) · [Log](../../.codex-runs/panelrise-authority/verified-editmode.log) · [Código de salida](../../.codex-runs/panelrise-authority/verified-editmode.exit) · [Auditoría](../../.codex-runs/panelrise-authority/validation.json) |
| ChainFall · Gameplay Lab y nuevas mecánicas | [Baseline 92/92](../../.codex-runs/chainfall-lab/baseline.xml) · [Final 132/132](../../.codex-runs/chainfall-lab/final-editmode.xml) · [Log](../../.codex-runs/chainfall-lab/final-editmode.log) · [Auditoría](../../.codex-runs/chainfall-lab/validation.json) |

La ejecución final de ChainFall usó Unity 6000.6.9f1 y terminó con código 0. El cambio de identidad se aplica a la documentación vigente y a la evidencia nueva. El baseline de esta iteración se ejecutó de nuevo. Los informes históricos conservan los resultados de su propia entrega.

[Referencias históricas](Reference/) conserva la preparación y el prompt de la primera entrega, el ejemplo de supervisor y el diseño de cuentas y nube. Sus instrucciones y valores corresponden al contexto de origen.
