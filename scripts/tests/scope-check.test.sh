#!/usr/bin/env bash
# Tests de scripts/scope-check.sh: repositorio git temporal, cambios y descripción de tarea.
# Uso: bash scripts/tests/scope-check.test.sh   (salida 0 si todos pasan)
set -uo pipefail

SCRIPT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/scope-check.sh"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
fails=0; total=0

# setup: repo con un fichero y un test que ya existen en la base.
setup() {
  rm -rf "$WORK/repo"; mkdir -p "$WORK/repo"; cd "$WORK/repo" || exit 2
  git init -q -b base . && git config user.email t@t && git config user.name t
  mkdir -p src tests && echo a > src/Existing.cs && echo t > tests/OldTests.cs
  git add -A && git commit -qm base
}

# check <nombre> <código esperado> <descripción> : ejecuta scope-check contra la rama base.
check() {
  local name="$1" want="$2" spec="$WORK/spec.md" out code
  printf '%s\n' "$3" > "$spec"
  out="$(bash "$SCRIPT" "$spec" base 2>&1)"; code=$?
  total=$((total + 1))
  if [[ "$code" == "$want" ]]; then echo "ok    $name"
  else echo "FALLO $name (esperado $want, salió $code)"; sed 's/^/      | /' <<<"$out"; fails=$((fails + 1)); fi
}

# Varias rutas en una línea, separadas por comas, con «(nuevo)» en cada una.
setup; mkdir -p src/Interfaces; echo x > src/Interfaces/ISender.cs; echo x > src/Phone.cs; echo x > tests/PhoneTests.cs
check "varias rutas por línea" 0 $'## Rutas permitidas\n*   `src/Interfaces/ISender.cs` (nuevo), `src/Phone.cs` (nuevo), `tests/PhoneTests.cs` (nuevo)\n\n## Verificación\nx'

# Separadores «;» y «y».
check "separadores ; y «y»" 0 $'## Rutas permitidas\n- `src/Interfaces/ISender.cs`; `src/Phone.cs` y `tests/PhoneTests.cs`'

# Una ruta que falta sigue fallando.
check "ruta no permitida" 1 $'## Rutas permitidas\n- `src/Interfaces/ISender.cs`, `src/Phone.cs`'

# «(nuevo)» se aplica a su ruta, no a la siguiente: modificar Existing.cs está permitido.
setup; echo b >> src/Existing.cs; echo x > src/New.cs
check "(nuevo) solo en su ruta" 0 $'## Rutas permitidas\n- `src/New.cs` (nuevo), `src/Existing.cs`'
check "(nuevo) sobre un fichero existente" 1 $'## Rutas permitidas\n- `src/Existing.cs` (nuevo), `src/New.cs`'

# Un `código` dentro de un comentario no es una ruta.
setup; echo b >> src/Existing.cs; echo x > Include
check "código en comentario no es ruta" 1 $'## Rutas permitidas\n- `src/Existing.cs` (solo el `Include`)'

# Globs en la misma línea y un test existente: un glob general (también `tests/**`) no basta; uno
# que empieza en una carpeta concreta de tests, sí.
setup; echo u >> tests/OldTests.cs; echo b >> src/Existing.cs
check "glob general no cubre test existente" 1 $'## Rutas permitidas\n- `src/**`, `**`'
check "glob de tests cubre test existente" 0 $'## Rutas permitidas\n- `src/**`, `tests/Old*`'

# Formato anterior: una ruta por línea y lista simple sin comillas.
check "una ruta por línea" 0 $'## Rutas permitidas\n- `src/Existing.cs`\n- `tests/OldTests.cs` (solo añadir)'
check "lista simple" 0 $'src/Existing.cs\ntests/OldTests.cs'

echo "scope-check: $((total - fails))/$total"
(( fails == 0 ))
