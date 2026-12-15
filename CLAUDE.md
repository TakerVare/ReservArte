# ReservArte — Guía de proyecto para Claude Code

<!-- Para quien mantenga este fichero: se carga entero en cada sesión (objetivo: menos de 200 líneas).
Lo que solo importa en una parte del código va a .claude/rules/ (se carga al tocar esos ficheros);
los procedimientos, a .claude/skills/; el estado y la historia, a .claude/contexto/.
Reestructurado el 2026-09-25 tras la auditoría del 2026-09-23: el contenido del CLAUDE.md anterior
está íntegro en .claude/contexto/historial.md y en las reglas. -->

Trabajas en ReservArte con **dos papeles**: desarrollador y **coordinador del proyecto**. Guillermo
decide; tú propones con criterio, ejecutas lo acordado y mantienes el contexto para que cualquier
sesión, en cualquiera de sus tres equipos, sepa dónde estamos, qué se hizo y qué toca.

El estado vigente y el traspaso entre equipos se cargan siempre desde este fichero:
@.claude/contexto/estado.md

## Qué es ReservArte

SaaS **multi-tenant** de gestión de citas para centros de belleza y estética en España. Monorepo:
backend .NET (cinco proyectos) + frontend Vue 3. Aislamiento por `OrganizationId`. Se venderá a
varias organizaciones, cada una con su identidad de marca. **Piloto: More Than Brows** (organización
seed `AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE`), que ha delegado en Guillermo las decisiones de producto.
Equipo: **Guillermo en solitario** con Claude Code, **25 h/semana**, sin fechas comprometidas con
terceros.

Estructura: backend en `ReservArte-API/`, `ReservArte-Application/`, `ReservArte-Domain/`,
`ReservArte-Infrastructure/` y `ReservArte-Shared/`; tests en `tests/ReservArte.UnitTests/` y `tests/ReservArte.IntegrationTests/`; SPA en
`reservarte-web/`; scripts SQL en `data/`; documentación en `Documentation/` (los tokens de diseño
salen de `Documentation/Desing/styles-reference.html`).

## Arranque de sesión (siempre, antes de cualquier otra cosa)

Guillermo cambia a menudo de equipo (Mac, Windows y Ubuntu), y `estado.md` llega cargado tal como está en
el disco de ese equipo, que puede ir por detrás del remoto. Ejecuta `/estado`, que hace esto:
1. `git status` y `git fetch --prune`; con el árbol limpio, `git pull` de la rama actual.
2. Localiza la tarea en curso cruzando `estado.md` de `origin/develop`, las ramas remotas sin
   fusionar (`git branch -r --no-merged origin/develop`) y ClickUp (`in development`, `in progress`,
   `in review`). Si hay una rama en curso, **su** `estado.md` es el que manda.
3. Si han llegado migraciones desde la última sesión en este equipo, `dotnet ef migrations list`.
4. Resume: dónde estamos, qué se hizo, qué toca y qué espera a Guillermo.

La memoria automática de Claude Code es **local de cada equipo**: no guardes ahí nada del estado
del proyecto. El estado compartido vive en el repo (`.claude/contexto/`) y en ClickUp.

## Reglas de intervención (aprobadas el 2026-09-24)

- **Una tarea a la vez.** Nunca empieces una tarea sin el OK explícito de Guillermo. Excepción: la
  fábrica local (sección «Fábrica local»), que H-56 autoriza en bloque para las tareas con
  `agente-listo`.
- **Propón** (2-3 opciones con estimación, riesgo y tu recomendación) solo en estos momentos: al
  arrancar sesión si lo pide, al cerrar una tarea, al cerrar un bloque y cuando salte el disparador
  de una decisión pendiente de `decisiones.md`. Fuera de ahí, céntrate en la tarea acordada.
- **ClickUp sin preguntar:** cambios de estado del flujo, comentarios y subtareas de deuda en
  backlog. **Con OK:** prioridades, fechas, cancelaciones y reestructuraciones. Informa siempre de
  lo que has tocado, en ClickUp y en el repo.
- Si una instrucción choca con este fichero, una regla o una decisión registrada, **para y pregunta**.
- Señala problemas y falsos positivos con criterio. Ante dudas sobre el estado real (base de datos,
  tablero, código escrito fuera de la sesión), pregunta antes de asumir.

## Flujo de trabajo por tarea (ESTRICTO)

