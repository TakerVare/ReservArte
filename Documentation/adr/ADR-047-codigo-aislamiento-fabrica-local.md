# ADR-047: Código y aislamiento de la fábrica local

**Fecha:** 2026-12-14

**Estado:** aceptada

## Contexto

ReservArte es un repositorio público y la fábrica local ejecuta código generado sin supervisión directa. [ADR-042](ADR-042-fabrica-software-local-agentes.md) decide la fábrica —cola en ClickUp, verificación en capas, fusión automática acotada— pero no dónde vive su código ni cómo se aísla el agente que escribe código.

## Decisión

- **Código:** el orquestador vive en un repo privado aparte (`TakerVare/ia-local`), no en ReservArte; los secretos quedan fuera del repo. Los cambios del orquestador entran por PR que fusiona el responsable.
- **Implementación:** el agente trabaja en un contenedor dentro de una red Docker interna, sin internet ni secretos, con un PostgreSQL desechable por tarea; el host restaura las dependencias antes de la ejecución.
- **Salida a internet:** el contenedor solo alcanza un proxy con lista blanca, cuyo único destino es el API de Anthropic.
- **Entrega:** el commit, el push y la apertura del PR los hace el host tras verificar en limpio y comprobar el alcance del diff; Claude revisa en solo lectura. La fusión automática solo ocurre a `develop` y solo cuando se cumplen las condiciones de `.claude/rules/fabrica.md`.

## Alternativas descartadas

- **El código dentro del repo público de ReservArte:** expondría la lógica del orquestador y mezclaría dos ciclos de vida distintos.
- **Solo git local, sin copia fuera del equipo ni revisión:** una avería del equipo perdería el orquestador y no habría revisión independiente de sus cambios.
- **Tokens de GitHub dentro del contenedor del agente:** era lo que proponía la guía de origen; daría al agente credenciales de escritura aunque el código sea inspeccionado después.

## Consecuencias

- Un paquete nuevo hace fallar la tarea, porque el contenedor no tiene red para restaurarlo, y la ejecución se escala.
- El contenedor monta el clon y la caché de NuGet en la misma ruta que en el host, porque `project.assets.json` guarda rutas absolutas.
- Cuando Claude es el ejecutor, su credencial entra en el contenedor, pero la única salida posible es hacia Anthropic.

## Tareas relacionadas

H-58. Tareas `1an3cktg06u`, `1an3cktg06v` y `1an3cktg06w`.
