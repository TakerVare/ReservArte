#!/usr/bin/env bash
# Comprobación de alcance de la fábrica local (H-56): el diff de la rama solo puede tocar las rutas
# permitidas de su tarea.
#
# Uso: scripts/scope-check.sh <fichero-de-rutas> [base]
#   fichero    la descripción de la tarea en Markdown (se lee su sección «## Rutas permitidas») o
#              una lista simple, una ruta por línea (# para comentarios)
#   base       rama o commit contra el que se compara (por defecto origin/develop); se usa su
#              merge-base, e incluye lo commiteado, lo modificado sin commitear y lo nuevo sin seguir
# Rutas: exactas o globs. `*` no cruza carpetas, `**` sí, `?` es un carácter; una ruta acabada en /
# es la carpeta entera. Una línea con `ruta` entre comillas invertidas toma esa ruta y lo demás es
# comentario; «(nuevo)» en el comentario exige que el fichero sea nuevo. Una línea puede llevar
# varias rutas separadas por coma, «;» o «y» (`a` (nuevo), `b` y `c`); un `código` dentro de un
# comentario no cuenta como ruta.
# Tests: un test que ya existía (tests/, reservarte-web/e2e/, __tests__/, *.spec.ts, *.test.ts) solo
# se puede modificar o borrar si lo permite una ruta exacta o un glob que empiece en una carpeta de
# tests. Un glob general (`ReservArte-API/**`) no basta. Los tests nuevos siguen la regla normal.
# Salida: 0 si todo está dentro; 1 si algo sobra; 2 si el uso es incorrecto.
set -uo pipefail

usage() { awk 'NR>1 && !/^#/{exit} NR>1{sub(/^# ?/,""); print}' "${BASH_SOURCE[0]}"; exit 2; }

[[ "${1:-}" == "-h" || "${1:-}" == "--help" ]] && usage
spec="${1:-}"; base="${2:-origin/develop}"
[[ -n "$spec" ]] || usage
[[ -f "$spec" ]] || { echo "scope-check: no existe el fichero de rutas «$spec»" >&2; exit 2; }

ROOT="$(git rev-parse --show-toplevel 2>/dev/null)" || { echo "scope-check: no es un repositorio git" >&2; exit 2; }
cd "$ROOT"
mb="$(git merge-base "$base" HEAD 2>/dev/null)" || { echo "scope-check: no se encuentra la base «$base»" >&2; exit 2; }

# --- Rutas permitidas -------------------------------------------------------------------------
# Si el fichero tiene la sección «Rutas permitidas», solo cuenta esa sección.
section() {
  if grep -qiE '^#+[[:space:]]*Rutas permitidas' "$spec"; then
    awk 'tolower($0) ~ /^#+[ \t]*rutas permitidas/ { on = 1; next } on && /^#/ { exit } on' "$spec"
  else
    cat "$spec"
  fi
}