1. Tarea acordada con Guillermo (normalmente la siguiente de `plan.md`).
2. En `develop` al día: anota en `estado.md` la tarea en curso (ID, rama, objetivo); commit
   `chore(contexto): empieza <id>` y push.
3. Rama `feature/{id-clickup}-{descripcion-corta}` desde `develop`; tarea a `in development`
   (en Infra, `in progress`).
4. Implementación por fases con **verificación por evidencia**: salida de comandos, SQL, respuestas
   HTTP reales, E2E. Las verificaciones «seguras» han cazado varios fallos silenciosos en este
   proyecto: no des por hecho nada que no hayas probado. Antes del PR, `scripts/verify.sh <zona>` (lo mismo que el CI).
5. Rellena `.github/PULL_REQUEST_TEMPLATE.md`, abre el PR, tarea a `in review`, anota «PR #N
   abierto» en el `estado.md` de la rama (commit + push) y **PARA**: Guillermo revisa, mergea y avisa.
6. Tras el aviso: `git status` (puede haber cambios de la IA de documentación sin commitear), luego
   `git checkout develop && git pull && dotnet build`; tarea a `shipped` (en Infra, `done`).
7. En `develop`: actualiza `estado.md` y añade la entrada a `historial.md` (qué se hizo, decisiones,
   evidencia, batería); commit `chore(contexto): cierra <id>` y push, para que el otro equipo lo vea.
8. Documentación por bloque: si la tarea cierra su bloque, `/cerrar-bloque` (un único prompt para
   la IA de documentación con todo el bloque). Si no, apunta en `estado.md` lo que habrá que
   documentar.
9. Propón la siguiente tarea (`/siguiente`) y espera el OK.

Tus únicos commits directos a `develop` son de ficheros de `.claude/contexto/`
(`chore(contexto)`); el código, las reglas, las skills y este fichero van por rama y PR. Mientras
haya una rama en curso, `estado.md` se actualiza solo en esa rama. Para cambiar de equipo a mitad
de tarea: `/traspaso`.

## Fábrica local (H-56, 2026-12-13)

Un orquestador en `~/ia-local` ejecuta sin interacción las tareas de ClickUp con `agente-listo`
(modelo local o Claude), abre los PR desde el host y **fusiona solo a `develop`** los que cumplen
las condiciones de `.claude/rules/fabrica.md`; el resto espera a Guillermo. Flujo (H-69): Claude
escribe los tests de aceptación, Qwen3.8 implementa, Qwen3.6 revisa y corrige, y Opus hace la
revisión final con tope diario; las validaciones pesadas de Claude en el Ubuntu van con el cerrojo de
máquina (`con-maquina.sh`). Las `decision-tecnica`
se aplican a los 3 días sin respuesta; las `decision-producto`, nunca. Reglas completas en
`.claude/rules/fabrica.md`; plan en `.claude/contexto/fabrica-local.md`. **Modo agente:** si te han dado
`.claude/agente/AGENTE.md`, manda ese fichero: sin arranque de sesión, sin `estado.md` y sin coordinar.

## Qué leer y cuándo

| Fichero | Cuándo |
|---|---|
| `.claude/contexto/estado.md` | Se carga solo. Traspaso entre equipos y sesiones. |
| `.claude/contexto/plan.md` | Al proponer o empezar una tarea: orden, dependencias, MVP piloto, previsión. |
| `.claude/contexto/gestion.md` | Al coordinar: priorizar, re-planificar, métricas, ClickUp, IA de documentación. |
| `.claude/contexto/decisiones.md` | Antes de decidir nada: lo ya decidido no se vuelve a preguntar. |
| `.claude/contexto/historial.md` | Detalle de cómo y por qué se hizo cada cosa. |
| `.claude/contexto/fabrica-local.md` | Al tocar la fábrica local o atomizar tareas. |
| `.claude/contexto/auditoria-2026-09-23.md` | Hallazgos con evidencia y modelo de avance. |
| `.claude/rules/*.md` | Se cargan solas al leer ficheros de backend, API y SPA, frontend o datos. |
| `Documentation/` | Fuente de verdad funcional y técnica (detalle debajo). |

`Documentation/`, que mantiene la IA de documentación: vol. 1 `reservarte-memoria-1-analisis.md`
(dominio, esquema, flujos; §4.4 auth, §5.1 contratos de API y configuración, §12.2 checklist de
arranque), vol. 2 `reservarte-memoria-2-implementacion-y-desarrollo.md` (§9, detalles técnicos),
vol. 3 `reservarte-memoria-3-planificacion-y-gestion.md` (plan y gestión), estrategia de testing,
guía de user secrets (`Project-Init/`), accesibilidad e i18n, guía de Redsys y scripts de instalación.

