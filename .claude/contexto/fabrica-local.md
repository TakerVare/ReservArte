# Fábrica local de software y harness engineering en ReservArte

> Propuesta del 2026-12-13 (Ubuntu), **pendiente de las decisiones de Guillermo** (sección 8).
> Responde a tres encargos: el plan de harness engineering, la atomización de ClickUp con
> definiciones de hecho y la revisión de la guía «2 × RTX 5060 Ti». Mientras no se apruebe, no
> cambia el flujo de `CLAUDE.md`.

## 1. Resumen

- **La guía es aprovechable, pero está pensada para un proyecto genérico.** Choca con ReservArte en
  cinco puntos: la cola en issues de GitHub (aquí manda ClickUp, D-06 y H-53), las convenciones de
  ramas y commits, el stack de la imagen (.NET 8 y Node 22 frente a .NET 10 y Node 24), los tests de
  integración (necesitan Docker dentro del contenedor) y `CLAUDE.md`, que convertiría al agente local
  en coordinador. Todo tiene arreglo y se detalla en la sección 5.
- **Harness engineering, aplicado aquí**, es convertir en comprobaciones automáticas lo que hoy
  depende de que el modelo lea y recuerde las reglas. Un modelo local de 30B con contexto de 64k no
  puede sostener `CLAUDE.md` + `estado.md` + reglas + código. Lo que funcione con él tiene que estar
  en la tarea, en un único comando de verificación y en errores de lint que digan cómo arreglarse.
- **Reparto de papeles propuesto:** Guillermo decide y fusiona; Claude (suscripción) coordina,
  atomiza, escribe la definición de hecho y revisa; el modelo local implementa tareas atómicas con
  DoD ejecutable; Devin sigue con la documentación. La planificación cara (leer el código y decidir
  qué tocar) se hace **una vez, al atomizar**, no en cada ejecución del pipeline.
- **Estado del tablero:** 93 tareas pendientes. 11 son contenedores (épicas e hito), 23 son de
  Guillermo o de consola (AWS, dominio, RGPD, cuentas), 2 de la IA de documentación y 57 son de
  desarrollo. De esas 57, 14 necesitan antes una decisión tuya y 9 tienen incongruencias con
  decisiones posteriores (sección 7.3).
- **Primera tanda ya creada en ClickUp** (sección 7.4): la deuda `869f8t7h0` y el paso 5.6
  (`869d7f61y`), con 2 decisiones tuyas y tareas atómicas con DoD. Sirve para validar el formato
  antes de atomizar el resto (≈ 150 tareas nuevas).

## 2. Estado actual

### 2.1 Proyecto

- MVP piloto ≈ 70 % (2-oct). **Desarrollo en pausa desde el 11-nov por decisión de Guillermo**, hasta
  tener AWS (hecho el 23-nov) y el dominio (sin decidir).
- Siguiente en el plan: Fase 5 (5.6-5.11, recordatorios y WhatsApp) y Fase 6 (sesión, guards,
  endurecimiento, E2E en CI e infraestructura).
- Baterías verdes en Ubuntu el 13-dic: unit backend 661, integración 202, unit frontend 238. E2E 270
  (5-oct, no reejecutados aquí).

### 2.2 Lo que ya es harness (y funciona)

| Pieza | Dónde |
|---|---|
| Mapa corto del proyecto, cargado siempre | `CLAUDE.md` (< 200 líneas) |
| Reglas por zona, cargadas al tocar ficheros | `.claude/rules/*.md` |
| Estado, plan, decisiones e historia en el repo | `.claude/contexto/` |
| ADR y documentación como fuente de verdad | `Documentation/`, mantenida por Devin |
| Build con avisos como errores y formato obligatorio | `backend-ci.yml` |
| Lint sin avisos, Vitest y build | `frontend-ci.yml` |
| Invariante multi-tenant comprobada por test | `TenantQueryFilterTests` (metadatos de EF) |
| Contratos HTTP y envelope comprobados | `*ContractTests` de integración |
| Catálogo de roles comprobado | `RolesTests` |
| Integración contra PostgreSQL real | Testcontainers |

### 2.3 Huecos de harness

| Invariante o necesidad | Hoy | Consecuencia para un agente local |
|---|---|---|
| Theming: ningún color literal | Solo regla escrita | Un `bg-pink-300` o un `#FFB6C1` pasa el CI |
| Cada migración regenera `create_ReservArteDB.sql` | Solo regla escrita | Migración sin script regenerado pasa el CI |
| Códigos de error `PREFIJO_MAYUSCULAS` | Convención | Un código nuevo mal formado pasa |
| Capas (Domain sin dependencias, Application sin EF) | Convención | Una referencia cruzada compila y pasa |
| Licencias de dependencias para uso comercial | Revisión manual | El agente puede añadir un paquete de pago |
| E2E | Solo en local, sin CI (`869eqxm7w`) | Regresiones de la SPA invisibles al pipeline |
| Un único comando de verificación por zona | No existe | Cada tarea tiene que explicar qué ejecutar |
| Alcance de una tarea (qué ficheros puede tocar) | No existe | El agente «arregla» tests o ficheros ajenos |
| Tareas con DoD verificable y ficheros exactos | 9 de 57 tareas de desarrollo | El modelo local tiene que planificar, que es lo que peor hace |

