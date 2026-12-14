# Estado y traspaso entre equipos

> Lo actualiza Claude Code en cada punto de control (al empezar y al cerrar una tarea, con
> `/traspaso` y al cerrar un bloque) y lo sube enseguida para que el otro equipo lo vea. Mientras
> haya una rama en curso, se actualiza solo en esa rama. Corto: la historia va a `historial.md` y el
> orden a `plan.md`.

**Última actualización:** 2026-12-14 · Ubuntu (cierra F1c `1an3cktfy37` y con ella F1 de la fábrica local).

## Dónde estamos

- `develop` tras el PR #135 (`1an3cktfy37`, F1c: invariantes mecánicas; **F1 cerrada**), el PR #134 (`1an3cktfy36`, F1b: `scope-check.sh`, `repo-map.sh` y `AGENTE.md`), el PR #133 (`1an3cktfy35`, F1a: `scripts/verify.sh` y PostgreSQL externo en la integración), el PR #132 (ADR-042 de la fábrica local) y el PR #131 (`1an3cktfy0n`, F0 de la fábrica local). ClickUp por API REST con `clickup.mjs` desde el PR #130. Instrucciones de la IA de documentación en `AGENTS.md` desde el PR #129. Programación de recordatorios con Hangfire desde el PR #128. Esquema de recordatorios desde el PR #127. Configuración del centro en la SPA desde el PR #126. Configuración y zona horaria por centro en el backend desde el PR #125. Filtros de tenant cerrados desde el PR #124. Servicios desde el PR #123. Ficha de clienta completa desde el PR #122. Clientes desde el PR #121. Servicios del empleado desde el PR #120. Empleados desde el PR #119. CancelModal desde el PR #118. Listado de citas del personal desde el PR #117. Mis citas filtrada por la cuenta desde el PR #116. Pantalla de reserva desde el PR #115. API de reserva desde el PR #114 (H-44 y H-45). Listado de gestión desde el PR #113. Admin de Google en desarrollo desde el PR #112. Componentes base desde el PR #111. Contacto por anchos desde el PR #110. Mis citas y Contacto desde el PR #109. Navegación plana desde el PR #108. vue-i18n 11 desde el PR #107; Vitest desde el PR #106; rutas relativas y
  proxy de Vite desde el PR #105;
  prueba de alergia desde el PR #104; historial de la clienta desde el PR #103; API de citas desde el PR #101; tests de cancelación y aislamiento desde el #102. Build sin avisos desde el PR #100. Envelope en model binding, 404 y 405
  desde el PR #97; manejador global de excepciones desde el PR #96, mapa único de errores desde el PR #95; contratos HTTP desde el PR #94. Tests de integración
  con PostgreSQL real desde el PR #93; base de datos en PostgreSQL 18 desde el PR #92. Sin ramas de
  trabajo abiertas.
