# Trabajo en dos fases y reanudación

1. Confirma raíz con `pwd -P`, alcance, archivos y estado inicial. En Fase 1 lee el código, los contratos pertinentes y las evidencias. Entrega hallazgos, propuesta, validación, límites y permisos aplicables. Espera aprobación explícita.
2. Al iniciar Fase 2, verifica raíz, aprobación y checkpoint. Conserva cambios locales. Emplea hashes si no hay repositorio o si la tarea requiere comparar assets y metadatos. Registra trabajo, archivos, verificación real, bloqueos y siguiente paso después de cada bloque coherente.
3. Guarda checkpoint y evidencias por tarea bajo `.codex-runs/` o la ruta autorizada. Separa los intentos y conserva el último resultado válido. Continúa los pasos independientes si un permiso o el Editor bloquean una comprobación. La decisión de alcance del usuario y los permisos técnicos del entorno son comprobaciones distintas.
4. En una reanudación, usa el mismo contexto de tarea, checkpoint y, cuando aplique, el mismo ID de sesión validado. El supervisor es opcional y requiere aprobación. Comprueba los flags y esquema reales antes de ejecutarlo. Evita dobles ejecuciones y reintenta solo tras identificar la causa. Un marcador de cierre acredita el estado declarado. La evidencia técnica se verifica por separado.
5. Entrega cambios, resultados y comprobaciones pendientes con rutas. Verifica que AGENTS, skills y contratos afectados describan la implementación final. Usa el [procedimiento de validación](Validation.md).

La [referencia histórica de reanudación](../History/Reference/CODEX_GUIA_DOS_FASES_Y_REANUDACION_ORIGINAL.txt) conserva el ejemplo de otro proyecto y los supuestos de su CLI y cuota.

Para la ejecución gameplay-ai-multiplayer usa `.codex-runs/gameplay-ai-multiplayer/`. Contrasta approved-prompt.txt, checkpoint.json, hashes y los XML de evidence antes de reanudar. El resumen final es final-report.md y la última suite completa ocupa evidence/final-editmode.xml. Preserva los archivos del supervisor. Actualiza el checkpoint mediante reemplazo atómico.