### 2.4 Entorno de IA de este equipo (`~/ia-local`)

Ya adaptado de Windows a Ubuntu (`LEEME-linux.md`) y en marcha: dos RTX 5060 Ti (32 GB de VRAM),
`qwen3-coder:30b` al 100 % en GPU, `qwen3-embedding:0.6b` en CPU, Qdrant, Open Executive y la imagen
`agente-dev`. Perfil de día 64k × 2 y de noche 128k × 1. Probado de punta a punta en
`TakerVare/agente-pruebas` (PR #2). La RAM del equipo es de 29 GB y hoy hay 9 libres: Testcontainers,
`dotnet build`, Ollama en CPU y Open Executive no caben todos a la vez con holgura.

## 3. Qué es harness engineering aquí

El trabajo de las personas pasa de escribir código a **diseñar el entorno en el que un agente puede
escribirlo bien**: especificaciones, restricciones comprobadas por máquina y bucles de
realimentación. Los principios que adopto, por orden de impacto para un modelo local:

1. **La tarea es el plan.** Cada tarea atómica dice qué ficheros leer, qué cambiar, qué no tocar y
   cómo se comprueba. El modelo local ejecuta; no diseña.
2. **Un único punto de verificación.** `scripts/verify.sh <zona>` con salida corta y legible. La DoD
   de cada tarea lo cita; el pipeline también.
3. **Invariantes mecánicas antes que reglas escritas.** Cada regla de `CLAUDE.md` que se pueda
   comprobar se convierte en test o en regla de lint. **El mensaje de error dice cómo arreglarlo**,
   porque el lector es un modelo.
4. **Alcance comprobado.** Cada tarea declara las rutas que puede tocar; un script compara
   `git diff --name-only` con esa lista y falla si sobra algo.
5. **Contexto mínimo.** El agente local trabaja en «modo agente»: sin el arranque de sesión, sin
   `estado.md` y sin las reglas de coordinación.
6. **Medir.** Cada ejecución deja una línea en un CSV (tarea, ejecutor, modelo, intentos, minutos,
   resultado). Con eso se decide qué tipo de tarea va al modelo local y cuál a Claude.
7. **Recolección de basura.** Una ejecución nocturna de salud (build, baterías, `npm audit`, NuGet
   vulnerable y deriva de la documentación) que abre tareas de deuda, como la de
   `Microsoft.Bcl.Cryptography` de hoy.

## 4. Arquitectura propuesta de la fábrica

```
 ClickUp (fuente de verdad)            tarea atómica en backlog + etiqueta «agente-listo»
        │                              + ejecutor local + sin dependencias abiertas
        ▼
 Orquestador en el host (~/ia-local, bash)
   1. Elige la siguiente tarea desbloqueada (waiting_on resuelto) y la pasa a in development
   2. Prepara el repo: rama feature/{id}-{slug} desde develop
   3. IMPLEMENTA en un contenedor desechable
        · modelo local, --dangerously-skip-permissions
        · SIN tokens (ni GitHub ni Claude) y red interna (ia-red), dependencias en caché
        · ejecuta scripts/verify.sh <zona> y reintenta hasta N veces
   4. COMPRUEBA en el host: verify.sh, alcance, tamaño del diff, tests existentes intactos
   5. REVISA con Claude (suscripción) en un contenedor de solo lectura
   6. ENTREGA desde el host: commit convencional, push, PR con la plantilla del proyecto,
      tarea a in review y comentario con el enlace
      · si falla: etiqueta «agente-fallido», comentario con el log y propuesta de escalar a Claude
        ▼
 Guillermo revisa y fusiona (como hoy)  →  Claude cierra la tarea (/cerrar-tarea) por la mañana
```

Diferencias clave con la guía: la cola sale de ClickUp, el contenedor que ejecuta código arbitrario
no tiene secretos ni internet, y el push y el PR los hace el host.

## 5. Revisión de la guía: incongruencias y alternativas

| # | En la guía | Problema en ReservArte | Propuesta | Ventaja |
|---|---|---|---|---|
| 1 | Windows, PowerShell, `C:\ia-local` | El equipo es Ubuntu; ya adaptado en `~/ia-local` | Versionar `~/ia-local` en un repo privado | Configuración reproducible y con historia |
| 2 | Cola en issues de GitHub con etiqueta `agente` | ClickUp es la fuente de verdad (D-06, H-53). Dos colas divergen. El repo es **público**: cualquiera puede abrir issues con instrucciones maliciosas | Cola en ClickUp (etiqueta `agente-listo`), leída con `clickup.mjs` | Una sola fuente; tablero privado; respeta `waiting_on` |
| 3 | Rama `agente/issue-N`, commit `feat: <título>` | Git Flow con `feature/{id}-{slug}`; Conventional Commits en inglés; plantilla de PR obligatoria | El orquestador aplica las convenciones y rellena la plantilla | Los PR del agente son indistinguibles de los demás |
| 4 | `node:22`, bloque .NET 8 comentado | CI y equipos en Node 24 y .NET 10 (`global.json` 10.0.x); `dotnet-ef` 10.0.12 | Imagen `agente-reservarte` con Node 24, SDK 10.0.x, `dotnet-ef` 10.0.12 y Chromium de Playwright | Mismo stack que el CI |
| 5 | Un `TEST_CMD` (`npm test` / `dotnet test`) | Monorepo; `npm test` no existe; integración con Testcontainers necesita Docker | `scripts/verify.sh backend\|frontend\|all\|e2e` y PostgreSQL como servicio del pipeline, con la cadena por variable de entorno en el fixture de tests | Verificación real sin dar a un contenedor el socket de Docker (equivale a root en el host) |
| 6 | `GH_TOKEN` dentro del contenedor que ejecuta sin permisos | El modelo puede leer el entorno del proceso padre (`/proc/1/environ`) y el token sigue en la URL del push | Implementación sin secretos y en red interna; push y PR desde el host | Una inyección de instrucciones no puede publicar ni exfiltrar |
| 7 | Fase de plan con Claude en cada tarea | Gasta cupo y se repite en cada reintento | El plan es la tarea atómica (escrita una vez al atomizar); el pipeline solo comprueba que la tarea sigue cuadrando con el código | Menos cupo, más determinismo |
| 8 | Claude Code carga `CLAUDE.md` en el contenedor | Nuestro `CLAUDE.md` ordena ejecutar `/estado`, no empezar sin OK y tocar ClickUp, e importa `estado.md` (≈ 8k tokens) | «Modo agente»: instrucciones propias (`.claude/agente/AGENTE.md` por `--append-system-prompt`) y `CLAUDE.md` con una línea que lo desactive en ese modo | El modelo local no intenta coordinar y gana contexto |
| 9 | Open Executive como supervisor de producto | Las decisiones de producto son de Guillermo (`CLAUDE.md`) y quedan en `decisiones.md`; con `qwen3-coder` de «ejecutivo» la calidad es baja y compite por la GPU | Fuera del bucle del agente. Si se mantiene, que lea `plan.md` y `estado.md`, sin un `docs/progreso.md` nuevo | Sin una tercera fuente de estado y sin esperas de GPU |
| 10 | Interfaz de Open Executive en el puerto 3000 | La SPA usa el 3000 (Vite y CORS) | Mover la interfaz de OE al 3001 (y la URI de redirección de Google) o pararla al desarrollar | Sin conflicto de puertos |
| 11 | Índice semántico con descripciones del LLM | 711 ficheros: horas de GPU la primera vez, compite con el agente y se queda viejo | Mapa determinista (`scripts/repo-map.sh`: ficheros por capa y sus símbolos) + `rg`; índice opcional medido con A/B | Gratis, siempre al día y suficiente si la tarea ya cita los ficheros |
| 12 | 128k × 1 | Con tareas atómicas basta 64k | Perfil de día 64k × 2 (agente + uso interactivo); 128k solo para tareas marcadas | Dos trabajos a la vez |
| 13 | «No modifiques los tests existentes» en el prompt | Es una petición, no una garantía | Comprobación de alcance: tests existentes solo si la tarea lo permite | Lo hace la máquina |
| 14 | Migraciones sin tratamiento | Exigen `dotnet ef`, regenerar `create_ReservArteDB.sql` y verificar en base desechable | Las tareas con migración van a Claude al principio; luego, local con la comprobación del punto 3.2 | Menos riesgo en los datos |
| 15 | Cola nocturna sin dependencias | ClickUp tiene `waiting_on` | El orquestador solo coge tareas desbloqueadas y para al primer fallo de un bloque | No construye sobre cimientos rotos |
| 16 | `agente-cola` gasta la suscripción de noche | El cupo es compartido con el uso de día | Revisión con Claude solo si pasan las comprobaciones deterministas; tope de tareas por noche | Cupo por la mañana |
| 17 | `docs/progreso.md` por proyecto | Duplica `estado.md` e `historial.md` | Que el orquestador comente en ClickUp; Claude actualiza `estado.md` al cerrar | Una sola historia |
| 18 | Hook «Stop» que sube progreso a OE | Se ejecuta también en sesiones con Claude de suscripción y en todos los proyectos | Quitarlo, o limitarlo al proyecto con un `settings.json` del proyecto | Sin efectos laterales |

Lo que sí mantengo tal cual: Ollama en Docker con las dos GPU, embeddings en CPU, contenedor
desechable por tarea, revisión automática con veredicto y modelos fijados por variable. La guía
fusionaba siempre a mano; H-56 lo cambió el 13-dic por la fusión automática acotada a `develop`
(`.claude/rules/fabrica.md`).

## 6. Plan de implantación

Cada fase son tareas de ClickUp (lista Infra, épica nueva «Fábrica local») que se crearán con su DoD
cuando apruebes el plan.

### Fase F0 — Decisiones y reglas del juego (≈ 3 h, Claude + Guillermo) · **cerrada el 13-dic**

> Hecha en `1an3cktfy0n` (PR #131) con H-56, ADR-042 (PR #132), 9 etiquetas en los cinco espacios
> (`decision` se partió en `decision-tecnica` y `decision-producto`, y se añadió `fusion-manual`) y
> las reglas en `.claude/rules/fabrica.md`.

1. Registrar la decisión (H-54) y un ADR por prompt a Devin: fábrica local, papeles y límites.
2. Etiquetas de ClickUp: `agente-listo`, `agente-en-curso`, `agente-fallido`, `ejecutor-local`,
   `ejecutor-claude`, `humano`, `decision`. Plantilla de descripción de tarea atómica (sección 7.1).
3. Ajustar `CLAUDE.md` (por PR): «modo agente» y que el flujo admita PR del agente (pasos 5 a 7).

### Fase F1 — Harness en el repo (≈ 16 h, por PR, Claude)

| Paso | Qué | DoD resumida |
|---|---|---|
| F1.1 | `scripts/verify.sh backend\|frontend\|all\|e2e` | Ejecuta lo mismo que el CI de cada zona; salida resumida; código de salida fiable |
| F1.2 | Integración con PostgreSQL externo opcional (`RESERVARTE_TEST_PG`) | Con la variable usa ese servidor y una base nueva por ejecución; sin ella, Testcontainers como hoy |
| F1.3 | Regla ESLint de theming | Falla con colores literales y clases de paleta de Tailwind; el mensaje cita el token a usar |
| F1.4 | Comprobación de `create_ReservArteDB.sql` en el CI | Regenera y falla si hay diferencias |
| F1.5 | Tests de arquitectura sin dependencias nuevas (reflexión) | Capas, formato de `ErrorCodes`, controladores con envelope |
| F1.6 | `scripts/scope-check.sh <rutas permitidas>` | Falla si el diff toca algo fuera de la lista o tests existentes no permitidos |
| F1.7 | `scripts/repo-map.sh` | Mapa por capa con tipos y miembros públicos en menos de 30 s |
| F1.8 | `.claude/agente/AGENTE.md` | Instrucciones del modo agente en menos de 80 líneas |
| F1.9 | Licencias en el CI | `license-checker` (npm) y lista de paquetes NuGet permitidos |

### Fase F2 — Orquestador (≈ 12 h, en `~/ia-local`, Claude)

1. Imagen `agente-reservarte` (Node 24, .NET 10.0.x ≥ 10.0.16, `dotnet-ef` 10.0.16, Chromium).
2. `agente-tarea <id-clickup>`: el flujo de la sección 4, con red interna y sin secretos en el
   contenedor de implementación; push y PR desde el host.
3. `agente-cola`: siguiente tarea desbloqueada; tope por noche; parada al primer fallo de un bloque.
4. Métricas en `~/ia-local/agente/metricas.csv`.
5. Open Executive al puerto 3001; hook de progreso retirado o limitado.

### Fase F3 — Piloto medido (≈ 6 h de supervisión)

Diez tareas atómicas reales: cinco de backend y cinco de frontend, de dificultad creciente. Para
cada una: resultado del modelo local, intentos, minutos y calidad en la revisión. Repetir las que
fallen con `devstral:24b`. **Criterio de éxito:** ≥ 70 % de PR fusionables sin retoques en tareas
de 1-2 h. Por debajo, el modelo local se queda en tareas de 30-60 min y el resto va a Claude.

**Resultado (14-dic, `1an3cktg1cu`; `qwen3-coder:30b`, `--sin-fusion`, todo revisado por Guillermo):**

| Tarea | Tamaño | 1.ª pasada | Con los arreglos (ia-local#4) |
|---|---|---|---|
| 1ha tests de validador (cancelación) | 30 min | #138, 1 intento, 7 min | — |
| 1hc tests de validador (alergia) | 30 min | #139, 6 min | — |
| 1hd tests de validadores de login y 2FA | 45 min | #140, 4 min | — |
| 1he tests de la política de contraseña | 60 min | fallo del harness (`MEMORY.md`) | #144, 1 intento, 4 min |
| fxva normalizar el email (backend + integración) | 45 min | fallo de la tarea (límite de login compartido) | #146, 3 intentos, 13 min; revisión «CAMBIOS» (test distinto del pedido, equivalente) |
| 1hf tests de `settings.api.ts` | 30 min | #141, 7 min | — |
| 1hh tests de `services.api.ts` | 45 min | fallo del modelo (`npm install` sin red) | #145, 2 intentos, 6 min |
| 1hj tests de `customers.api.ts` | 60 min | #142, 8 min | — |
| fxwc recortar el email (SPA) | 30 min | #143, 4 min | — |
| 1hk `LoginForm` a VeeValidate + Zod | 90 min | fallo del modelo (tests del componente) | fallo del modelo, 3 intentos |

- **Fusionables sin retoques:** 6/10 en la primera pasada (6/8 sin contar los dos fallos ajenos
  al modelo); **9/10 con los arreglos**, todos fusionados por Guillermo sin tocar (#146 con una
  desviación menor del test). **Criterio (≥ 70 %) cumplido** en tareas de 30-60 min.
- **Tareas de 1-2 h:** un solo dato (1hk) y falla: montar un componente con VeeValidate en Vitest
  se le resiste. Con un dato no se concluye, pero coincide con la regla de reserva del plan.
- **Tiempos:** 4-13 min por tarea con éxito (media ≈ 7 min); los fallos agotan ≈ 20-30 min.
- **Arreglos de la fábrica** (ia-local#4): guarda de `npm`, sin memoria ni notas sueltas, mensaje
  de commit del revisor, registro del alcance e intentos agotados sin «error inesperado».
- **Lecciones para atomizar:** decir en la tarea los recursos compartidos de los tests (límite de
  login: instancia propia con `WithWebHostBuilder`); el patrón a copiar, con ruta y nombre de test.
- **Reparto propuesto para F4:** `ejecutor-local` para tests y cambios mecánicos de 30-60 min con
  patrón existente; `ejecutor-claude` para componentes Vue con formulario, varias capas y todo lo
  de 1-2 h. Escalado a Claude activo en la cola (H-59).
- **`devstral:24b`** (opción B, 1hk, `--modelo`, ia-local#5): **no sirve con este harness.** En
  los tres intentos escribe el plan en texto y termina en 1-4 turnos sin editar ningún fichero
  (consulta `buscador` y poco más). 1hk pasa a `ejecutor-claude`.
- **Incidente:** el contenedor `ollama` perdió las GPU a media tarde («Failed to initialize NVML»,
  fallo conocido de Docker tras recargar systemd); el modelo cargó en RAM y el kernel lo mató por
  memoria. Se arregla con `docker restart ollama`. **Para F4:** la cola comprueba antes de la
  primera tarea que Ollama ve las GPU y, si no, se para y avisa.

### Fase F4 — Operación

- **Noche:** cola del agente y ejecución de salud.
- **Mañana:** `/revisar-agente` (`.claude/skills/revisar-agente/SKILL.md`, F4b): Claude resume la
  cola y la salud de `develop`, los PR de la noche (CI, revisión, fusión), clasifica los fallidos
  (fábrica, descripción, tarea grande, límite del modelo, paquete nuevo) y propone qué hacer, señala lo
  que espera a Guillermo y anota la noche en `estado.md`; Guillermo revisa y fusiona.
- **Semanal:** métricas y ajuste del reparto local / Claude.
- **F4b** (`1an3cktg62m`): `/revisar-agente` y **medición A/B del índice semántico** (14-dic, a
  petición de Guillermo): 4 tareas locales × {con índice, `--sin-indice`} × {descripción completa,
  sin «Leer antes»}, 16 ejecuciones sin entrega; éxito, duración, turnos y uso de `buscador`. Si el
  índice no mejora el éxito ni recorta ≥ 20 % el tiempo, el reindexado por tarea se apaga y el índice
  queda opcional (decide Guillermo con los datos).
- **Resultado A/B (15-dic, `ab-indice.sh`, ia-local `agente/medir/ab-20261215-0837/`):** 4 tareas
  locales (`5xj` y `xwv` sobre `develop`; `fxva` y `xwc`, de F3, sobre el commit anterior a su PR, con
  una copia del índice puesta al día con esa base), `qwen3-coder:30b`, perfil de noche, una repetición.

  | Índice | Descripción | Éxitos | Min medios (éxitos) | Turnos medios |
  |---|---|---|---|---|
  | sí | completa | 3/4 | 7,7 | 106 |
  | no | completa | 3/4 | 7,7 | 72 |
  | sí | sin «Leer antes» | 3/4 | 5,0 | 72 |
  | no | sin «Leer antes» | 2/4 | 5,0 | 103 |

  - Con la descripción completa, el índice no cambia el éxito ni el tiempo (y sube los turnos).
  - Sin «Leer antes», el índice evita el único fallo atribuible a la variante (`fxva`) y el agente lo
    usa (2-5 llamadas al buscador); sin índice, `xwc` necesitó dos intentos.
  - `xwv` (job de Hangfire con test de integración, 60 min) falla en las cuatro variantes: excede al
    modelo local, no al índice.
  - Muestra pequeña (una ejecución por celda): la señal es débil. Por el criterio acordado («si ayuda
    solo sin “Leer antes”, se mantiene»), **se mantiene el índice y el reindexado por tarea**; no se
    aligera la atomización hasta tener más datos (la cola acumula métricas cada noche).

**Total hasta operar:** ≈ 37 h de trabajo con Claude, ≈ 1,5 semanas a 25 h. Se puede intercalar con
la Fase 5: F0 y F1 ya mejoran el trabajo con Claude aunque el agente local no llegue a usarse.

## 7. Atomización de ClickUp

### 7.1 Formato de una tarea atómica

- **Tamaño:** de 30 min a 2 h de trabajo humano; un único motivo para cambiar; ≤ 5 ficheros de
  producción. Si exige una decisión, la decisión es una tarea aparte de Guillermo y la atómica
  espera a ella (`waiting_on`).
- **Nombre:** verbo + objeto + dónde («Añadir `X` a `Y`»).
- **Descripción** (en este orden, siempre):
  1. `Ejecutor:` local | claude | humano | documentación.
  2. **Objetivo**, en una o dos frases.
  3. **Leer antes**, con rutas exactas.
  4. **Cambios**, fichero por fichero.
  5. **Fuera de alcance**.
  6. **Rutas permitidas**, la lista que comprobará `scope-check.sh`.
  7. **Definición de hecho**, una casilla por comprobación, cada una verificable por máquina:
     tests nuevos con su nombre exacto, comandos que deben terminar con 0 y, si aplica,
     una respuesta HTTP o un SQL con su resultado esperado.
  8. **Verificación**, los comandos exactos.
- **Ejecutores:** *local* si el patrón existe ya en el código y la DoD lo cubre; *claude* si hay
  diseño, seguridad, migraciones o varias capas; *humano* para consolas, cuentas y decisiones.

### 7.2 Clasificación de las 93 tareas pendientes

**Contenedores** (no se atomizan; quedan como épicas): `869d7eden` Redsys, `869d7edh9`
Recordatorios, `869f6r65a` Endurecimiento, `869f6r5y8` Configuración del centro, `869d7edya` Redsys
SPA, `869d7echh` VPC, `869d7eckn` PostgreSQL, `869d7ecqz` CI/CD, `869d7ectu` SES y Cloudinary,
`869f6r4nz` Trámites, `869f6r4zt` Hito.

**Humano** (checklist como DoD, sin agente): `869f6r785` dominio, `869f6r7b3` RGPD, `869f6r7e7`
textos legales, `869f6r7hd` Redsys, `869f6r7kt` Apple, `869f6r7p9` Meta, `869d7evug`,
`869d7evyq`, `869d7ew2p`, `869d7ewaj`, `869d7ew72`, `869d7exmk`, `869d7exqg`, `869d7exuv`,
`869d7exym`, `869d7ey14`, `869d7exff`, `869d7exj4` (consola de AWS, Cloudinary y GitHub). Infra como
código (`869d7exag`, `869d7excz`, `869d7ewnz`): Claude escribe, Guillermo aplica.

**Documentación** (Devin): `869f2g60e`, `869d7fd4d`.

**Desarrollo**, con la atomización prevista (A = tareas atómicas; D = decisiones tuyas previas):

| Tarea | Fase | A | D | Ejecutor dominante |
|---|---|---|---|---|
| `869f8t7h0` Normalizar email en login y recuperación | deuda | 2 | — | local · **creada** |
| `869d7f61y` 5.6 Envío por canal + enlaces | 5 | 7 | 2 | local/claude · **creada** |
| `869d7f65a` 5.7 Email SES y plantilla HTML | 5 | 3 | 1 | claude/local |
| `869d7f6aa` 5.8 Endpoints de configuración y dashboard Hangfire | 5 | 3 | — | local |
| `869fc1a48` Recordatorio en Configuración (SPA) | 5 | 2 | — | local |
| `869fprgd8` 5.9 WhatsApp WAHA/Meta | 5 | 7 | 1 | claude/local |
| `869fprgdd` 5.10 Vincular número (SPA) | 5 | 3 | — | local |
| `869fprgdh` 5.11 Conmutador con modal (SPA) | 5 | 2 | 1 | local |
| `869f7axeg` No-shows (opcional) | 5 | 4 | — | claude (migración) + local |
| `869f6r61z` 6.1 Refresh en cookie httpOnly | 6 | 4 | 1 (CSRF, DP-04) | claude |
| `869f6r6hc` 6.2 Sesión en la SPA | 6 | 4 | — | local/claude |
| `869f1auqv` 6.3 Guards por rol | 6 | 3 | — | local |
| `869f151x1` 6.4 2FA en login social | 6 | 3 | — | claude/local |
| `869epkndg` 6.5 Consentimiento RGPD en alta social | 6 | 3 | 1 | local |
| `869f1812p` EmailConfirmed | 6 | 2 | 1 | local |
| `869f1mqah` Resultados de Identity ignorados | 6 | 4 | — | local |
| `869en8a17` Rate limiting y `AUTH_MFA_INVALID` | 6 | 4 | — | local |
| `869f74u8w`, `869f74u98`, `869f74u9m` Endurecimiento | 6 | 5 | — | local/claude |
| `869f74ua4` Cifrado de alergias | 6 | 3 | 1 (EIPD) | claude |
| `869f6r6uu`, `869eqxm7w`, `869f18uta` E2E y E2E en CI | 6 | 8 | 1 (navegadores en CI) | local/claude |
| `869d7ewec` docker-compose de desarrollo | 6 | 1 | — | local |
| `869f6r6nx`, `869f7axcv`, `869fb3r11` Dashboard (opcional) | 6 | 7 | 2 (DP-02, ingresos) | local |
| `869fabu4m` Datos de contacto desde la API | — | 4 | — | claude (migración) + local |
| `869fpqh6n` Dependencias de la SPA | deuda | 3 | — | local |
| `869epnt88` LoginForm con VeeValidate + Zod | deuda | 1 | — | local |
| Redsys backend (9 subtareas) | 7 | 12 | 1 | local (helpers) / claude |
| Redsys SPA (7 subtareas) | 7 | 8 | — | local |
| Lista de espera (`869f7axfq`, `869fakvt9`) | 7 | 6 | 1 (prioridad) | local |
| `869f7axh9` Promoción de categoría | 7 | 2 | 1 (umbral) | local |
| `869f2gtz8` AuditLog | 7 | 5 | 1 (diseño) | claude |
| `869f74u8c`, `869f6r6xv` Marca y theming en runtime | 7 | 6 | — | claude/local |
| `869f0v6vm`, `869f0w7r2`, `869f0w75h` Paleta y accesibilidad | 7 | 5 | 2 (diseño) | local tras diseño |
| `869f6r74n` App móvil | 7 | — | 1 | sin atomizar hasta planificarla |

Total previsto: ≈ 150 tareas atómicas y ≈ 23 decisiones.

### 7.3 Incongruencias encontradas en el tablero

| Tarea | Incongruencia | Arreglo al atomizar |
|---|---|---|
| `869d7evug` Crear cuenta AWS… | La cuenta existe desde el 23-nov (H-52) | Pasar a `done` con comentario (con tu OK) |
| `869d7echh` | El nombre dice `eu-south-2`; la descripción, `eu-west-1` | Descripción alineada con D-29 |
| `869f6r74n` App móvil | Dice PWA; el plan dice React Native (H-46) | Ajustar a H-46 |
| `869d7excz` | «Notificación Slack»: no hay Slack | Notificación por email o por GitHub |
| `869d7exff` | Incluye `REDSYS_KEY`, fuera del piloto | Lista de secretos del piloto |
| `869en8a17` | Habla de .NET 8 | .NET 10 |
| `869d7f5td`, `869d7f55z` | Rutas `src/ReservArte.API`, `ReservArte.Shared/` | `ReservArte-API/`, `ReservArte-Shared/` |
| `869d7f65a` | Pide `SendTemplatedEmailAsync` con plantillas de SES | `IEmailService` decide no usar plantillas del proveedor |
| `869d7f61y` | `IWhatsAppService.SendTemplateMessageAsync` y `{{locationAddress}}` | `IWhatsAppSender` (H-51); variables de `estado.md` |
| `869d7f58v` | El nombre dice `POST …/insite/init`; el cuerpo, `GET …/config` | Decidir uno al atomizar |

### 7.4 Primera tanda, ya en ClickUp

Creadas el 13-dic, con dependencias en `waiting_on` y un comentario en cada tarea original, que
queda como contenedor:

| Id | Tarea | Ejecutor | Espera a |
|---|---|---|---|
| `1an3cktfxva` | Normalizar el email en login, olvido, restablecimiento y fijación (backend) | local | — |
| `1an3cktfxwc` | Recortar los espacios del email (SPA) | local | — |
| `1an3cktfxwe` | ~~**Decisión:** token de los enlaces~~: **hash SHA-256** (H-55, 13-dic) | humano | — |
| `1an3cktfxwf` | ~~**Decisión:** qué hace «Confirmar asistencia»~~: **A** (H-54, 13-dic) | humano | — |
| `1an3cktfxwh` | `MessageTemplateRenderer` | local | — |
| `1an3cktfxwj` | Tokens de los enlaces: factoría y repositorio | local | decisión del hash |
| `1an3cktfxwm` | `Appointment.AttendanceConfirmedAt`, migración y los tres DTO de cita | claude | — |
| `1an3cktfxwn` | Envío de email en `ProcessDueAsync` | claude | renderer, tokens |
| `1an3cktfxwp` | Endpoints públicos de los enlaces | claude | decisiones, tokens, migración |
| `1an3cktfxwq` | Página `/cita/enlace` (SPA) | local | endpoints |
| `1an3cktfxwt` | Test de integración del flujo completo | local | envío, endpoints |
| `1an3cktfxwv` | Job de limpieza de tokens | local | tokens |
| `1an3cktfxzk` | Indicador de asistencia confirmada en la agenda (SPA, H-54) | local | migración |

Las cuatro primeras «local» sin dependencias (`1an3cktfxva`, `1an3cktfxwc`, `1an3cktfxwh` y, tras
tu decisión, `1an3cktfxwj`) son buenas candidatas para el piloto medido de la fase F3.

## 7.5 Cuánto de desatendido es esta propuesta

Respecto a la guía, la ejecución es **más** desatendida: verificación única, invariantes
mecánicas, DoD ejecutable, cola que respeta dependencias, contenedor sin secretos y PR con las
convenciones del proyecto. La preparación es **menos** desatendida: hay que atomizar antes de
ejecutar, las decisiones bloquean hasta que Guillermo contesta, Open Executive sale del bucle, la
cola para al primer fallo y hay una revisión por la mañana. Motivo: con un modelo de 30B, la
planificación automática es lo que más falla, y un PR malo cuesta más que atomizar.

**Propuestas para hacerla más desatendida (pendientes de decidir, 13-dic):**
1. **Atomizador automático:** Claude sin interacción (suscripción) atomiza de noche las tareas
   grandes con el formato de 7.1; Guillermo solo valida las atómicas nuevas y contesta decisiones.
2. **Decisiones técnicas con opción por defecto:** si no hay respuesta en N días, se aplica la
   recomendación de Claude y se registra en `decisiones.md`. Las de producto nunca.
3. **Escalado automático:** si el modelo local falla, la tarea pasa sola al ejecutor Claude.
4. **Fusión automática** de PR acotados: ejecutor local, diff pequeño, verificación y revisión
   aprobadas, sin migraciones, auth ni pagos. Cambia la regla actual de fusión manual.

Con 1 a 3, la atención de Guillermo se reduce a contestar decisiones de producto y fusionar.

## 8. Decisiones

### 8.1 Tomadas por Guillermo el 2026-12-13

| # | Decisión | Elección |
|---|---|---|
| 1 | Cola de trabajo | **ClickUp** |
| 3 | Open Executive | **Bajo demanda**, fuera del bucle del agente. Hecho el 13-dic: interfaz en `127.0.0.1:3001`; `plan.md`, `decisiones.md` y `estado.md` subidos con `~/ia-local/oe-sync-reservarte.sh`, que el hook «Stop» ejecuta en ReservArte; entrevista de configuración hecha por Guillermo. Guillermo decidió **no conectar Gmail ni Telegram** |
| 5 | Atomizador automático | **Sí, desde el principio** |
| 6 | Decisiones técnicas con opción por defecto | **Sí, a los 3 días y solo técnicas** |
| 7 | Escalado automático del modelo local a Claude | **Sí, con tope de tareas por noche** |
| 8 | Fusión automática de PR acotados a `develop` | **Sí, desde el principio** (cambia la regla de fusión manual de `CLAUDE.md`: va en F0, por PR) |
| 9 | Atomización del tablero | **Fases 5 y 6 ahora; el post-piloto al planificarlo** |
| 11 | Pausa del desarrollo del 11-nov | **Levantada** para la fábrica y la Fase 5 |

| 2 | Aislamiento del agente | **Implementación sin secretos ni internet**; restore y `npm ci` en el host, PostgreSQL desechable en la red interna, push y PR desde el host |
| 4 | Índice semántico | **Índice desde el principio** (Qdrant). Se reindexa lo que cambie **al terminar cada tarea y antes de empezar la siguiente**; la primera indexación completa puede tardar lo que haga falta. El mapa determinista se mantiene como apoyo barato |
| 10 | Orden de implantación | **B: la fábrica entera (F0 a F4) antes de tocar la Fase 5.** El piloto F3 se hace con tareas de bajo riesgo (deudas, tareas del harness, dependencias de la SPA); las tareas de la 5.6 esperan a F4 |

Open Executive revisado el 13-dic tras la configuración de Guillermo: perfil de empresa ReservArte,
propietario Guillermo, programador en marcha, interfaz en el 3001. El nivel de aprobaciones
(Careful) no se puede leer por la API sin sesión: lo confirma Guillermo en la interfaz.

### 8.2 Pendientes

Ninguna. Siguiente paso: F0, por PR (reglas del modo agente, fusión automática acotada en
`CLAUDE.md`, etiquetas de ClickUp).
