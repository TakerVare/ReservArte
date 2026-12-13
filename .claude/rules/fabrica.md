---
paths:
  - ".claude/agente/**"
  - ".claude/contexto/fabrica-local.md"
  - ".claude/contexto/plantillas/tarea-atomica.md"
  - ".claude/scripts/**"
  - "scripts/**"
---

# Fábrica local: reglas de operación (H-56, 2026-12-13)

Un orquestador en `~/ia-local` ejecuta tareas atómicas de ClickUp sin interacción: el modelo local
(`qwen3-coder:30b`) o Claude. Plan, fases y arquitectura en `.claude/contexto/fabrica-local.md`;
formato de tarea en `.claude/contexto/plantillas/tarea-atomica.md`.

- **Cola:** tareas con `agente-listo` cuyas dependencias estén cerradas, una a la vez. El ejecutor
  lo dice su etiqueta (`ejecutor-local`, `ejecutor-claude`); `humano` y las de decisión nunca
  entran. Al cogerla: `agente-en-curso` y el estado del flujo; si falla, `agente-fallido` y un
  comentario con la salida de la verificación.
- **Aislamiento:** el agente trabaja en un contenedor sin secretos ni internet, con dependencias
  restauradas por el host y un PostgreSQL desechable en la red interna. Ramas `agente/{id}-{desc}`;
  el push y el PR los hace el host. Un paquete nuevo hace fallar la tarea (no hay red): se escala.
- **PR del agente:** siguen los pasos 2 a 5 del flujo. El host repite la verificación en limpio y
  comprueba las rutas permitidas de la tarea; después revisa Claude.
- **Fusión automática a `develop`** (nunca a `main`), solo si se cumple todo: CI en verde, rutas
  permitidas respetadas, revisión de Claude aprobada, diff ≤ 400 líneas y ≤ 8 ficheros sin contar
  tests, y nada de: migraciones o `data/schema/`, autenticación, autorización o tokens, pagos,
  `.github/`, `CLAUDE.md`, `.claude/rules/`, `.claude/agente/`, paquetes nuevos o con versión cambiada, ni etiqueta
  `fusion-manual`. Si falta algo, el PR espera a Guillermo. Tras fusionar, el cierre (pasos 6 y 7)
  lo hace el orquestador.
- **Decisiones:** las `decision-tecnica` llevan la recomendación de Claude en un comentario y, a los
  3 días sin respuesta, se aplica y se registra en `decisiones.md`. Las `decision-producto` esperan
  siempre a Guillermo.
- **Escalado:** si el modelo local falla, la tarea pasa a Claude, con un tope de tareas por noche
  fijado en el orquestador. Si Claude también falla, queda `agente-fallido` para Guillermo.
- **Atomizador:** Claude atomiza sin interacción las tareas grandes de la Fase 5 en adelante con la
  plantilla, y marca `agente-listo` solo las que tengan definición de hecho ejecutable.
- **Contexto mínimo:** el agente lee `.claude/agente/AGENTE.md` (F1), no `CLAUDE.md` entero.
- **Etiquetas:** `node .claude/scripts/clickup.mjs tags` las lista con su significado; `tags --create`
  crea las que falten en un espacio nuevo.

Cambiar estas reglas es cambiar H-56: por PR y con el OK de Guillermo, igual que `CLAUDE.md`.