patterns=(); notes=()
while IFS= read -r raw; do
  line="${raw%$'\r'}"
  line="$(sed -E 's/^[[:space:]]*([-*+][[:space:]]+)?//; s/[[:space:]]+$//' <<<"$line")"
  [[ -z "$line" || "$line" == \#* ]] && continue
  if [[ "$line" == *\`*\`* ]]; then
    # Varias rutas por línea: la primera entre comillas invertidas siempre cuenta; las siguientes,
    # solo si las separa de la anterior una coma, «;» o «y» (sin contar los comentarios entre
    # paréntesis). Así, «(solo el `Include`)» es comentario y no ruta.
    # El texto entre una ruta y la siguiente es el comentario de la primera («(nuevo)» incluido).
    rest="$line"; current=""; note=""
    while [[ "$rest" =~ ^([^\`]*)\`([^\`]+)\`(.*)$ ]]; do
      before="${BASH_REMATCH[1]}"; seg="${BASH_REMATCH[2]}"; rest="${BASH_REMATCH[3]}"
      sep="$(sed -E 's/\([^)]*\)//g; s/[[:space:]]+//g' <<<"$before")"
      if [[ -z "$current" ]]; then
        current="$seg"
      elif [[ "$sep" == "," || "$sep" == ";" || "$sep" == "y" ]]; then
        patterns+=("$current"); notes+=("$note$before")
        current="$seg"; note=""
      else
        note+="$before\`$seg\`"
      fi
    done
    patterns+=("$current"); notes+=("$note$rest")
  elif [[ "$line" != *[[:space:]]* ]]; then
    patterns+=("$line"); notes+=("")
  else
    echo "aviso: línea sin ruta, ignorada: $line"
    continue
  fi
done < <(section)

for i in "${!patterns[@]}"; do
  p="${patterns[$i]#./}"
  [[ "$p" == */ ]] && p="$p**"
  patterns[$i]="$p"
done

if (( ${#patterns[@]} == 0 )); then
  echo "scope-check: «$spec» no tiene ninguna ruta permitida" >&2
  exit 2
fi

# Glob → expresión regular extendida anclada.
glob_re() {
  local g="$1" out="" i c n
  for (( i = 0; i < ${#g}; i++ )); do
    c="${g:i:1}"; n="${g:i+1:1}"
    if [[ "$c" == "*" && "$n" == "*" ]]; then
      if [[ "${g:i+2:1}" == "/" ]]; then out+="(.*/)?"; i=$((i + 2)); else out+=".*"; i=$((i + 1)); fi
    elif [[ "$c" == "*" ]]; then out+="[^/]*"
    elif [[ "$c" == "?" ]]; then out+="[^/]"
    elif [[ "$c" =~ [].[^$()|+{}\\] ]]; then out+="\\$c"
    else out+="$c"
    fi
  done
  printf '^%s$' "$out"
}

is_test() { [[ "$1" == tests/* || "$1" == reservarte-web/e2e/* || "$1" == */__tests__/* || "$1" == *.spec.ts || "$1" == *.test.ts ]]; }
is_glob() { [[ "$1" == *[*?]* ]]; }
# Un glob «apunta a tests» si lo que va antes del primer comodín ya es una ruta de tests.
glob_targets_tests() { local prefix="${1%%[*?]*}"; [[ "$prefix" == tests/?* || "$prefix" == reservarte-web/e2e/* || "$prefix" == *__tests__/* ]]; }

regexes=()
for p in "${patterns[@]}"; do regexes+=("$(glob_re "$p")"); done

# --- Cambios ----------------------------------------------------------------------------------
changes="$( { git diff --name-status --no-renames "$mb"; git ls-files --others --exclude-standard | sed 's/^/A\t/'; } | LC_ALL=C sort -u -k2)"

if [[ -z "$changes" ]]; then
  echo "ALCANCE: OK · sin cambios respecto a $base"
  exit 0
fi

bad=0; total=0
while IFS=$'\t' read -r status file; do
  [[ -z "$file" ]] && continue
  total=$((total + 1)); status="${status:0:1}"
  matched=-1; test_ok=false; new_required=false
  for i in "${!patterns[@]}"; do
    if [[ "$file" =~ ${regexes[$i]} ]]; then
      (( matched < 0 )) && matched=$i
      if ! is_glob "${patterns[$i]}" || glob_targets_tests "${patterns[$i]}"; then test_ok=true; fi
      [[ "${notes[$i]}" == *"(nuevo)"* ]] && new_required=true
    fi
  done
  if (( matched < 0 )); then
    echo "FUERA       $status  $file"
    if [[ "$status" == "A" ]]; then
      echo "            no está en las rutas permitidas. Es nuevo: bórralo (git rm -f '$file' o rm '$file')."
    else
      echo "            no está en las rutas permitidas. Deshazlo: git checkout $mb -- '$file'."
    fi
    bad=$((bad + 1))
  elif [[ "$status" != "A" ]] && is_test "$file" && ! $test_ok; then
    echo "TEST        $status  $file"
    echo "            es un test que ya existía y la tarea no permite tocarlo (solo un glob general lo cubre). Deshazlo: git checkout $mb -- '$file'; escribe el test nuevo en otro fichero."
    bad=$((bad + 1))
  elif $new_required && [[ "$status" != "A" ]]; then
    echo "NO NUEVO    $status  $file"
    echo "            la tarea lo marca «(nuevo)» pero ya existía. Deshazlo: git checkout $mb -- '$file'."
    bad=$((bad + 1))
  fi
done <<<"$changes"

if (( bad )); then
  echo "ALCANCE: FALLO · $bad de $total ficheros fuera del alcance de la tarea (base $base)"
  exit 1
fi
echo "ALCANCE: OK · $total ficheros dentro de las rutas permitidas (base $base)"
exit 0
