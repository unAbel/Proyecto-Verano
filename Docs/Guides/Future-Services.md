# Roadmap de integraciones y confianza competitiva

## Estado y restricciones

Consulta [multiplayer](../Architecture/Multiplayer.md) para la integración Host-Client. Este documento conserva alternativas históricas y futuras fuera de la implementación vigente.

| Área | Propuesta, fuente de verdad y criterio |
| --- | --- |
| Firebase Authentication, Google Sign-In y Apple Sign-In | Opciones de identidad cuando hagan falta cuentas. El proveedor autentica la sesión. Aplicación posee asociación, recuperación y aislamiento de perfiles. Confirmar requisitos de tienda, consentimiento y recuperación antes de elegir proveedores. El juego local sigue disponible offline. |
| Firestore y Cloud Backup | Alternativas de respaldo personal versionado. Perfil mantiene el progreso local. El backup remoto confirma revisiones de un propietario autenticado. Restauración bajo demanda, resolución explícita de conflictos y ausencia de polling permanente. |
| Cloud Functions y App Check | Opciones para validar admisión y proteger endpoints. Auth identifica al solicitante. App Check añade señales de integridad de la app o dispositivo. Security Rules restringen accesos y forma. El resultado obtiene su legitimidad de una autoridad o evidencia validada. |
| Ranking mundial | Proyección derivada de resultados competitivos admitidos, compartible entre Android/iOS. Usar identidad de partida, revisión de reglas e idempotencia. El archivo local no publica scores oficiales. Paginación y actualizaciones bajo demanda. |
| Crashlytics y Analytics | Diagnóstico y medición cuando haya señal útil. Operaciones y consentimiento fuera de Core. Recoger datos mínimos. |
| Unity Ads y Rewarded Ads | Opción de monetización tras medir el producto. La finalización viene del proveedor y aplicación concede recompensas idempotentes, con verificación proporcional a su valor. Evitar recompensas que alteren una partida oficial en curso. |
| RevenueCat, IAP y derechos adquiridos | Opción comercial futura. La compra procede de la tienda y su confirmación. Derechos derivan de compras o concesiones válidas. La caché de cliente permite UI o acceso offline según contrato. Un récord local carece de autoridad sobre derechos. |
| Multiplayer y Matchmaking | La autoridad del Core posee el estado de partida. La capa de sesión asocia identidad y slot. Matchmaking queda como servicio separado. SDK y transporte son decisiones pendientes. |

Las notas anteriores de autenticación, restore, Firestore y respaldo son [antecedentes históricos](../History/Reference/Future-Persistence.txt). Las propuestas precisas del antecedente se reevaluarán cuando exista la integración.

## Antecedentes de la selección de transporte

| Opción | Compromisos |
| --- | --- |
| Host con P2P directo | Poca infraestructura cuando hay conexión directa. NAT, CGNAT y redes móviles pueden impedirla. Riesgo de exposición de IP entre jugadores. El host puede manipular partidas y su desconexión interrumpe la sesión. |
| Host-Client con Relay | Mayor conectividad y separación de direcciones de peers en esa ruta, con tráfico y costo de relay. El dispositivo anfitrión sigue ejecutando y controlando las reglas. Un relay carece de autoridad sobre gameplay y de protección anti-cheat por sí mismo. |
| Autoridad en servidor dedicado | Mayor control sobre resultados y ausencia de host jugador, a cambio de cómputo, egreso, operación y regiones. Requiere compatibilidad de reglas, latencia medida y políticas de desconexión. |

La [autoridad actual](../Architecture/MatchAuthority.md) recibiría las mismas solicitudes desde cualquiera de estas ubicaciones. Validar latencia, suspensión, transferencia Wi-Fi/móvil y paridad Android/iOS antes de elegir. Protocolo, lobby, reconexión, predicción, rollback y migración de host están pendientes.

## Ranking incremental

- **A · Validación económica.** ID único por partida, participantes vinculados, una confirmación idempotente, verificación de forma/versión, límites por cuenta y separación de abandono, disputa y victoria. Aceptar riesgo residual de manipulación del cliente o host, colusión e identidades múltiples. Sin premios de valor en esta etapa. Las IP se tratan como riesgo del P2P directo.
- **B · Controles selectivos.** Validar partidas de posiciones altas, disputas y anomalías. Comprobar patrones de abandono, repetición de resultados, duplicación de solicitudes y cuentas coordinadas. Una cinta reproducible acredita consistencia, con procedencia y automatización aún abiertas. Medir almacenamiento de evidencias y costo de cómputo.
- **C · Autoridad independiente.** Usar servidor para resultados de mayor valor o cuando crecimiento e ingresos lo permitan. La autoridad confiable mitiga manipulación de ejecución. Colusión y cuentas múltiples todavía requieren políticas y revisión.

Para bajar costos, limitar lecturas del top mundial, escrituras por ID, ejecución de validaciones y reintentos transaccionales. Medir consultas, egreso, retención y operación antes de reforzar. No usar listeners globales ni escribir por tick.

- [Firestore y facturación](https://firebase.google.com/docs/firestore/pricing) · [Transacciones](https://firebase.google.com/docs/firestore/manage-data/transactions)
- [Authentication](https://firebase.google.com/docs/auth) · [App Check](https://firebase.google.com/docs/app-check) · [Security Rules](https://firebase.google.com/docs/firestore/security/rules-conditions)
- [NAT e ICE](https://www.rfc-editor.org/rfc/rfc8445) · [Relay](https://docs.unity.com/en-us/mps-sdk/networking/relay-servers)
- [Derechos en RevenueCat](https://www.revenuecat.com/docs/getting-started/entitlements) · [Recompensas de Unity Ads](https://docs.unity.com/en-us/ads-unity/4.22.0/sdk-integration/s2s-redeem-callbacks)
