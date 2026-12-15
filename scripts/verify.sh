#!/usr/bin/env bash
# Verificación única de ReservArte: ejecuta lo mismo que el CI (backend-ci.yml y
# frontend-ci.yml) con una línea por paso y un código de salida fiable.
# La usan la fábrica local (H-56), Claude y cualquiera antes de abrir un PR.
#
# Uso: scripts/verify.sh <backend|frontend|all|e2e> [--offline] [--all-browsers]
#   backend    restore, build Release con avisos como errores, unitarios, integración, formato y
#              script del esquema al día con las migraciones (necesita dotnet-ef 10.0.x) y licencias
#              de NuGet, y tests de los scripts de la fábrica (scope-check.sh)
#   frontend   npm ci, lint sin avisos, Vitest, build y licencias de npm
#   all        backend y frontend
#   e2e        Playwright (Chromium; --all-browsers para los tres). La mayoría de los specs
#              simulan la API; si la API no responde en :5555, se avisa y se sigue.
#   --offline  sin dotnet restore ni npm ci (dependencias ya restauradas: contenedor sin red)
#
# Integración: con RESERVARTE_TEST_PG (cadena de un PostgreSQL 18) usa ese servidor y una
# base temporal; sin ella, Testcontainers, que necesita Docker.
# Logs completos en .verify-logs/<paso>.log (VERIFY_LOG_DIR para cambiar la carpeta).
# Salida: 0 si todo pasa; 1 si falla algún paso; 2 si el uso es incorrecto.
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
LOG_DIR="${VERIFY_LOG_DIR:-$ROOT/.verify-logs}"
TAIL_LINES="${VERIFY_TAIL_LINES:-40}"

usage() { awk 'NR>1 && !/^#/{exit} NR>1{sub(/^# ?/,""); print}' "${BASH_SOURCE[0]}"; exit 2; }

target="${1:-}"; [[ -n "$target" ]] || usage; shift
offline=false; all_browsers=false
for arg in "$@"; do
  case "$arg" in
    --offline) offline=true ;;
    --all-browsers) all_browsers=true ;;
    -h|--help) usage ;;
    *) echo "verify: opción desconocida «$arg»" >&2; usage ;;
  esac
done
case "$target" in backend|frontend|all|e2e) ;; -h|--help) usage ;; *) echo "verify: objetivo desconocido «$target»" >&2; usage ;; esac

mkdir -p "$LOG_DIR"
failed=()
passed=0

export DOTNET_NOLOGO=true DOTNET_CLI_TELEMETRY_OPTOUT=true DOTNET_SKIP_FIRST_TIME_EXPERIENCE=true

# step <nombre> <directorio> <comando...>: ejecuta, resume y guarda el log.
step() {
  local name="$1" dir="$2"; shift 2
  local log="$LOG_DIR/$name.log" start end code note=""
  start=$(date +%s)
  # El job de bash (no el comando) informa del aborto: se silencia aquí y se trata abajo.
  { ( cd "$dir" && "$@" ) >"$log" 2>&1; } 2>/dev/null
  code=$?
  # 134 (SIGABRT) y 139 (SIGSEGV): el proceso murió, no falló la comprobación. El SDK de .NET
  # de Ubuntu aborta a veces con «Internal CLR error» en la primera build tras un rato
  # (1 de cada 6 en las pruebas del 13-dic). Se reintenta una vez y se dice.
  if (( code == 134 || code == 139 )); then
    cp "$log" "$log.caida"
    { ( cd "$dir" && "$@" ) >"$log" 2>&1; } 2>/dev/null
    code=$?
    note="  (reintentado: el proceso murió con señal; log en $name.log.caida)"
  fi
  end=$(date +%s)
  if (( code == 0 )); then
    printf 'OK     %-22s %4ss%s\n' "$name" "$((end - start))" "$note"
    passed=$((passed + 1))
  else
    printf 'FALLO  %-22s %4ss  (código %s)%s\n' "$name" "$((end - start))" "$code" "$note"
    echo "------ últimas $TAIL_LINES líneas de $log"
    tail -n "$TAIL_LINES" "$log" | sed 's/^/  | /'
    echo "------"
    failed+=("$name")
  fi
  return 0
}

# skip <nombre> <motivo>: un paso que no se puede ejecutar cuenta como fallo, nunca como éxito.
skip() {
  printf 'FALLO  %-22s        %s\n' "$1" "$2"
  failed+=("$1")
}

backend() {
  $offline || step backend-restore "$ROOT" dotnet restore ReservArte.sln
  step backend-build "$ROOT" dotnet build ReservArte.sln --no-restore -c Release \
    -p:TreatWarningsAsErrors=true "-p:WarningsNotAsErrors=NU1901%3BNU1902%3BNU1903%3BNU1904"
  if [[ " ${failed[*]} " == *" backend-build "* ]]; then
    skip backend-unit "sin ejecutar: la build falló"
    skip backend-integration "sin ejecutar: la build falló"
  else
    step backend-unit "$ROOT" dotnet test tests/ReservArte.UnitTests --no-build -c Release
    if [[ -n "${RESERVARTE_TEST_PG:-}" ]] || docker info >/dev/null 2>&1; then
      step backend-integration "$ROOT" dotnet test tests/ReservArte.IntegrationTests --no-build -c Release
    else
      skip backend-integration "ni RESERVARTE_TEST_PG ni Docker disponibles"
    fi
  fi
  step backend-format "$ROOT" dotnet format ReservArte.sln --verify-no-changes --no-restore
  if [[ " ${failed[*]} " == *" backend-build "* ]]; then
    skip backend-schema "sin ejecutar: la build falló"
  elif dotnet ef --version >/dev/null 2>&1; then
    step backend-schema "$ROOT" bash scripts/check-schema.sh Release
  else
    skip backend-schema "falta dotnet-ef (dotnet tool install -g dotnet-ef --version 10.0.16)"
  fi
  step backend-licenses "$ROOT" node scripts/check-licenses.mjs nuget
  step backend-scripts "$ROOT" bash scripts/tests/scope-check.test.sh
}

frontend() {
  local web="$ROOT/reservarte-web"
  $offline || step frontend-install "$web" npm ci --no-audit --no-fund
  step frontend-lint "$web" npm run lint -- --max-warnings 0
  step frontend-unit "$web" npm run test:unit
  step frontend-build "$web" npm run build
  step frontend-licenses "$ROOT" node scripts/check-licenses.mjs npm
}

e2e() {
  local web="$ROOT/reservarte-web" args=()
  $all_browsers || args=(--project=chromium)
  if ! curl -s -o /dev/null -m 3 http://localhost:5555/health 2>/dev/null &&
     ! curl -s -o /dev/null -m 3 http://localhost:5555/ 2>/dev/null; then
    echo "aviso: la API no responde en http://localhost:5555; los specs que no la simulan fallarán"
  fi
  step e2e "$web" npm run test:e2e -- --reporter=line "${args[@]}"
}

echo "verify $target$($offline && echo ' (offline)') · logs en $LOG_DIR"
case "$target" in
  backend) backend ;;
  frontend) frontend ;;
  all) backend; frontend ;;
  e2e) e2e ;;
esac

if (( ${#failed[@]} )); then
  echo "RESULTADO: FALLO · $passed pasos bien, ${#failed[@]} mal: ${failed[*]}"
  exit 1
fi
echo "RESULTADO: OK · $passed pasos"
exit 0