- Batería: unit backend **669/669**; unit frontend **254/254** (Vitest, en el CI); integración **202/202** (Testcontainers, en el CI desde el PR #93; necesitan
  Docker en marcha); E2E **270/270** (5-oct, PR #126). Reejecutada íntegra en **los dos equipos** contra PostgreSQL el
  2026-09-29; unit e integración, de nuevo en el Mac el 30-sep y en Ubuntu el 13-dic (E2E sin reejecutar: la SPA no ha
  cambiado).
- **Backend en .NET 10 LTS** desde el PR #86 (`869f6r5ca`); AwesomeAssertions desde el #89. **Sin dependencias de pago.** **Hay CI:** «Backend CI / build-test-format» y
  «Frontend CI / lint-build» en cada PR a `develop`/`main` y en cada push a `develop`.
  En `main` los dos son obligatorios, también para admins (`869f6r4t8`); `develop`, sin protección.
- Bloque **Sistema de Citas** `869d7edau` **cerrado el 30-sep** (9 subtareas en `shipped`; prompt
  `prompts/2026-09-30-citas.md` entregado). **CRUD Servicios** `869d7ed7v`, cerrado el 25-sep.
- Avance estimado (recalculado el 2-oct, `plan.md` → «Previsión»): MVP ≈ 70 % (backend ≈ 66 %,
  frontend ≈ 75 %); proyecto completo (fases 1-3) ≈ 35 %. **Fases 3 y 4 cerradas** (1 y 2-oct).
- Guillermo aprobó el 2026-09-24 todas las recomendaciones de la auditoría. El 2026-09-25 se crearon
  45 tareas y subtareas en ClickUp con 21 dependencias, y el orden propuesto está en `plan.md`
  (se confirma en la re-planificación, `869f6r4ec`).

## Tarea en curso

**Ninguna.** F1 de la fábrica local **cerrada** el 14-dic; pendiente el cierre de fase (prompt de
documentación de F1) y elegir la siguiente con Guillermo.

Último cierre: `1an3cktfy37` **Fábrica local F1c** (PR #135, 14-dic, Ubuntu): regla de ESLint de
theming, `check-schema.sh`, `ArchitectureTests` y licencias con script propio; todo en `verify.sh`
(12 pasos) y en el CI. Batería: unit backend 669/669, integración 202/202, Vitest 254/254.
**Decisión pendiente:** vulnerabilidades nuevas de Identity 10.0.12 (GHSA-fq9x-gv3c-8fxr, alta).

Anterior: `1an3cktfy36` **Fábrica local F1b** (PR #134, 14-dic, Ubuntu): `scripts/scope-check.sh`
(lee las rutas permitidas de la descripción de ClickUp), `scripts/repo-map.sh` (674 líneas, 2,5 s) y
`.claude/agente/AGENTE.md`, que en modo agente manda sobre `CLAUDE.md`.

Cierre anterior: `1an3cktfy35` **Fábrica local F1a** (PR #133, 13-dic, Ubuntu): `scripts/verify.sh`
como punto único de verificación (lo mismo que el CI) y `RESERVARTE_TEST_PG` en `ApiFactory`
(base temporal en un PostgreSQL externo, sin Docker). Batería sin cambios. El SDK de .NET de Ubuntu
aborta a veces con «Internal CLR error»: `verify.sh` lo reintenta una vez.

Antes: `1an3cktfy0n` **Fábrica local F0** (PR #131, 13-dic, Ubuntu; H-56): sección
«Fábrica local» en `CLAUDE.md`, reglas en `.claude/rules/fabrica.md` (fusión automática acotada a
`develop`), etiquetas en `clickup.mjs` y en los cinco espacios de ClickUp, plantilla de tarea atómica
y tres equipos. ADR-042 y vol. 3 §10.1.3 aplicados por la IA de documentación (PR #132).
F1, el harness en el repo (≈ 16 h, nueve pasos por PR; `fabrica-local.md` §6), en marcha desde
F1a. Las subtareas de la 5.6 están atomizadas y etiquetadas por ejecutor, sin
`agente-listo`: esperan a F4 (orden B).

Cierre anterior: `1an3cktd7bt`, ClickUp por API REST (PR #130, 1-dic, Windows; H-53).

Sesión anterior: **cerrada el 6-oct** (Mac), tras la 5.5 `869d7f5zq` (PR #128). En esa sesión se
cerraron 5.2 (PR #125), 5.3 (PR #126), 5.4 (PR #127) y 5.5 (PR #128). El bloque `869d7edh9` sigue
abierto (quedan 5.6, 5.7 y 5.8). Propuesta abierta para la próxima sesión, **pendiente del OK de
Guillermo**:
- **A (recomendada):** 5.6 `869d7f61y` envío por canal, ≈ 4 h. El envío entra en
  `ReminderService.ProcessDueAsync`, donde hoy el aviso queda `pending` («listo para enviar»): componer
  el email desde la plantilla (variables `{{customerName}}`, `{{appointmentDate}}`,
  `{{appointmentTime}}`, `{{employeeName}}`, `{{organizationName}}`) con `IEmailService` (a fichero en
  desarrollo) y marcar el `ReminderLog` como `sent` o `failed`. **Dos decisiones que Guillermo no ha
  contestado todavía:**
  1. WhatsApp: decidido el 11-nov (H-51); ya no queda `failed` por «canal no disponible».
  2. Enlaces de confirmar y cancelar (`ConfirmationToken`, 48 h): el endpoint público que los atiende
     no está en ninguna tarea. Propuesta: fuera de la 5.6, con una subtarea en backlog para el endpoint
     y los enlaces, donde se decide también si el token se guarda en claro o como hash.
- **B:** 5.7 `869d7f65a` email con SES y plantilla HTML, ≈ 6 h; el envío real no se puede probar sin
  la cuenta de SES (`869d7exmk`, trámite de Guillermo en AWS).
- **C:** 6.1 + 6.2 + 6.3 (sesión renovable, rol tras recargar y guards por rol), ≈ 20 h; antes, DP-04.
- Para la 5.6: decidir si el token de confirmación se guarda en claro o como hash.
- Subtarea en backlog `869fc1a48`: recordatorio por email en la pantalla de Configuración, tras 5.8.
Deuda de la foto del empleado: `869faz11u` (subtarea de `869d7ee5t`).
Nota de entorno: la shell de Claude Code puede heredar un Node antiguo del arranque de la sesión;
si `node -v` no es la 24 más reciente, lanzar con `PATH=~/.nvm/versions/node/v24.21.0/bin:$PATH`.

## Los dos equipos en PostgreSQL (2026-09-29)

El traspaso al Windows de la opción C está **cumplido**: `869f8pmpn` cerrada y los dos equipos corren
PostgreSQL 18. Detalle y evidencia en `historial.md`. Lo que quedaba de esa lista y sigue pendiente:

1. ~~Prompt de cimientos de la API~~: **aplicado** el 29-sep (ADR-031, tests con PostgreSQL, que
   sustituye a ADR-016; ADR-032, plataforma D-29; vol. 1, 2 y 3 en 1.2; estrategia de testing 1.1).
   ADR enlazados desde `decisiones.md`; advertencias revisadas y llevadas al acumulado de abajo.
   **Commit de la documentación: lo hace Guillermo** (como en la Fase 1).
2. ~~`869f8pmq4`~~: prompt **aplicado** el 29-sep (ADR-033 del motor; vol. 1, 2 y 3 en 1.3). ADR-033
   enlazado desde D-28 y H-37; advertencias revisadas. **Commit de la documentación: Guillermo.**
3. Después, `/siguiente`: la Fase 3 empieza con `869d7f519` (endpoints de citas).

Notas de entorno del Windows, por si hacen falta: en Git Bash, `MSYS_NO_PATHCONV=1` delante de
`docker exec` con rutas del contenedor; no usar `TMP` ni `TEMP` como nombres de variable; si WAHA
ocupa el 3000, `docker stop waha-waha-1` antes de la SPA. Los E2E arrancan la SPA por su cuenta
(`webServer` de Playwright) pero **no** la API: hay que tenerla en marcha en 5555.

## Qué toca (oleada hasta el 6-nov, fechas en ClickUp)

- Fases 0 y 1 **cerradas** el 28-sep: CI con checks obligatorios en `main`, .NET 10 LTS y sin
  dependencias de pago (MediatR fuera, Mapperly, AwesomeAssertions).
- Documentación de la Fase 1 **aplicada** (commit `b9ec48d`): ADR-001 a ADR-030 en
  `Documentation/adr/`, enlazados desde `decisiones.md`; advertencias de la IA revisadas.
- Fase 2 (cimientos de la API): ~~`869f6r5jf`~~ (PR #90) → **migración a PostgreSQL** (D-28, épica
  `869f8pm99`, análisis en `analisis-postgresql.md`): ~~`869f8pmnm` fechas en UTC~~ (PR #91) →
  ~~`869f8pmpa` cambio del motor~~ (PR #92) → ~~`869f6r5ng` Testcontainers sobre PostgreSQL~~ (PR #93)
  → ~~`869f8pmpn` Windows~~ (cerrada, fix en PR #98) → `869f8pmq4` documentación → ~~`869f2gh37`~~ (PR #94) → ~~`869f6r81n` mapa de errores~~ (PR #95) → ~~`869f74u70` manejador global~~ (PR #96) → ~~`869f1k17q` 400 de model binding~~ (PR #97) → ~~`869f6r4ww` plataforma de producción~~ (D-29).
- Bloques `869f6r5r2` (cimientos de la API) y `869f8pm99` (migración a PostgreSQL) **cerrados** el
  29-sep: **Fase 2 terminada** (falta aplicar el prompt de PostgreSQL). Plataforma decidida el 29-sep (`869f6r4ww`,
  D-29): AWS simplificado en `eu-south-2`, ≈ 35 €/mes; Fargate + ALB como vía de escalado.
- Fase 3 **cerrada** el 1-oct (backend y frontend de la agenda) y Fase 4 **cerrada** el 2-oct (gestión de
  empleados, clientes y servicios). Demo a More Than Brows pendiente de fecha.
- Previsión del MVP piloto (2-oct, cierre de la Fase 4): optimista finales de octubre de 2026;
  **probable, hacia el 20 de noviembre de 2026**; pesimista, hacia el 4 de diciembre. Detalle en `plan.md` → «Previsión».

## Espera a Guillermo

- **Token de ClickUp:** en el equipo Linux (Ubuntu, 13-dic) ya está en
  `~/.config/reservarte/clickup-token` (permisos 600), con Node 24 por nvm; `clickup.mjs lists`
  responde. Falta guardarlo en los otros dos equipos: `setx CLICKUP_TOKEN "pk_..."` en Windows
  (reiniciar Claude Code) y `export CLICKUP_TOKEN=...` en `~/.zshrc` en el Mac, o el mismo fichero.
  Si no se regeneró tras pegarse en el chat el 1-dic, regenerarlo y guardarlo en los tres.

- **WhatsApp (H-51, 11-nov):** WAHA y Cloud API de Meta implementados los dos, con conmutador **por
  organización** y modal de riesgo al elegir WAHA. Tareas creadas en backlog: `869fprgd8` (backend,
  subtarea de `869d7edh9`), `869fprgdd` y `869fprgdh` (lista Frontend, sin padre). Guillermo dio el OK
  a empezar por la 5.6 y decidió el 11-nov que **los enlaces de confirmar y cancelar van dentro** de
  ella (≈ 13 h en total). **La pausa del 11-nov se levantó el 13-dic** para montar la fábrica local (H-56, `fabrica-local.md`):
  primero la fábrica entera (F0 a F4) y después la Fase 5 a través de ella; siguiente paso, F0 por PR. Antes, el desarrollo estaba en pausa por decisión de Guillermo
  (11-nov), que asume el coste inicial de AWS y quiere montar primero la cuenta de AWS y el dominio
  (`869f6r785`), guiado por Claude paso a paso. **Cuenta de AWS montada el 23-nov** (H-52; detalle
  en `historial.md`): titular, Guillermo como persona física; Organizations con la cuenta personal
  como administración y la cuenta miembro ReservArte; Identity Center en `eu-south-2` con MFA; se
  entra siempre por el portal de acceso con `guillermo`, nunca como raíz. **Falta el dominio:**
  nombre y registrador, sin contestar. No hay rama abierta.
  Trámite de Guillermo para probar Meta de verdad: app de desarrollador en Meta con número de pruebas.

- **Elegir la siguiente tarea** (A, B o C de «Tarea en curso») y, si es la A, contestar sus dos
  decisiones (WhatsApp y enlaces de confirmar y cancelar).
- **Demo a More Than Brows:** ya se puede enseñar agenda, reserva y gestión completa; fijar fecha (Claude
  prepara el guion si se pide).
- Opcional: un test que vigile que `EnterSystemScope` solo se usa en el seeder y en los jobs.

- **Probar el login con Google de `takervare@gmail.com`** (Admin desde el PR #112): debe ver el
  Área de administración en «Mi cuenta».

- **Secreto antiguo de Google:** los dos equipos ya usan el nuevo (Windows puesto el 29-sep). Si en la
  consola de Google sigue existiendo el antiguo, se puede borrar.

- Guardar las instrucciones nuevas del proyecto de claude.ai (texto entregado el 2026-09-25).
- Trámites externos (`869f6r4nz`): primero dominio (`869f6r785`), RGPD y EIPD (`869f6r7b3`) y
  textos legales (`869f6r7e7`).

## Pendiente menor

- ClickUp al día el 30-sep: cierres de la migración (`869f8pmpn`, `869f8pmq4` publish, épica
  `869f8pm99`), de la opción B (`869f8ewx5`, `869f8hpfj`) y de citas (`869d7f519`, `869d7f53r`,
  `869f2gn91`), con comentarios; deuda `869f9cu2x` (prueba de alergia) creada; Infra renombrada por
  D-29 (`869d7evyq`, `869d7echh`, `869d7exag`).
- `869d7f519`: DELETE = baja lógica y `/cancel` sin penalización, **confirmado por Guillermo el 30-sep**
  (la descripción de ClickUp decía DELETE = cancelar).
- **Mac:** al arrancar la API en Development, Hangfire crea el esquema `hangfire` en la base
  `reservarte` (además de aplicar las migraciones pendientes y de sembrar la configuración y el
  recordatorio por defecto del piloto). En el Mac aún no se ha arrancado; en el Windows, hecho el 11-nov.

## Decisiones pendientes (plantéalas cuando salte su disparador)

- DP-01 resuelta el 2026-09-29 (D-29): AWS simplificado (EC2 + RDS PostgreSQL 18) en `eu-south-2`;
  la arquitectura del vol. 1 (Fargate + ALB) queda como vía de escalado.
- DP-06 resuelta el 2026-09-29 (H-37): mayúsculas en la aplicación, PascalCase, PostgreSQL 18,
  Hangfire en la Fase 5. Tareas de ClickUp que nombraban SQL Server, ya ajustadas.
- DP-02 Librería de gráficas (propuesta: vue-chartjs) → al llegar al dashboard.
- (DP-03 resuelta el 2026-09-28: AwesomeAssertions, H-35.)
- Resto en `decisiones.md` → «Pendientes».

## Documentación acumulada para el próximo prompt

- Prompt de la Fase 4 **aplicado** el 2-oct (commit `420b20c`, ADR-041 enlazado desde H-47).
  Advertencias revisadas con el código (todas válidas); para el próximo prompt:
  - Vol. 1 §3.1.4 y vol. 2 §9.8: el precio de la cita es `BasePrice` + ajuste de la variación
    (`AppointmentBookingService`); las tarifas por nivel (`ServicePricing`) están diseñadas pero **no se
    aplican** hasta que la empleada tenga nivel. Quitar «Precio para empleados junior/senior/experto» y
    «las tarifas por nivel lo sustituyen» como comportamiento actual.
  - Vol. 1 §3.1.3: tarjetas guardadas, fidelización y lista blanca, marcarlas como post-piloto (Fase 7).
  - Vol. 2 §9.7: dice que falta `GET /customers/{id}/history`; existe desde `869f2gn91` (vol. 1 §5.1).
  - Vol. 1 §5.2: al quitar el DDL se perdió el **diseño objetivo de `organization_settings`** (umbral de
    cancelación, zona horaria, moneda, no-shows, reserva pública…). Recuperarlo como lista de campos,
    sin DDL, marcado «diseño objetivo» (llega con `869f74u7y`, paso 5.2). Está en
    `git show 420b20c^:Documentation/reservarte-memoria-1-analisis.md`.
  - Análisis de pantallas, árbol: quedan vistas de calendario y pasos del wizard que no existen.
    `Project-Init/Scripts de instalación.md` sigue creando `AppointmentWizard` (líneas 132 y 167).
  - Vol. 3: menciones a SQL Server en los PR #36 y #53.
  - Registros de estado en §3.1.2-§3.1.4 y en el mes 2 del vol. 3: se limpian al tocarlos.
- De `869f74u7y` (5.2): vol. 1 §5.1 (`GET|PUT /api/v1/organization/settings`) y §5.2 (tabla real
  `OrganizationSettings`; el resto de campos, como diseño objetivo); vol. 2 (zona horaria por centro
  con `IBusinessClock`; sin fila, valores por defecto); ADR-019 (D-19) y H-18: la zona fija ya no
  existe en el backend; H-48 sin ADR todavía. También lo de `869f6r5vy` (vol. 2: filtros cerrados y
  ámbito de sistema, y el ADR de los query filters).
- De `869f6r71x` (5.3): vol. 1 §5.1 (la lectura de la configuración es de cualquier rol autenticado),
  análisis de pantallas (Configuración del centro: `/configuracion`, solo Admin y Manager en el menú)
  y vol. 2 (la SPA toma la zona de `organizationStore`; ya no hay zona fija).
- De `869d7f5wx` (5.4): vol. 1 §5.2 (las cuatro tablas reales de recordatorios y su ERD; claves
  `int`, un envío por canal) y vol. 2 (esquema de recordatorios e idempotencia del envío); H-49 sin
  ADR todavía.
- De `1an3cktfy35` (F1a): vol. 2 o estrategia de testing (`scripts/verify.sh` como verificación
  única y `RESERVARTE_TEST_PG` como alternativa a Testcontainers). Va en el prompt de la fábrica, al
  cerrar F1.
- De `1an3cktfy37` (F1c): estrategia de testing y vol. 2 (regla de theming, tests de arquitectura,
  comprobación del esquema y de licencias en el CI; `licenses-allowed.json` como política). Mismo prompt.
- De `1an3cktfy36` (F1b): vol. 3 §10.1.3 o ADR-042 (`scope-check.sh` y sus reglas de tests,
  `repo-map.sh` y el modo agente con `AGENTE.md`). Mismo prompt, al cerrar F1.
- De `869d7f5zq` (5.5): vol. 2 (cola de trabajos con Hangfire, programación de recordatorios y por
  qué el job vuelve a comprobar la cita; esquema `hangfire` fuera de las migraciones), vol. 1 §5.1
  (sección `Hangfire` de la configuración) y ADR para H-50 (ADR-033 dejaba Hangfire para la Fase 5).
- `appsettings.Production.json` fija `Serilog:Region` en `eu-west-1`; con D-29 es `eu-south-2`. Se
  corrige al montar la infraestructura (Fase 6).
- Vol. 3, meses 1-2 y checklist §12.2 con PRs y recuentos: se limpian al tocarlos (no reescribir
  historia de golpe).
- Falsos positivos ya revisados (no reabrir): `AspNet.Security.OAuth.Apple` 10.0.0 tiene numeración
  propia; ADR-032 cita los 133 € como presupuesto antiguo; ADR-021 sigue «pendiente» porque no se
  reescribe.

## Equipos

- **Mac:** PostgreSQL desde el 2026-09-29 (`reservarte-pg`, base `reservarte`); la base de
  desarrollo tiene pendientes `AddAppointmentCreatedBy`, `AddCustomerLastAllergyTest`, `AddOrganizationSettings` y `AddReminders` (se aplican al
  arrancar la API en Development);
  `reservarte-sql`, su volumen y el secreto `SqlServerLegacy`, retirados el 2026-09-29;
  `guille@svalero.com` ya no tiene 2FA. 25 ramas locales fusionadas, borrables con `git branch -d`.
- **Windows:** PostgreSQL desde el 2026-09-29 (`reservarte-pg`, PostgreSQL 18.6, base `reservarte`);
  SDK .NET 10 (`10.0.403`) y `dotnet-ef` 10.0.12; Node 24.22.2; `reservarte-sql` y su volumen,
  retirados. 31 ramas locales fusionadas, borrables con `git branch -d`. **Puesto a punto el 11-nov:**
  puertos 5432 y 5555 excluidos de forma persistente de los rangos de WinNAT (`netsh int ipv4 add
  excludedportrange`, con WinNAT parado); base de desarrollo con las 6 migraciones (hasta
  `AddReminders`), esquema `hangfire`, configuración del piloto y ficha de empleado de
  `guille@svalero.com`; `.env` de la SPA sin `VITE_API_BASE_URL` ni `VITE_APP_URL`.
- **Ubuntu** (tercer equipo, Ubuntu 26.04, **alta el 2026-12-13**): SDK .NET 10 **de Microsoft**
  (`10.0.405` en `~/.dotnet` con `dotnet-install.sh`, desde el 14-dic, `1an3cktfy42`; el de apt, que
  abortaba con «Internal CLR error», desinstalado). `~/.dotnet` va primero en el `PATH` de `~/.bashrc`,
  `~/.local/bin/dotnet` enlaza al SDK para shells de login y `DOTNET_ROOT` está en `~/.profile` y
  `~/.bashrc`. Un proceso sin perfil (cron, systemd, el orquestador) debe fijar
  `DOTNET_ROOT=$HOME/.dotnet` y el `PATH` él mismo. `dotnet-ef` 10.0.12; Node 24.24.0 por nvm;
  Docker 29.1.3 sin sudo; `gh` con sesión de TakerVare; git como `takervare`. `reservarte-pg`
  (PostgreSQL 18.7) creado desde cero: las 6 migraciones (hasta `AddReminders`), esquema `hangfire`
  y solo lo que siembra `DevSeeder` (sin `seed_demo` ni los datos del Mac). User Secrets copiados
  del Mac (JWT, Google, Meta y la cadena de conexión, con la misma contraseña). Token de ClickUp en
  `~/.config/reservarte/clickup-token`. Playwright con Chromium, Firefox y WebKit. Sin `.env` local
  (vale `.env.development`). Verificado el 13-dic: unit backend 661/661, integración 202/202, unit
  frontend 238/238, lint y build, login de `guille@svalero.com` contra la API; E2E sin lanzar.
  El puerto 3000 queda libre para la SPA: la interfaz de Open Executive se movió al 3001 el 13-dic.
