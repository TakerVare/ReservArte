# ADR-043: Comprobación de licencias de las dependencias

**Fecha:** 2026-12-14

**Estado:** aceptada

## Contexto

`CLAUDE.md` exige revisar la licencia de cada dependencia para uso comercial, pero la comprobación era manual. La fábrica local puede añadir código sin supervisión directa, así que la revisión tiene que ser mecánica y ejecutarse antes del merge.

## Decisión

Comprobar las licencias con un script propio, sin dependencias ni acceso a red, contra una lista permitida versionada en el repositorio (H-57). `scripts/check-licenses.mjs` lee npm desde `package-lock.json` y NuGet desde la caché local, y se ejecuta en `scripts/verify.sh` y en los dos CI.

La política es:

- En producción solo se admiten licencias permisivas.
- MPL-2.0 y CC-BY-4.0 solo se admiten en dependencias de desarrollo que no se distribuyen con la aplicación.
- Cualquier otra licencia exige una excepción por `paquete@versión` con motivo; al cambiar la versión, la excepción deja de valer y la dependencia se revisa de nuevo.

La lista permitida y las excepciones viven en `scripts/licenses-allowed.json`.

## Alternativas descartadas

- **`license-checker`:** añade una dependencia nueva y su mantenimiento no da garantías suficientes.
- **Revisión manual:** no escala cuando un agente puede proponer cambios de dependencias de forma autónoma.

## Consecuencias

Un paquete nuevo con licencia desconocida o no permitida rompe la verificación y el CI. Subir la versión de un paquete con excepción obliga a revisar su licencia otra vez. Las excepciones quedan trazadas con su motivo en el repositorio.

## Tareas relacionadas

H-57. Tarea `1an3cktfy37`.