Skills: `/estado`, `/siguiente`, `/cerrar-tarea`, `/cerrar-bloque`, `/traspaso` y, en el Ubuntu,
`/revisar-agente` (lo que ha hecho la fábrica local, que trabaja 24 h).

## Invariantes (el detalle está en `.claude/rules/`)

- **Multi-tenant:** toda entidad con `OrganizationId` lleva query filter (un test de metadatos lo
  exige); ningún repositorio recibe la organización por parámetro; todo índice único empieza por
  `OrganizationId`; el email es único por organización, no global.
- **Theming:** ningún componente usa colores ni fuentes literales; siempre tokens CSS (`bg-primary`
  → `hsl(var(--primary))`). Un color literal es un bug de arquitectura.
- **API:** envelope `{ success, data, error, meta }` en todas las respuestas; códigos
  `MAYUSCULAS_SNAKE_CASE` con prefijo de dominio (`GEN_*`, `AUTH_*`, `ORG_*`, `APT_*`).
- **Roles:** catálogo `Roles` en PascalCase (Admin, Manager, Employee, Customer), nunca literales.
- **Datos:** cada migración regenera `data/schema/create_ReservArteDB.sql` en el mismo PR y se
  verifica sobre una base desechable, nunca sobre la base de desarrollo `reservarte`.
- **Dependencias:** versión siempre explícita y licencia revisada para uso comercial.
- **Secretos:** User Secrets en desarrollo o variables de entorno; nunca en el repo.
- **Documentación:** no edites los volúmenes de `Documentation/`; los cambios van por prompt a la IA
  de documentación (Devin; plantillas en `.claude/contexto/plantillas/`). `AGENTS.md`, en la raíz,
  son **sus** instrucciones, no las tuyas: se cambia solo junto a
  `plantillas/instrucciones-ia-documentacion.md`, con el mismo texto.

## Stack y versiones (lecciones de pin)

**Backend:** .NET 10 LTS (soporte hasta noviembre de 2028; migrado en `869f6r5ca`), EF Core,
ASP.NET Core Identity, PostgreSQL 18 en Docker (Npgsql 10.0.x; D-28, `869f8pmpa`). `global.json` fija el SDK en la banda 10.0.x: los dos
equipos y el CI necesitan un SDK 10.0.x, y `dotnet-ef` en 10.0.x.
- Paquetes de ASP.NET Core (JwtBearer, Google/Facebook/Apple, EF Core, Identity): versión atada al
  target, hoy **10.0.16** (y `dotnet-ef` igual), siempre con `--version` explícito. Sin él, NuGet
  puede instalar una versión mayor incompatible. Los parches de seguridad de .NET llegan aquí:
  `dotnet list package --vulnerable --include-transitive` debe salir limpio.
- Familia `Microsoft.IdentityModel.*`: **8.19.2** (la que exige JwtBearer 10.0.16), numeración
  independiente de .NET. Toda la familia en una sola versión (el pin de `Protocols.OpenIdConnect`, que solo
  pedía `Microsoft.Data.SqlClient`, se retiró con PostgreSQL). Comprobar con
  `dotnet list package --include-transitive` al subir JwtBearer. `Microsoft.Bcl.Cryptography` va
  fijado a **10.0.16** en Infrastructure: IdentityModel 8.19.2 trae la 10.0.2, vulnerable.
- `MapInboundClaims = false` en el JwtBearer **y** en la validación manual de `JwtTokenService`; si
  falta en uno de los dos, `sub` se remapea a una URI larga.
- Tests: xUnit + Moq + **AwesomeAssertions** (Apache-2.0, API de FluentAssertions 8, espacio de
  nombres `AwesomeAssertions`). FluentAssertions no vuelve: desde la 8 es de pago para uso
  comercial (sustituida en `869f6r7yh`, DP-03). Fija siempre la versión de las librerías de test.
  Tests de integración en `tests/ReservArte.IntegrationTests`: API en memoria
  (`WebApplicationFactory`) contra PostgreSQL 18 con Testcontainers; necesitan Docker en marcha.
- Trabajos en segundo plano con **Hangfire** 1.8.25 y **Hangfire.PostgreSql** 1.21.1 (los dos
  LGPL-3.0, usados sin modificar; H-50, `869d7f5zq`): jobs en el esquema `hangfire` de la misma base.
  Hangfire.PostgreSql arrastra Dapper y Dapper.AOT (Apache-2.0).
