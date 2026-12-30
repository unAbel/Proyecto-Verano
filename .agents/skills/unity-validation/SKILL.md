---
name: unity-validation
description: Elige y ejecuta comprobaciones estáticas, auditoría de referencias, compilación o pruebas EditMode de ChainFall y verifica sus evidencias.
---

1. Delimita cambios con [Validation](../../../Docs/Workflows/Validation.md). Captura hashes y nombres NUnit antes de editar. Distingue evidencia histórica de una ejecución base nueva.
2. Usa [audit_inventory.py](scripts/audit_inventory.py) para referencias, metadatos y hashes sin Editor. Para cambios delicados, ejecuta primero una regresión que demuestre el fallo o fije el comportamiento anterior. Los fixtures de autoridad ejercitan dos tableros sin GameObjects.
3. Usa los comandos documentados de Unity solo cuando aporten evidencia. Verifica que este proyecto esté libre antes de batchmode. No cierres el Editor. Play Mode requiere autorización explícita.
4. Comprueba código de salida, log, XML del intento, casos únicos y fallos. Preserva cobertura al migrar fixtures y explica equivalencias. Declara pendientes la prueba visual, el tacto, la durabilidad móvil y el determinismo Android/iOS que aún no se hayan comprobado.

5. Para escenarios, carga los assets reales y prueba las jugadas en la misma MatchAuthority. Para regeneraciones de evidencia conserva baseline separado, XML independiente y hashes. Coteja el manual con las pruebas y deja pendientes imagen, tacto y sonido.

Incluye CompetitiveChannelTests y CompetitionSimulationTests según [validación](../../../Docs/Workflows/Validation.md). Separa tráfico simulado, campañas truncadas y validación física.

Ejecuta PuzzleAssetValidation.ValidateAll al editar Inspectors o escenarios. Para campañas separadas de NUnit consulta [balance](../../../Docs/Guides/Balance.md).
