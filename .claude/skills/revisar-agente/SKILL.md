---
name: revisar-agente
description: "Revisión de la mañana de la fábrica local de ReservArte (H-56). Lee el resumen y los logs de la cola nocturna, lista los PR que abrió el agente con su CI, revisión y fusión, analiza las tareas fallidas y propone qué hacer con cada una, señala lo que espera a Guillermo y deja la noche anotada en estado.md. Úsala cuando Guillermo pregunte qué hizo la fábrica, cómo fue la noche, qué PR hay del agente o qué ha fallado, o pida revisar la cola, aunque no diga «revisar-agente». Solo en el equipo Ubuntu, que es donde corre la fábrica."
---

# /revisar-agente — la noche de la fábrica

La cola corre cada día a la 01:00 (`agente-cola --perfil-noche --salud`, cron `# AgenteCola`) en
el Ubuntu. Esta skill convierte sus logs en un parte breve y en decisiones. **No fusiona, no relanza
y no cambia etiquetas de ClickUp sin el OK de Guillermo**, salvo lo que ya permite `CLAUDE.md`
(estados del flujo, comentarios y subtareas de deuda en backlog).

## 1. ¿Hubo noche?

```bash
L=~/ia-local/agente/logs
head -3 $L/cola-ultima.md          # fecha y estado de la última cola
crontab -l | grep '# AgenteCola'   # el cron sigue instalado
```

- Si la fecha de `cola-ultima.md` no es la de esta madrugada, la noche no corrió: mira el final de
  `$L/cola-cron.log` (equipo suspendido, cerrojo de otra cola, la GPU no responde) y dilo antes de
  nada más.
- Si la noche ya se revisó (aparece en `estado.md`), dilo y repasa solo lo que haya cambiado desde
  entonces.

## 2. Resumen de la cola

1. `cola-ultima.md`: tabla de tareas (resultado, ejecutor, PR) y salud de `develop`.
2. `cola-cron.log`, el tramo de esta noche (desde la última línea `Perfil 'noche' activo`):
   - comprobación de GPU (si el modelo no cargó al 100 % en GPU, la cola no arrancó);
   - por tarea: intentos, qué paso de `verify.sh` falló en cada uno, escalado a Claude;
   - tareas saltadas («ya van N de N» de Claude, bloque fallido, dependencias abiertas);
   - salud de `develop` (`SALUD: OK` o el paso que falla).
3. Si la salud de `develop` falla, es lo primero del parte: algo fusionado rompe `develop`.
   Localiza el commit (`git log` de la noche) y propón revertirlo o arreglarlo.

## 3. PR de la noche

```bash
gh pr list --state all --search "head:agente/ created:>=$(date +%F)" \
  --json number,title,headRefName,state,mergedAt,statusCheckRollup,labels
```

La cola empieza a la 01:00: los PR de la noche son los creados hoy. Para cada PR: tarea, estado (fusionado solo / abierto / cerrado), CI y veredicto de la revisión de
Claude (está en el cuerpo del PR, «Revisión de Claude»). Para los que esperan a Guillermo:
- di **por qué** esperan (`fusion-manual`, revisión CAMBIOS, zona sensible, tamaño, `.github/`…);
- si la revisión es CAMBIOS, **contrasta cada punto con el código**: separa los fallos reales de los
  falsos positivos y recomienda fusionar, corregir en la rama o cerrar y relanzar;
- un fallo real que se fusiona sin arreglar pasa a una subtarea de deuda en backlog, con la
  dependencia en la tarea que lo expondría (precedente: `1an3cktg7t5`, 15-dic).

En los fusionados solos, comprueba que la tarea quedó en `shipped`/`done` en ClickUp.

## 4. Tareas fallidas

```bash
node .claude/scripts/clickup.mjs tasks --tag agente-fallido
ls -t ~/ia-local/agente/logs/tarea-<id>-*.log | head -1
ls ~/ia-local/trabajo/<id>/salida/   # scope-N.log, verify-N.log, informe.md del agente
```

Clasifica cada fallo y propón una acción:

| Causa | Señal | Propuesta |
|---|---|---|
| La fábrica, no el agente | El agente hizo lo pedido y falla una comprobación (alcance mal leído, un paso de `verify.sh` que falla también en `develop`) | Arreglar la fábrica por PR y devolver la tarea a la cola |
| Descripción | Rutas permitidas que faltan, «Leer antes» incompleto, verificación que no corresponde | Corregir la descripción y devolverla a la cola |
| Tarea grande | Varios intentos que tocan muchas capas o se quedan sin turnos | Reatomizar (con el OK de Guillermo) |
| Límite del modelo local | Falla siempre el mismo paso (p. ej. `backend-format`) o no usa las herramientas | Cambiar a `ejecutor-claude` (con OK) o esperar al escalado |
| Paquete nuevo | El agente pide red o un paquete | Pasarla a «en sesión» (`humano`) |

Devolver una tarea a la cola es quitar `agente-fallido` y ponerla en `backlog`: pide el OK si
cambia la descripción o el ejecutor; si solo se arregló la fábrica, basta con decirlo.

## 5. Lo que espera a Guillermo

- PR abiertos de la noche y su recomendación (sección 3).
- Decisiones: `node .claude/scripts/clickup.mjs tasks --tag decision-producto` (nunca se aplican
  solas) y `decision-tecnica` que cumplan 3 días sin respuesta (se aplican y se registran en
  `decisiones.md`).
- Bloques parados porque una tarea falló y frenó a las demás («Bloque … fallido» en el log).
- Qué cogerá la cola la próxima noche: `bash ~/ia-local/agente/tarea/agente-cola.sh --simular`.

## 6. Anota y cierra

- `metricas.csv` (`~/ia-local/agente/metricas.csv`) solo se lee: tasa de éxito de la noche, local
  frente a Claude, minutos por tarea. No se edita.
- `estado.md` (en `develop`, o en la rama en curso si la hay): una línea «Noche del DD-mmm: N
  tareas, X fusionadas, Y PR esperando, Z fallidas (causa)», más lo que espera a Guillermo. Commit
  `chore(contexto): night review <fecha>` y push.
- Parte a Guillermo con el formato de `gestion.md` §12: primero lo que falla o le espera, luego lo
  que salió bien, y una pregunta final por cada acción que necesite su OK.
