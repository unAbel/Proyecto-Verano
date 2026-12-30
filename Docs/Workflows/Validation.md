# Validación de ChainFall

## Orden y límites

1. Empieza por inspección estática. Confirma `pwd -P`, los archivos dentro de alcance, `ProjectSettings/ProjectVersion.txt`, los `asmdef` pertinentes y las referencias. Para una reorganización de texto, comprueba enlaces, frontmatter y hashes. Eso completa la validación sin Unity.
2. Usa Python para inventario, hashes, GUID, fileID locales o evidencia XML. El script de abajo lee el proyecto y escribe el informe por stdout. El análisis YAML acotado localiza referencias ausentes o ambiguas, pero la resolución de componentes y subassets corresponde a Unity. Una simulación auxiliar en Python aporta evidencia geométrica y deja pendiente la prueba del C#. Captura hashes antes de editar y ejecuta el baseline nuevo si está disponible. Las regresiones de comportamiento delicado se ejecutan antes de cambiarlo.
3. Conserva fixtures EditMode reutilizables en `Assets/Game/Tests/EditMode`. `PuzzleSessionTests` y `PuzzleCompetitionTests` usan Core y casos deterministas. `LocalProfileStoreTests` usa disco en directorios aislados. `PuzzleWiringTests` abre la escena de forma aditiva y comprueba componentes, configuración, vinculación, y poses o interacciones sobre vistas. Prefiere un fixture concreto durante iteración y la suite completa al cerrar un cambio de código o wiring que lo justifique.
   `GameplayLabTests` recorre los assets de escenario y prueba comandos y persistencia aislada. `MatchAuthorityTests` verifica ambos slots, comandos inválidos, intercambio de garbage, resultado y reproducción local sin GameObjects. En cambios de determinismo conserva la cinta, semillas y preset del fixture.
4. Usa Unity CLI cuando haga falta importar, compilar, resolver referencias reales o ejecutar esos fixtures. Un log de compilación carece de valor como resultado NUnit. El binario directo fue suficiente en las ejecuciones registradas.
5. Play Mode requiere autorización explícita. EditMode y `-nographics` dejan pendientes la percepción visual en movimiento, respuesta táctil en dispositivo, mezcla real, rendimiento y durabilidad iOS/Android. Registra ese alcance por separado y conserva la revisión visual manual cuando corresponda.

Mantén Unity abierto durante lectura y cambios compatibles con el Editor existente. Solo se necesita cerrar el proyecto para lanzarlo en otra instancia batchmode. Antes del arranque confirma la raíz, revisa `Temp/UnityLockfile` y comprueba el proceso titular. Si está activo, deja pendiente solo la ejecución y continúa lo independiente. El usuario decide el cierre. Un lock sin titular exige diagnóstico. Un archivo temporal atribuible al intento propio se recupera únicamente después de comprobar su identidad y que no haya proceso titular.

## Inventario estático

Desde la raíz, prepara `OUT` en el directorio autorizado de evidencias, con ruta absoluta y distinta para cada intento. `ROOT` debe ser la raíz efectiva.

```sh
ROOT="$(pwd -P)"
OUT="$ROOT/.codex-runs/NOMBRE-DE-TAREA"
AUDIT="$ROOT/.agents/skills/unity-validation/scripts/audit_inventory.py"
mkdir -p "$OUT"

python3 -B "$AUDIT" --root "$ROOT" snapshot Assets Packages ProjectSettings > "$OUT/baseline.json"
python3 -B "$AUDIT" --root "$ROOT" compare "$OUT/baseline.json" > "$OUT/inventory-diff.json"
python3 -B "$AUDIT" --root "$ROOT" references \
  Assets/Game/Scenes/Puzzle.unity \
  Assets/Game/Features/Puzzle/Presentation/Panel.prefab \
  Assets/Game/Features/Puzzle/Presentation/GarbageBlock.prefab \
  Assets/Game/Features/Puzzle/Authoring/PuzzleTheme.asset \
  Assets/Game/Features/Puzzle/Authoring/EndlessPuzzleConfig.asset \
  Assets/Game/Features/Puzzle/Presentation/Art/PuzzleArt.spriteatlas > "$OUT/references.json"
```

