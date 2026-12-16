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
o Claude. Plan, fases y arquitectura en `.claude/contexto/fabrica-local.md`; formato de tarea en
`.claude/contexto/plantillas/tarea-atomica.md`.

- **Flujo de cuatro fases (H-69, F5a, 2026-12-15):**
  1. **Claude escribe los tests de aceptación** en la descripción de la tarea (sección «Tests de
     aceptación (no se modifican)») y los valida antes con una implementación de referencia y
     mutaciones.
  2. **Qwen3.8 implementa** (`IA_MODELO_LOCAL`). El host crea esos tests en el clon antes de
     empezar y los monta **en solo lectura** en cada contenedor del agente; si aun así cambian, los
     restaura y el PR no se fusiona solo.
  3. **Qwen3.6 coding revisa y corrige** (`IA_MODELO_REVISOR`); si sus correcciones no pasan la
     verificación, se queda la implementación.
  4. **Revisión final de Claude** con **Opus** (`IA_MODELO_REVISION`), con un tope diario
     (`IA_REVISION_MAX_DIA`, 12). Pasado el tope, o si Opus no responde, revisa **Sonnet**. Cada
     revisión queda en `~/ia-local/agente/logs/cuota-claude.tsv`. Si pide cambios, Qwen3.6 hace un
     segundo intento con esa revisión y se vuelve a revisar.
     **Exigente desde el 16-dic (ia-local#17):** el revisor lee cada fichero de código entero y a
     quién lo llama, repasa la lista de seguridad (entrada del usuario en URL, rutas o SQL;
     aislamiento entre centros; roles; secretos) y cita `ruta:línea`. Un APROBADO sin citas de cada
     fichero de código se repite una vez; si siguen faltando, queda `SIN_EVIDENCIA` y no se fusiona
     solo. Opus se reserva para los PR que la fábrica puede fusionar sola; los que esperan a Guillermo
     por otros motivos los revisa Sonnet.
- **Continua, 24 h (F5b, 2026-12-16):** sin cron ni ciclos de día y noche. El servicio de usuario
  `agente-fabrica.service` encadena vueltas de la cola con el perfil único de Ollama (128k × 1), un
  tope diario de tareas con Claude como ejecutor (`IA_MAX_CLAUDE_DIA`, 4) y, cada día, la salud de
  `develop` y el resumen del día anterior (`agente/logs/resumen-ultimo.md`). Pausa:
  `touch ~/ia-local/agente/PAUSA`. `/revisar-agente` revisa el periodo desde la última revisión.
- **Cerrojo de máquina:** una tarea de la fábrica o una validación pesada a la vez en el Ubuntu
  (`~/ia-local/agente/maquina.lock`). Las validaciones de Claude fuera de la fábrica pasan por
  `agente/tarea/con-maquina.sh`; quien llega después espera, nadie abandona.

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
