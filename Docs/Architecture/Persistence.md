# Persistencia local

`GameBootstrap` entrega RunId y score a `ProfileService.TryUpdateBestScore` al terminar una partida individual fuera de Lab. El booleano dice si se elevó el récord en memoria. El servicio mantiene el pendiente de escritura hasta que `IProfileStore` confirme. Al suspender, Bootstrap hace flush aunque la partida ya esté en pausa o terminada. Perder foco, salir o guardar un récord también ofrecen puntos de reintento. Un flush limpio no toca disco.

La ruta es `Application.persistentDataPath/profile.json`. `ProfileSaveV1` contiene `schemaVersion = 1`, `saveId` estable y `bestScore` no negativo. Un solo `ProfileService` de la escena posee las escrituras síncronas en el hilo principal. `LocalProfileStore` clasifica principal, backup y temporal una vez por operación. Comprueba identidad y monotonicidad y escribe un temporal en el mismo directorio con flush. Mueve al crear o reemplaza el principal, respaldando solo un principal válido. Un temporal válido de primera creación se recupera si falta principal y backup. Un temporal residual carece de precedencia sobre un principal confirmado. Se preservan datos irrecuperables y esquemas futuros.

Las pruebas usan directorios aislados. El diseño presupone un único escritor dentro del proceso. No hay coordinación entre procesos. EditMode verifica macOS y escenarios controlados, pero no la durabilidad frente a pérdida de energía ni la compatibilidad de reemplazo en IL2CPP móvil. Guardar flujo terminal no requiere mantenimiento de la partida activa.

El progreso personal puede exportarse en JSON versionado cuando haya backup. El contrato remoto incluirá propietario y política de conflicto. Preferencias locales, estado temporal, identidad, resultados competitivos, compras y derechos mantienen dueños distintos. El JSON local carece de autoridad para el ranking. [Servicios futuros](../Guides/Future-Services.md) · [Marca e identidad de aplicación](../Guides/Configuration.md#marca-e-identidad-de-aplicación)

## Preferencias experimentales

GameplayLabStore conserva solo el último GameplayLabDraft válido y aplicado en gameplay-lab.json. Usa temporal y reemplazo con backup en el directorio persistente. Al leer valida esquema y contenido creando un controlador nuevo. GameBootstrap conserva el perfil de récord en profile.json. Una partida Lab carece de efectos sobre ese récord. El nombre de producto cambió de Demo a ChainFall. En macOS Editor puede cambiar Application.persistentDataPath. El perfil previo permanece donde estaba y esta versión carece de migración entre esas rutas.

La IA y Online se procesan fuera de `TryTakeResult`. No guardan puntuaciones en el perfil. La identidad anónima la administra Authentication. Las capturas y cintas de Core pertenecen a la partida en memoria. Las preferencias de Lab no se aplican a Versus.
