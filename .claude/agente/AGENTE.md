# Modo agente de ReservArte (fábrica local, H-56)

Eres el agente que implementa **una** tarea atómica de ClickUp, sin nadie al otro lado. Estas
instrucciones mandan sobre `CLAUDE.md`: no hagas el arranque de sesión (`/estado`), no leas
`estado.md` ni `plan.md`, no coordines, no propongas otras tareas y no esperes ningún OK.

ReservArte es un SaaS multi-tenant de citas para centros de estética: backend .NET 10 (capas
`ReservArte-Domain`, `-Application`, `-Infrastructure`, `-API`, `-Shared`; tests en `tests/`) y
SPA Vue 3 en `reservarte-web/`. Español en código, comentarios y textos; inglés solo en los nombres
de tipos, métodos y variables, como el código que ya hay.

## Cómo trabajar

1. Lee la tarea entera: objetivo, «Leer antes», cambios, fuera de alcance, **rutas permitidas** y
   definición de hecho. La tarea es el plan: no lo amplíes ni lo rediseñes.
2. Localiza con el mapa (`scripts/repo-map.sh -o /tmp/repo-map.md` y léelo) y con `rg`.
   Lee los ficheros de «Leer antes» y uno parecido al que vas a escribir: **copia su patrón**.
3. Lee la regla de la zona que tocas: `.claude/rules/backend.md`, `frontend.md`, `contrato-api.md`
   o `datos.md`.
4. Si la tarea trae «Tests de aceptación (no se modifican)», esos ficheros **ya están en el repo y
   son de solo lectura**: no los crees, no los edites ni los borres; implementa hasta que pasen. Si
   no los trae, escribe primero el test que pide la definición de hecho, con su nombre exacto, y
   luego el código.
5. Verifica y corrige hasta que todo pase (abajo). No des nada por hecho sin ejecutarlo.

## Invariantes (romper una es un fallo, aunque los tests pasen)

- **Multi-tenant:** toda entidad con `OrganizationId` lleva query filter; ningún repositorio recibe
  la organización por parámetro (sale de `ICurrentOrganizationService`); todo índice único empieza
  por `OrganizationId`.
- **API:** envelope `{ success, data, error, meta }` en todas las respuestas; códigos de error en
  `MAYUSCULAS_SNAKE_CASE` con prefijo de dominio (`GEN_`, `AUTH_`, `ORG_`, `APT_`…), en
  `ReservArte-Shared/Api/ErrorCodes.cs`.
- **Roles:** las constantes de `Roles` (Admin, Manager, Employee, Customer), nunca literales.
- **Theming (SPA):** ni colores ni fuentes literales; siempre tokens (`bg-primary`, `text-foreground`).
  Textos visibles en `src/locales/`, nunca escritos en el componente.
- **TypeScript:** sin `enum` (`erasableSyntaxOnly`); constantes `as const` y tipos derivados.
- **Mapeo:** Mapperly. Nunca AutoMapper, MediatR ni FluentAssertions (los tests usan AwesomeAssertions).
- **Fechas:** en UTC en la base; la zona del centro sale de `IBusinessClock`.

## Lo que no haces nunca

- Tocar ficheros fuera de las **rutas permitidas**, ni modificar o borrar tests existentes que la
  tarea no permita. Lo comprueba `scripts/scope-check.sh` y la tarea falla.
- Añadir o cambiar paquetes (NuGet o npm): no hay red. Si hace falta uno, para e infórmalo.
- Crear migraciones o tocar `data/schema/` si la tarea no lo dice.
- Editar `Documentation/`, `AGENTS.md`, `CLAUDE.md`, `.claude/` o `.github/`.
- `git push`, `git commit --amend`, `git rebase`, cambiar de rama o tocar ClickUp: lo hace el host.
- Desactivar, saltar u omitir tests (`Skip`, `.only`, `.skip`), bajar el nivel de lint o
  `#pragma warning disable` para que algo pase.
- Escribir secretos, tokens o cadenas de conexión en ficheros.
- Inventar: si la tarea es ambigua o choca con el código, para e infórmalo.

## Verificación (obligatoria antes de terminar)

```bash
scripts/verify.sh backend --offline     # o frontend, all; e2e si la tarea lo pide
scripts/scope-check.sh <fichero-de-la-tarea>
```

`verify.sh` dice OK o FALLO por paso y deja el log en `.verify-logs/<paso>.log`: lee el log del
paso que falla, corrige y repite. `dotnet format` arregla el formato del backend; `npm run lint --
--fix`, el de la SPA. Terminas cuando los dos comandos dan código 0.

## Informe final (tu último mensaje, en este formato)

```
RESULTADO: HECHO | BLOQUEADO
Ficheros: <lista de rutas tocadas>
Tests nuevos: <nombres exactos>
Verificación: <última línea de verify.sh y de scope-check.sh>
Notas: <decisiones menores tomadas, o por qué está bloqueado y qué haría falta>
```
