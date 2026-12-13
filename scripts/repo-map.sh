#!/usr/bin/env bash
# Mapa del repositorio en Markdown, determinista y sin dependencias (bash, awk, git): dónde está
# cada cosa, para que el agente de la fábrica local (H-56) llegue al fichero sin leer el árbol.
#
# Uso: scripts/repo-map.sh [-o <fichero>]
#   Backend   por proyecto y carpeta: tipos de C# con sus miembros públicos (métodos con los tipos
#             de sus parámetros, propiedades por nombre, valores de enum). Tests: solo las clases.
#   SPA       rutas del router, páginas, componentes por carpeta y exportaciones de features,
#             stores, lib, composables, config e i18n. Tests: specs de E2E y unitarios por carpeta.
# Lo que se busca después va con rg: el mapa dice dónde, no cómo.
# Salida: 0; 2 si el uso es incorrecto.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out=""
case "${1:-}" in
  "") ;;
  -o) [[ -n "${2:-}" ]] || { echo "repo-map: falta el fichero de -o" >&2; exit 2; }; out="$2" ;;
  -h|--help) awk 'NR>1 && !/^#/{exit} NR>1{sub(/^# ?/,""); print}' "${BASH_SOURCE[0]}"; exit 0 ;;
  *) echo "repo-map: opción desconocida «$1»" >&2; exit 2 ;;
esac

cd "$ROOT"

# Solo ficheros versionados o nuevos sin ignorar: nada de bin/, obj/, node_modules/ ni dist/.
files() { git ls-files --cached --others --exclude-standard -- "$@" | LC_ALL=C sort; }