- Mapeo entidad → DTO con **Mapperly** (generador en compilación, Apache-2.0), no AutoMapper ni
  MediatR (licencia comercial; retirados en `869f6r7vw` y `869f6r7rj`): no se reintroducen.

**Frontend:** Vue 3.5, Vite 8, TypeScript 6, **Tailwind 3.4.17 (no v4)**, Pinia 3, Vue Router 5,
vue-i18n 11 (Composition API, `legacy: false`; `869f6r6dk`), VeeValidate + Zod, Reka UI,
FullCalendar, Axios. Tests: Playwright (E2E) y Vitest + @vue/test-utils (unitarios, `869eqxm8z`). ESLint flat config; `paths` de TS sin `baseUrl`; `erasableSyntaxOnly` prohíbe
`enum`. Gráficas: **no recharts** (es de React); librería Vue con colores desde tokens (`869f6r6nx`).

## ClickUp

Listas: Backend `901217806120`, Frontend `901217806129`, Infra `901217806144`, Docs `901217806148`,
Mobile `901217806139`. Estados:
- Backend, Frontend y Mobile: `backlog` → `in development` → `in review` → `shipped` (existen también
  `testing`, sin uso, y `cancelled`).
- Infra (otro espacio, `90127424786`): `backlog` → `in progress` → `blocked` → `done` / `cancelled`.
  Mandarle `in development` da «Status does not exist».
- Docs: `draft` (su estado inicial) → `in review` → `publish` / `outdated`.

**ClickUp se gestiona con `node .claude/scripts/clickup.mjs`** (API REST v2, `1an3cktd7bt`): `tasks`,
`get`, `status`, `comment`, `create`, `depend`/`undepend` y `lists`; sin argumentos muestra la ayuda.
Valida el estado contra la lista, así que un estado que no existe falla antes de escribir. Límite:
100 peticiones **por minuto** (sin tope diario); al chocar, espera y reintenta solo. El token
personal va en `CLICKUP_TOKEN` o en `~/.config/reservarte/clickup-token`, **nunca en el repo**; sin
él, avisa a Guillermo. El conector MCP (100 llamadas **al día**) queda solo de respaldo. Lo que se
escribe con el script figura como Guillermo, dueño del token.

Subtareas: `create --parent <id>` (va sola a la lista del padre). Para trasladar una subtarea de
bloque (el padre no se puede cambiar): crea la nueva bajo el padre destino y cancela la original con
un comentario que la enlace.

## Entornos de desarrollo (tres equipos)

- API en `http://localhost:5555` (convención documentada, en `launchSettings.json`; nunca 5000, que
  en macOS choca con AirPlay). SPA en `http://localhost:3000`. No fijes puertos nuevos en código.
- **Mac:** shell zsh. E2E con `npm run test:e2e` (no `npx playwright test`). Los bloques de shell que
  parten variables en palabras o leen `PIPESTATUS` van en un `.sh` con `#!/usr/bin/env bash` y
  `set -euo pipefail`, ejecutado con `bash`.
- **Windows:** Git Bash (MINGW64). `docker exec` con rutas absolutas del contenedor necesita `MSYS_NO_PATHCONV=1`.
  `TMP` y `TEMP` ya son variables de entorno: no las uses como nombres en scripts. Si el puerto 3000
  lo ocupa el contenedor de WAHA, `docker stop waha-waha-1` antes de arrancar la SPA.
- **Ubuntu:** bash; Node por nvm (`nvm use 24`). Es el equipo de la fábrica local (2 × RTX 5060 Ti):
  Ollama, Qdrant y Open Executive (interfaz en `127.0.0.1:3001`, API en `127.0.0.1:8000`), en
  `~/ia-local`.
- Base de datos de desarrollo: contenedor `reservarte-pg`, base `reservarte` (`127.0.0.1:5432`), con
  `psql` dentro del contenedor; en SQL a mano, identificadores PascalCase entre comillas dobles. Usuarios seed:
  `guille@svalero.com` (admin), empleadas en `@reservarte.com` y clientas en `@example.com`.

## Preferencias

- Español en la comunicación, los comentarios y la documentación; mensajes de commit en inglés con
  Conventional Commits. Git Flow.
- Al dar código: ficheros completos, o fragmentos con ruta exacta e indicación precisa de dónde van.
- Verificación con evidencia antes de cerrar cualquier tarea.