Por defecto la comparación falla ante cualquier delta. Para una tarea que apruebe cambios, añade `--allow RUTA` por archivo o árbol permitido. Comprueba GUID del proyecto, de la caché y la forma reservada para referencias integradas. Si falta `Library/PackageCache`, una referencia externa sin resolver requiere una comprobación posterior.

## Comandos de Unity comprobados

Usa el Editor que indique `ProjectVersion.txt`. Ruta instalada en las ejecuciones de referencia:

```sh
UNITY="/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -nographics -projectPath "$ROOT" \
  -runTests -testPlatform EditMode -assemblyNames ChainFall.Tests.EditMode \
  -testResults "$OUT/editmode.xml" -logFile "$OUT/editmode.log"
chainfall_exit=$?
printf '%s\n' "$chainfall_exit" > "$OUT/editmode.exit"
```

Para iterar, `-testFilter 'ChainFall.Tests.EditMode.PuzzleWiringTests'` acota la ejecución y debe quedar reflejado en el informe. `-runTests` termina su propio proceso. Evita `-quit` en ese comando. Distingue un fallo de tests de errores previos de compilación, IPC local, licencia o Package Manager. Revisa la causa antes de reintentar y usa solo permisos autorizados.

Autoría y comprobación de reapertura son otra operación. El método regenera y guarda la escena, los prefabs y el atlas. Ejecútalo solo cuando esa modificación esté dentro del alcance:

```sh
"$UNITY" -batchmode -nographics -quit -projectPath "$ROOT" \
  -executeMethod ChainFall.Features.Puzzle.Authoring.PuzzleSceneAuthoring.Build \
  -logFile "$OUT/authoring.log"
chainfall_exit=$?
printf '%s\n' "$chainfall_exit" > "$OUT/authoring.exit"
```

## Evidencia

Verifica el código de salida, la versión de Unity, flags, errores de compilación y el XML de esa ejecución.

```sh
test "$(cat "$OUT/editmode.exit")" = 0 &&
python3 -B -c '
import sys
import xml.etree.ElementTree as ET

run = ET.parse(sys.argv[1]).getroot()
cases = run.findall(".//test-case")
names = {case.attrib["fullname"] for case in cases}
assert cases and len(names) == len(cases)
assert run.attrib["result"] == "Passed"
assert int(run.attrib["total"]) == int(run.attrib["passed"]) == len(cases)
assert all(case.attrib["result"] == "Passed" for case in cases)
assert run.attrib["failed"] == run.attrib["skipped"] == "0"
print(f"{len(cases)} casos únicos aprobados")
' "$OUT/editmode.xml"
```

En `ElementTree`, toma el resumen de `test-run` y los `test-case` por `fullname`. Contrasta el número real de casos únicos, su resultado y la cifra de omitidos con el resumen y el inventario esperado. Si se reemplaza una prueba al cambiar una regla aprobada, registra ambos nombres. Conserva logs de intentos fallidos. Un marcador de entrega y un XML de otro intento carecen de valor como veredicto nuevo. Consulta el [historial de ejecuciones](../History/README.md).

## Competición

`CompetitiveChannelTests` comprueba admisión, reinicio, geometría, pérdida simulada sobre entrega fiable, corrupción y recuperación. `CompetitionSimulationTests` compara los tres pares de dificultades con semillas 17 y 18 hasta 5400 ticks. Para la campaña ampliada exporta `CHAINFALL_EXTENDED_AI=1` solo en el proceso de pruebas. Usa semillas 17–26, ambos órdenes y 10800 ticks. En XML busca AI seed, Codec delay y Experimental openings. Los valores truncados se cuentan aparte. Guarda un XML distinto por intento. El tráfico registrado es payload simulado. Sigue [la matriz física](../PRUEBAS_FISICAS_ANDROID_IOS.txt) para la evidencia externa.

Para validar la autoría usa `-executeMethod ChainFall.Features.Puzzle.Authoring.PuzzleAssetValidation.ValidateAll` en batchmode con el proyecto libre. Verifica salida y recuento. Ejecuta las [campañas](../Guides/Balance.md) fuera de la suite. PuzzleWiringTests incluye controles de sala, reutilización de efectos y Player Settings. Registra [pruebas físicas](../PRUEBAS_FISICAS_ANDROID_IOS.txt) por separado.