# Tipos y miembros públicos de un fichero C#. Con «types» solo los tipos (tests).
CS_AWK='
function trim(s) { gsub(/^[ \t]+|[ \t]+$/, "", s); return s }
# Tipos de los parámetros, sin nombres ni valores por defecto; corta en comas de nivel superior.
function paramtypes(p,   out, depth, i, c, cur, n, parts, k, t) {
  if (p ~ /^[ \t]*$/) return ""
  depth = 0; cur = ""; n = 0
  for (i = 1; i <= length(p); i++) {
    c = substr(p, i, 1)
    if (c == "<" || c == "(" || c == "[") depth++
    if (c == ">" || c == ")" || c == "]") depth--
    if (c == "," && depth == 0) { parts[++n] = cur; cur = "" } else cur = cur c
  }
  parts[++n] = cur
  out = ""
  for (k = 1; k <= n; k++) {
    t = trim(parts[k]); sub(/[ \t]*=.*$/, "", t)
    gsub(/^(this|params|ref|out|in)[ \t]+/, "", t)
    gsub(/\[[^]]*\][ \t]*/, "", t)
    if (t ~ /[ \t]/) sub(/[ \t]+[A-Za-z_@][A-Za-z0-9_]*$/, "", t)
    if (t == "CancellationToken") t = "ct"
    out = out (out == "" ? "" : ", ") t
  }
  return out
}
function flush() {
  if (tname == "") return
  line = "- `" tkind " " tname "`" tbase
  if (members != "") line = line ": " members
  print line
  tname = ""; members = ""
}
function add(m) { if (index(" " seen " ", " " m " ") == 0) { members = members (members == "" ? "" : ", ") m; seen = seen " " m } }
BEGIN { tname = ""; members = ""; inenum = 0 }
{
  l = $0
  sub(/\/\/.*$/, "", l)
  # Firma partida en varias líneas: se juntan hasta cerrar el paréntesis.
  if (pending) {
    buf = buf " " trim(l)
    if (l ~ /\)/) { sub(/\).*$/, "", buf); add(pname "(" paramtypes(buf) ")"); pending = 0 }
    next
  }
  if (l ~ /^[ \t]*(\*|\/\*|\[)/ || l ~ /^[ \t]*$/) next
  if (match(l, /(^|[ \t])(class|record struct|record|interface|enum|struct)[ \t]+[A-Za-z_][A-Za-z0-9_]*(<[^>]*>)?/) && l !~ /^[ \t]*(return|var|new)[ \t]/ && l !~ /[=(][^=]*(class|record|interface|enum|struct)[ \t]/) {
    if (l !~ /(public|internal)[ \t]/ && l ~ /(private|protected)[ \t]/) { skip = 1; next }
    skip = 0
    flush()
    decl = substr(l, RSTART, RLENGTH); decl = trim(decl)
    tkind = decl; sub(/[ \t]+[A-Za-z_].*$/, "", tkind)
    if (decl ~ /^record struct/) tkind = "record struct"
    tname = decl; sub(/^(record struct|class|record|interface|enum|struct)[ \t]+/, "", tname)
    tbase = ""
    rest = substr(l, RSTART + RLENGTH)
    if (tkind ~ /^record/ && rest ~ /^\(/) {
      ps = rest; sub(/^\(/, "", ps); sub(/\).*$/, "", ps)
      if (rest !~ /\)/) ps = ps " …"
      tname = tname "(" ps ")"; sub(/^\([^)]*\)?/, "", rest)
    }
    if (rest ~ /^[ \t]*:/) { b = rest; sub(/^[ \t]*:[ \t]*/, "", b); sub(/[ \t]*(\{|where).*$/, "", b); if (b != "") tbase = " : " b }
    isinterface = (tkind == "interface"); inenum = (tkind == "enum"); seen = ""
    next
  }
  if (mode == "types" || tname == "" || skip) next
  if (inenum) {
    if (l ~ /\}/) { inenum = 0; next }
    v = trim(l); sub(/[ \t]*=.*$/, "", v); sub(/,$/, "", v)
    if (v ~ /^[A-Za-z_][A-Za-z0-9_]*$/) add(v)
    next
  }
  m = trim(l)
  if (isinterface) {
    if (m !~ /^(public[ \t]+)?[A-Za-z_<]/ || m ~ /^(get|set|init|return|\{|\})/) next
  } else {
    if (m !~ /^public[ \t]/) next
  }
  sub(/^public[ \t]+/, "", m)
  gsub(/(static|virtual|override|abstract|async|sealed|readonly|required|new|partial|extern|unsafe|const|event)[ \t]+/, "", m)
  if (m ~ /^(class|record|interface|enum|struct)[ \t]/) next
  if (match(m, /[A-Za-z_][A-Za-z0-9_]*(<[^>(]*>)?[ \t]*\(/) && m !~ /^[^(]*=[^>]/) {
    name = substr(m, RSTART, RLENGTH); sub(/[ \t]*\($/, "", name)
    if (name == tname) name = "ctor"
    ps = substr(m, RSTART + RLENGTH)
    closed = (ps ~ /\)/)
    if (closed) { sub(/\).*$/, "", ps); add(name "(" paramtypes(ps) ")") }
    else { pending = 1; pname = name; buf = ps }
  } else if (match(m, /[A-Za-z_][A-Za-z0-9_]*[ \t]*(\{|=>|=|;)/)) {
    name = substr(m, RSTART, RLENGTH); sub(/[ \t]*(\{|=>|=|;)$/, "", name)
    add(name)
  }
}
END { flush() }
'

cs_section() { # <título> <carpeta> [types]
  local title="$1" dir="$2" mode="${3:-full}" last="" f rel folder body
  echo "### $title"
  echo
  while IFS= read -r f; do
    [[ "$f" == */Migrations/* ]] && continue
    rel="${f#"$dir"/}"
    folder="$(dirname "$rel")"
    body="$(awk -v mode="$mode" "$CS_AWK" "$f")"
    [[ -z "$body" ]] && continue
    if [[ "$folder" != "$last" ]]; then
      [[ -n "$last" ]] && echo
      echo "**$dir/$folder/**"
      last="$folder"
    fi
    echo "$(basename "$f"): ${body#- }" | sed '2,$s/^/  /'
  done < <(files "$dir/*.cs")
  echo
}

# Exportaciones con nombre de un fichero TS.
ts_exports() {
  awk '
    /^export (default )?(async )?(function|const|let|class|interface|type|enum)[ \t]/ && !/^export type \{/ {
      l = $0; sub(/^export (default )?(async )?/, "", l)
      kind = l; sub(/[ \t].*$/, "", kind)
      sub(/^(function|const|let|class|interface|type|enum)[ \t]+/, "", l)
      match(l, /^[A-Za-z_$][A-Za-z0-9_$]*/); n = substr(l, RSTART, RLENGTH)
      if (kind == "function") n = n "()"
      if (kind == "type" || kind == "interface") n = "type " n
      out = out (out == "" ? "" : ", ") n
    }
    /^export (type )?\{/ { l = $0; t = (l ~ /^export type/) ? "type " : ""; sub(/^export (type )?\{[ \t]*/, "", l); if (l !~ /\}/) l = l " …"; sub(/[ \t]*\}.*$/, "", l); if (l != "") out = out (out == "" ? "" : ", ") t l }
    END { print out }' "$1"
}

ts_section() { # <título> <carpeta>
  local title="$1" dir="$2" f exp
  [[ -d "$dir" ]] || return 0
  echo "### $title"
  echo
  while IFS= read -r f; do
    [[ "$f" == *__tests__* || "$f" == *.d.ts || "$f" == *.spec.ts || "$f" == *.test.ts ]] && continue
    case "$f" in
      *.ts) exp="$(ts_exports "$f")"; echo "- ${f#reservarte-web/src/}${exp:+: $exp}" ;;
      *.vue) echo "- ${f#reservarte-web/src/}" ;;
    esac
  done < <(files "$dir/*.ts" "$dir/*.vue")
  echo
}

routes() {
  awk '
    function emit() { if (p != "") { line = "- `" p "`"; if (c != "") line = line " → " c; else if (r != "") line = line " → redirect " r; if (n != "") line = line " (" n ")"; print line } p = ""; c = ""; n = ""; r = "" }
    /path:[ \t]*["\x27]/ { emit(); s = $0; sub(/.*path:[ \t]*["\x27]/, "", s); sub(/["\x27].*/, "", s); p = s }
    /name:[ \t]*["\x27]/ && !/redirect:/ && n == "" && p != "" { s = $0; sub(/.*name:[ \t]*["\x27]/, "", s); sub(/["\x27].*/, "", s); n = s }
    /component:[ \t]*[A-Za-z]/ && p != "" { s = $0; sub(/.*component:[ \t]*/, "", s); sub(/[ \t,}].*/, "", s); c = s }
    /redirect:/ && p != "" { s = $0; sub(/.*redirect:[ \t]*/, "", s); sub(/[ \t]*},?[ \t]*$/, "", s); r = s }
    END { emit() }' reservarte-web/src/router/index.ts
}

folders_of() { # componentes .vue agrupados por carpeta
  local dir="$1" d list
  while IFS= read -r d; do
    list="$(files "$d/*.vue" | awk -F/ -v depth="$(awk -F/ '{print NF}' <<<"$d")" 'NF == depth + 1 { sub(/\.vue$/, "", $NF); printf "%s%s", (n++ ? ", " : ""), $NF }')"
    [[ -n "$list" ]] && echo "- ${d#reservarte-web/src/}/: $list"
  done < <(files "$dir/*.vue" | xargs -r -n1 dirname | LC_ALL=C sort -u)
}

render() {
  echo "# Mapa del repositorio ReservArte"
  echo
  echo "Generado por \`scripts/repo-map.sh\` desde \`$(git rev-parse --abbrev-ref HEAD)\` ($(git rev-parse --short HEAD)). Determinista: se regenera, no se edita."
  echo "Formato: \`Fichero: tipo Nombre : bases: miembros públicos\`. \`ct\` = CancellationToken. Para el detalle, \`rg\`."
  echo
  echo "## Backend (.NET 10)"
  echo
  cs_section "Domain (entidades, enums, interfaces del dominio)" ReservArte-Domain
  cs_section "Application (servicios de aplicación, DTOs, validadores, interfaces)" ReservArte-Application
  cs_section "Infrastructure (EF Core, repositorios, servicios, jobs)" ReservArte-Infrastructure
  cs_section "API (controladores, middleware, extensiones)" ReservArte-API
  cs_section "Shared (envelope, errores, constantes)" ReservArte-Shared
  echo "### Migraciones"
  echo
  files "ReservArte-Infrastructure/**/Migrations/*.cs" | grep -v -e Designer.cs -e ModelSnapshot.cs | sed 's|.*/||; s|\.cs$||; s|^|- |'
  echo
  cs_section "Tests unitarios (solo clases)" tests/ReservArte.UnitTests types
  cs_section "Tests de integración (solo clases)" tests/ReservArte.IntegrationTests types
  echo "## SPA (reservarte-web, Vue 3)"
  echo
  echo "### Rutas (src/router/index.ts)"
  echo
  routes
  echo
  echo "### Páginas"
  echo
  folders_of reservarte-web/src/pages
  echo
  echo "### Componentes"
  echo
  folders_of reservarte-web/src/components
  echo
  ts_section "Features (lógica por módulo)" reservarte-web/src/features
  ts_section "Stores (Pinia)" reservarte-web/src/stores
  ts_section "Composables" reservarte-web/src/composables
  ts_section "lib (API, utilidades)" reservarte-web/src/lib
  ts_section "Config" reservarte-web/src/config
  ts_section "i18n" reservarte-web/src/i18n
  echo "### Tests de la SPA"
  echo
  echo "- E2E (Playwright, reservarte-web/e2e/): $(files 'reservarte-web/e2e/*.spec.ts' | sed 's|.*/||' | paste -sd, - | sed 's/,/, /g')"
  echo "- Unitarios (Vitest), por carpeta: $(files 'reservarte-web/src/*__tests__/*' | xargs -r -n1 dirname | sed 's|reservarte-web/src/||; s|/__tests__||' | LC_ALL=C sort | uniq -c | awk '{printf "%s%s (%s)", (n++ ? ", " : ""), $2, $1}')"
  echo
  echo "## Otros"
  echo
  echo "- Datos: \`data/schema/create_ReservArteDB.sql\` (se regenera con cada migración), \`data/demo/\`."
  echo "- Verificación: \`scripts/verify.sh\`; alcance: \`scripts/scope-check.sh\`."
  echo "- Documentación funcional: \`Documentation/\` (no se edita a mano)."
}

if [[ -n "$out" ]]; then
  render >"$out"
else
  render
fi
