# ADR-042: Fábrica de software local con agentes

**Fecha:** 2026-12-13

**Estado:** aceptada

## Contexto

ReservArte se desarrolla en solitario, con una capacidad de 25 horas semanales y con Claude Code como apoyo de desarrollo y coordinación. El equipo Ubuntu dispone de dos RTX 5060 Ti y de un entorno local de IA ya preparado con Ollama, Qdrant y Open Executive.

La guía genérica de «harness engineering» planteaba ejecutar agentes de programación sobre una cola de issues de GitHub, con tokens dentro del contenedor y con Open Executive dentro del bucle. Ese planteamiento no encajaba con ReservArte: ClickUp es la fuente de verdad del trabajo, el repositorio es público y las decisiones de producto corresponden a Guillermo.

## Decisión

Adoptar una fábrica de software local (H-56) con estas reglas:

- La cola de trabajo es ClickUp. Solo entran tareas atómicas con la etiqueta `agente-listo`, con sus dependencias cerradas y con una definición de hecho ejecutable. Se ejecuta una tarea cada vez.
- El agente implementa en un contenedor desechable del equipo Ubuntu, sin secretos ni acceso a internet. El host restaura las dependencias, comprueba el resultado, hace el push y abre el pull request.
- La verificación tiene cuatro capas: la del propio agente, una repetición en limpio en el host con comprobación de rutas permitidas, la revisión de Claude y el CI de GitHub.
- El modelo local `qwen3-coder:30b` ejecuta las tareas que encajen en ese formato; si falla, la tarea escala a Claude con un tope de tareas por noche. El atomizador automático forma parte de la fábrica desde el principio.
- La fusión automática se limita a `develop` y a pull requests acotados: CI en verde, rutas permitidas respetadas, revisión de Claude aprobada y diff pequeño. Quedan excluidos los cambios con migraciones, autenticación, autorización, tokens, pagos, paquetes nuevos o versiones cambiadas, ficheros de reglas y cualquier trabajo marcado como `fusion-manual`. `main` sigue siendo manual.
- Las decisiones técnicas con opción recomendada se aplican si no hay respuesta en tres días; las decisiones de producto esperan siempre a Guillermo.
- El índice semántico en Qdrant existe desde el principio y se reindexa al terminar cada tarea y antes de empezar la siguiente.
- Open Executive queda fuera del bucle del agente y se usa solo como consulta bajo demanda.
- La implantación completa de la fábrica (fases F0 a F4) va antes de reanudar la Fase 5 del producto.

## Alternativas descartadas

- **Issues de GitHub como cola**, como proponía la guía original: duplicaría ClickUp, rompería la dependencia `waiting_on` y expondría la cola a instrucciones de terceros porque el repositorio es público.
- **Ejecutar todo dentro del contenedor con el token de GitHub**: una inyección de instrucciones podría leer el entorno, publicar código o exfiltrar credenciales. Por eso la implementación se aísla y las operaciones con credenciales se hacen en el host.
- **Open Executive dentro del bucle**: las decisiones de producto son de Guillermo, un ejecutivo automático añadiría una tercera fuente de estado y competiría por la GPU sin aportar la calidad necesaria.
- **Mantener la fusión manual de todos los pull requests**: seguiría consumiendo el cuello de botella principal incluso en cambios pequeños y ya acotados por máquina. Se descarta para `develop`, no para `main`.

## Consecuencias

La fusión manual deja de ser universal en `develop`: los pull requests del agente que cumplan todas las condiciones pueden fusionarse sin intervención, mientras que el resto esperan a Guillermo. `main` no cambia.

La capacidad de ejecución aumenta sin trasladar las decisiones de producto ni las revisiones sensibles al agente. A cambio, aparecen riesgos nuevos: código incorrecto que supere las comprobaciones, inyección de instrucciones en descripciones o comentarios, cambios fuera de alcance, dependencias no autorizadas, consumo de cupo de Claude y ocupación de GPU. Sus controles son el contenedor sin secretos ni internet, las rutas permitidas, los límites de diff, las exclusiones de fusión automática, la revisión de Claude, el CI, el tope por noche y la parada ante fallos.

## Tareas relacionadas

H-56. Fase F0 de la fábrica: `1an3cktfy0n`.
