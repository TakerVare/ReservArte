# Prompt para la IA de documentación — fábrica de software local (2026-12-13)

> Preparado por Claude Code en F0 de la fábrica local (`1an3cktfy0n`). Guillermo lo pega entero en
> un chat nuevo de la IA de documentación. Copia solo lo que va entre las dos líneas `~~~`.

~~~text
# ADR de la fábrica de software local (H-56)

## 0. Antes de cambiar nada
Fuentes que puedes LEER (no editar): .claude/contexto/decisiones.md (texto exacto de H-54, H-55 y
H-56), .claude/contexto/fabrica-local.md (plan completo), .claude/rules/fabrica.md (reglas de
operación) y CLAUDE.md (sección «Fábrica local»). Si este prompt contradice esas fuentes, mandan
ellas: repórtalo sin corregirlo.

## 1. Qué se ha decidido (contexto; no lo copies como registro de estado)
El 13-dic Guillermo decidió montar una fábrica de software local siguiendo el patrón «harness
engineering»: un orquestador en el equipo Ubuntu (2 × RTX 5060 Ti) ejecuta sin interacción tareas
atómicas de ClickUp con el modelo local qwen3-coder:30b (Ollama) o con Claude, y abre los PR.
- Cola: ClickUp, tareas con la etiqueta agente-listo y sus dependencias cerradas, una a la vez.
- Aislamiento: el agente trabaja en un contenedor sin secretos ni internet; el host restaura
  dependencias, hace el push y abre el PR.
- Verificación en cuatro capas: el agente, una repetición en limpio en el host con comprobación de
  rutas permitidas, revisión de Claude y el CI de GitHub.
- Fusión automática solo a develop y solo con condiciones (CI en verde, diff acotado, sin
  migraciones, autenticación, pagos, paquetes ni ficheros de reglas); main sigue manual.
- Decisiones técnicas con opción por defecto a los 3 días; las de producto esperan siempre.
- Escalado automático del modelo local a Claude con tope por noche; atomizador automático.
- Índice semántico (Qdrant) desde el principio, reindexado tras cada tarea y antes de la siguiente.
- Open Executive (asistente ejecutivo de código abierto) queda fuera del bucle, como consulta bajo
  demanda.
- Orden: la fábrica entera (fases F0 a F4) antes de reanudar la Fase 5 del producto.
Además, en la 5.6 (recordatorios): H-54 (el enlace «Confirmar asistencia» registra
Appointment.AttendanceConfirmedAt y la agenda lo muestra) y H-55 (el token de los enlaces se
guarda solo como hash SHA-256).

## 2. Qué tienes que hacer
1. ADR nuevo con el siguiente número libre (el último es ADR-041): «Fábrica de software local con
   agentes», estado Aceptada, que recoja H-56: contexto, decisión, alternativas descartadas (la guía
   original: issues de GitHub como cola, todo dentro del contenedor con el token, Open Executive en
   el bucle) y consecuencias (cambia la fusión manual a develop; nuevos riesgos y sus controles).
   Enlázalo desde el índice de ADR.
2. Vol. 3 (planificación y gestión): una subsección breve sobre la metodología de la fábrica local
   (tareas atómicas con definición de hecho ejecutable, etiquetas de ClickUp y el papel de
   Guillermo), sin fechas de avance.
3. No documentes H-54 ni H-55 todavía: llegan con la 5.6.

## 3. Al terminar
Lista lo que has cambiado y cualquier advertencia (contradicciones o dudas).
~~~
