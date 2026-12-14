#!/usr/bin/env bash
# Comprueba que data/schema/create_ReservArteDB.sql está al día con las migraciones de EF Core
# (CLAUDE.md, «Datos»; fábrica local F1c, RA-1an3cktfy37). Regenera el script en un fichero
# temporal y lo compara con el del repo: no toca el árbol de trabajo.
#
# Uso: scripts/check-schema.sh [Debug|Release]   (la build ya hecha; por defecto, Release)
# Requisitos: la solución compilada en esa configuración y dotnet-ef 10.0.x.
# Salida: 0 si coincide; 1 si hay diferencias o falla la generación.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CONFIG="${1:-Release}"
REPO_FILE="$ROOT/data/schema/create_ReservArteDB.sql"
GENERATED="$(mktemp)"
trap 'rm -f "$GENERATED"' EXIT

if ! output="$(SCHEMA_OUT="$GENERATED" EF_CONFIGURATION="$CONFIG" bash "$ROOT/data/schema/regenerate-create.sh" 2>&1)"; then
  echo "check-schema: no se pudo generar el script (¿falta la build $CONFIG o dotnet-ef 10.0.x?):" >&2
  echo "$output" | tail -n 20 >&2
  exit 1
fi

if diff -q "$REPO_FILE" "$GENERATED" >/dev/null; then
  echo "check-schema: create_ReservArteDB.sql al día con las migraciones."
  exit 0
fi

echo "check-schema: data/schema/create_ReservArteDB.sql NO coincide con las migraciones."
echo "Arreglo: tras compilar, ejecuta «bash data/schema/regenerate-create.sh» y añade el fichero"
echo "regenerado al mismo commit que la migración. Diferencias (repo → generado), primeras 40 líneas:"
diff -u "$REPO_FILE" "$GENERATED" | head -n 40
exit 1
