# Estado y traspaso entre equipos

> Lo actualiza Claude Code en cada punto de control (al empezar y al cerrar una tarea, con
> `/traspaso` y al cerrar un bloque) y lo sube enseguida para que el otro equipo lo vea. Mientras
> haya una rama en curso, se actualiza solo en esa rama. Corto: la historia va a `historial.md` y el
> orden a `plan.md`.

**Última actualización:** 2026-12-17, 09:25 · Ubuntu (fábrica y desarrollo en pausa).

## Dónde estamos

- `develop` tras el PR #189 (`1an3cktg5xg`, Data Protection), los PR de la fábrica del 16-dic (#164 a #188) y el PR #146 (PR #138 a #146: piloto F3 de la fábrica), el PR #137 (tests de `uiStore`, **primer PR de la fábrica local**), el PR #136 (`1an3cktfzr7`, ASP.NET Core y EF Core 10.0.16, parche de seguridad), el PR #135 (`1an3cktfy37`, F1c: invariantes mecánicas; **F1 cerrada**), el PR #134 (`1an3cktfy36`, F1b: `scope-check.sh`, `repo-map.sh` y `AGENTE.md`), el PR #133 (`1an3cktfy35`, F1a: `scripts/verify.sh` y PostgreSQL externo en la integración), el PR #132 (ADR-042 de la fábrica local) y el PR #131 (`1an3cktfy0n`, F0 de la fábrica local). ClickUp por API REST con `clickup.mjs` desde el PR #130. Instrucciones de la IA de documentación en `AGENTS.md` desde el PR #129. Programación de recordatorios con Hangfire desde el PR #128. Esquema de recordatorios desde el PR #127. Configuración del centro en la SPA desde el PR #126. Configuración y zona horaria por centro en el backend desde el PR #125. Filtros de tenant cerrados desde el PR #124. Servicios desde el PR #123. Ficha de clienta completa desde el PR #122. Clientes desde el PR #121. Servicios del empleado desde el PR #120. Empleados desde el PR #119. CancelModal desde el PR #118. Listado de citas del personal desde el PR #117. Mis citas filtrada por la cuenta desde el PR #116. Pantalla de reserva desde el PR #115. API de reserva desde el PR #114 (H-44 y H-45). Listado de gestión desde el PR #113. Admin de Google en desarrollo desde el PR #112. Componentes base desde el PR #111. Contacto por anchos desde el PR #110. Mis citas y Contacto desde el PR #109. Navegación plana desde el PR #108. vue-i18n 11 desde el PR #107; Vitest desde el PR #106; rutas relativas y
  proxy de Vite desde el PR #105;
  prueba de alergia desde el PR #104; historial de la clienta desde el PR #103; API de citas desde el PR #101; tests de cancelación y aislamiento desde el #102. Build sin avisos desde el PR #100. Envelope en model binding, 404 y 405
  desde el PR #97; manejador global de excepciones desde el PR #96, mapa único de errores desde el PR #95; contratos HTTP desde el PR #94. Tests de integración
  con PostgreSQL real desde el PR #93; base de datos en PostgreSQL 18 desde el PR #92. Sin ramas de
  trabajo abiertas.
- Batería: unit backend **829/829**; integración **269/269** (16-dic, PR #189); unit frontend **258/258** (Vitest, en el CI); integración **202/202** (Testcontainers, en el CI desde el PR #93; necesitan
  Docker en marcha); E2E **270/270** (5-oct, PR #126). Reejecutada íntegra en **los dos equipos** contra PostgreSQL el
  2026-09-29; unit e integración, de nuevo en el Mac el 30-sep y en Ubuntu el 13-dic (E2E sin reejecutar: la SPA no ha
  cambiado).
- **Backend en .NET 10 LTS** desde el PR #86 (`869f6r5ca`); AwesomeAssertions desde el #89. **Sin dependencias de pago.** **Hay CI:** «Backend CI / build-test-format» y
  «Frontend CI / lint-build» en cada PR a `develop`/`main` y en cada push a `develop`.
  En `main` los dos son obligatorios, también para admins (`869f6r4t8`); `develop`, sin protección.
- Bloque **Sistema de Citas** `869d7edau` **cerrado el 30-sep** (9 subtareas en `shipped`; prompt
  `prompts/2026-09-30-citas.md` entregado). **CRUD Servicios** `869d7ed7v`, cerrado el 25-sep.
- Avance estimado (recalculado el 14-dic al cerrar F1, `plan.md` → «Previsión»): MVP ≈ 74 % (backend ≈ 72 %,
  frontend ≈ 77 %); proyecto ≈ 36 %. MVP piloto: probable **principios de febrero de 2027** (optimista
  mediados de enero, pesimista finales de febrero); la previsión del 2-oct se perdió por la pausa del
  11-nov y la fábrica (H-56).
- Guillermo aprobó el 2026-09-24 todas las recomendaciones de la auditoría. El 2026-09-25 se crearon
  45 tareas y subtareas en ClickUp con 21 dependencias, y el orden propuesto está en `plan.md`
  (se confirma en la re-planificación, `869f6r4ec`).
- **F5b cerrada (16-dic; ia-local#11 y PR #163): la fábrica trabaja 24 h.** Servicio de usuario `agente-fabrica.service` activo y habilitado (linger activo; **cron retirado**): vueltas de 3 tareas, tope diario de 4 con Claude como ejecutor y de 12 revisiones de Opus, perfil único 128k × 1, salud y resumen diarios a las 06:00 (`~/ia-local/agente/logs/resumen-ultimo.md`), log en `fabrica.log`. Pausa: `touch ~/ia-local/agente/PAUSA`. La cola manual del 16-dic (00:00, `xwm` primero) sigue y el servicio la releva al terminar. Arreglo del instalador en ia-local#12.
- **F5a cerrada (15-dic, noche; ia-local#10 y PR #162):** tests de Claude protegidos, Qwen3.8 implementa, Qwen3.6 revisa y corrige, Opus revisa al final con tope de 12 al día (después, Sonnet; `~/ia-local/agente/logs/cuota-claude.tsv`) y cerrojo de máquina (`con-maquina.sh`). `~/ia-local` al día en `main`. **El cron sigue pausado hasta el OK de Guillermo**; la primera tarea que cogería es `1an3cktfxwm`.
- **En curso (15-dic, Ubuntu): F5 de la fábrica (H-69).** F5a `1an3cktgvde` (flujo en cuatro fases: tests de Claude, Qwen3.8 implementa, Qwen3.6 revisa y corrige, revisión final con Opus vigilando la cuota) y F5c `1an3cktgvdg` (re-atomizar todo con tests), las dos `in progress`; F5b `1an3cktgvdf` (24 h, perfil único y servicio) espera a F5a. F4c, cerrada y absorbida por F5c. **Bloqueos que necesitan a Guillermo: `.claude/contexto/bloqueos.md`.** Modelos en Ollama: `qwen3.8-q6:27b` (GGUF de unsloth con el renderer oficial) y `qwen3.6:27b-coding`; Ollama en perfil de noche. ia-local#9 (`--minutos-intento`) abierto.
- **También en curso:** `869d7exqg`, salida del sandbox de SES (sin rama): **cerrada el 17-dic**: concedida (50.000/24 h) y correo de prueba recibido en la bandeja de entrada (B-01 resuelto). Web comercial
  `1an3cktg9w0` **cerrada** (PR #154): https://masquecitas.com en S3 + CloudFront `E31SBDJJ4TSVEO`; republicar con
  `AWS_PROFILE=reservarte bash web-comercial/desplegar.sh`. CLI de AWS 2.44.0 en el Ubuntu (perfil SSO `reservarte`;
  por SSH, `aws sso login --profile reservarte --use-device-code`). F4b: PR #153 e ia-local#7 **fusionados**; sigue
  `in progress` hasta usar `/revisar-agente` el 16-dic (después, su entrada en `historial.md`).

## Tarea en curso

**19-dic, 02:20 (Ubuntu): fábrica en marcha.** Fusionados por Guillermo #219 (`869fpqh6n`, dependencias: `npm ci` en cada
equipo), #220 (`5zm`), #221 (`c93`) y #222 (`can`). La API del área de usuario va por el ejecutor local con tests protegidos:
`c94` → `c95` → `c96` (cada una espera a que se fusione la anterior, `fusion-manual`); las pantallas `c98`, `c99`, `c9a` y
`c9b` con Claude. Pendiente: `1an3ckthe1j` (zod 4, en sesión, sin `agente-listo`).

**Ninguna en sesión. Fábrica REANUDADA el 17-dic por la noche** (estuvo en pausa desde las 09:21; pausa: `touch ~/ia-local/agente/PAUSA`).
**Área de usuario (H-71) atomizada el 17-dic, todo con `agente-listo`:** API `1an3ckthc93`-`c96` (perfil, contraseña, consentimientos,
supresión por email al centro; Claude, `fusion-manual`, en cadena) y SPA `1an3ckthc97` (`account.api.ts`, local con tests de Claude:
16 + tipos, 19/19 mutaciones, `verify.sh frontend` OK), `c98` Mis datos, `c99` contraseña, `c9a` 2FA con QR (`qrcode` 1.5.4, MIT) y
`c9b` Privacidad (Claude). Como las de la API llevan `fusion-manual` y van en cadena, cada una espera a que Guillermo fusione la anterior.
**Noche del 17 al 18-dic: Guillermo delega en Claude la revisión y fusión a `develop` de los PR de la fábrica que esperan fusión
manual** (para no atascar la cadena); los que no estén bien vuelven a la fábrica con «Correcciones de la revisión». **CRUD de
categorías** `1an3ckthc8d` dividida: `1an3ckthcam` (`categories.api.ts`, local con tests de Claude: 9 + tipos, 13/13 mutaciones) y
`1an3ckthcan` (pantalla `/categorias` y entrada en el Área de administración, Claude), con `agente-listo`. #209 (`5zj`) fusionado.
**Balance de la noche del 17 al 18-dic (revisión delegada):** fusionados solos #210 (`c97`), #211 (`cam`), #212 (`5xy`) y #215
(`5xz`, segunda versión); fusionados por Claude tras revisión y CI verde #214 (`5yb`, límites; aviso en `869f74u8w`: la IP real es
imprescindible antes de producción), #216 (`5yd`) y #217 (`5ye`; los dos `BadRequest` que quedan, anotados en `869en8a17`). #213
(`5xz`, primera versión) cerrado: un guardado fallido de Meta cerraba el formulario (corregido en #215). `5zk` falló por alcance
(error de la atomización: `authStore.spec.ts` sin ruta explícita), corregido y rehecho: **#218 espera a Guillermo**, revisado y con CI
verde; antes de fusionarlo, probar a mano el login con Google (pasos en el comentario del PR). Tope de Claude del 18-dic agotado a
las 03:12: la cadena de la API del área de usuario (`c93`…) y la pantalla de categorías (`can`) empiezan el 19-dic a las 00:00.
#202, #206 y #207, fusionados el 17-dic; #202 probado a mano por Guillermo
en el Ubuntu (17-dic): con sesión, recargar la conserva; tras cerrarla, recargar no la recupera.

Último cierre: `1an3cktg5xg` **Data Protection e `ISecretProtector`** (PR #189, 16-dic, Ubuntu): claves en la tabla del
sistema `DataProtectionKeys` (H-62), `ISecretProtector` con propósito `ReservArte.WhatsApp.v1`, paquete
`Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` 10.0.16 (MIT). Batería: unit **829/829**, integración **269/269**.
Desbloquea `5xm` y `5xq` (F5c: tests de Claude, `ejecutor-local`, `fusion-manual`; las coge la fábrica). Deuda
`1an3ckth1p5`: cifrar las claves en reposo antes de producción (KMS o certificado; Fase 6). La base de desarrollo
`reservarte` del Ubuntu ya tiene `AddDataProtectionKeys` (aplicada por error en la verificación; Guillermo la da por buena).
**GPU de la fábrica, causa raíz arreglada (16-dic, ia-local#16):** `ollama` pide las GPU por CDI; probado con un `sudo systemctl daemon-reload` real (testigo antiguo pierde las GPU, `ollama` las conserva al 100 %). `gpu.sh` (#15) queda de red. `5xm` hecha por Qwen a la primera (PR #190, fusionado).
**F5c en curso (16-dic, noche):** WhatsApp backend hecho por la fábrica (PR #190 a #193 y #195). **Auth 6.1-6.3 publicada
entera** (`5zd`-`5zm`, `ejecutor-local` y `fusion-manual`; detalle en `historial.md`): #194, #196 y #197 (`5zf`, logout)
fusionados. Orden: `5zf` y `5zj` → `5zk` → `5zm`. **Al fusionar `5zk`, probar a mano el login con
Google**; `5zm` cambia una línea en 10 specs E2E (listadas en la tarea). `5zg` (PR #198) y deuda de WAHA `1an3ckth3vv` (H-70, PR #199)
fusionados tras revisión de Claude. **Pendiente en cada equipo: User Secrets** `WhatsApp:Waha:Servers:<id del piloto>:BaseUrl`
y `:ApiKey` (quitar `WhatsApp:Waha:BaseUrl` y `ApiKey`). Deuda nueva `1an3ckth5ae`: retirar la columna `WahaSession` (migración).
SPA de WhatsApp: `5xw` con tests (16-dic, 16/16 mutaciones; `ejecutor-local`); `5xx` y `5xy` (`ejecutor-claude`)
ajustadas a H-70 (centro sin servidor de WAHA). **17-dic, revisión de los PR de la noche:** `5xw` (#201) y `5xx` (#203) fusionados solos. **Esperan a Guillermo, revisados y fusionables:**
#202 (`5zh`; título a `feat(auth)` y probar a mano recargar con sesión y tras cerrarla), #206 (`5ya`) y #207 (`5yc`). #204 (`5xy`), #205 (`5xz`) y
#208 (`5yd`) cerrados sin fusionar por fallos reales de la revisión final; añadidos a sus tareas («Correcciones de la revisión»), de vuelta en
`backlog` con `agente-listo` (tope de Claude agotado el 17-dic: se rehacen desde el 18-dic). El de `5xz` venía del reparto de `5xx`: elegir Meta
sin credenciales guardadas daba 400. `5ya`, `5yc` y `5yd` se hicieron sin tests de Claude (ejecutor Claude); queda `5ye`. **Revisión final exigente desde el 16-dic** (ia-local#17 y
PR #200): cita `ruta:línea` de cada fichero o queda `SIN_EVIDENCIA`; Opus solo para los PR que se pueden fusionar solos.

Anterior (sin actualizar desde el 15-dic):

**`1an3cktg62m` Fábrica local F4b** (Infra, `in progress`, 15-dic, Ubuntu): skill `/revisar-agente` (rama
`feature/1an3cktg62m-revisar-agente`, **PR #153 abierto**) y medición A/B del índice (**hecha**, 16 ejecuciones; ia-local#7,
abierto). Resultado en `fabrica-local.md` §6 F4: el índice solo ayuda sin «Leer antes» → se mantiene (**falta la decisión
de Guillermo** para `decisiones.md`). Falta usar `/revisar-agente` en la mañana del 16-dic. `xwv` falla en las 4 variantes:
propuesta de pasarla a `ejecutor-claude` (pendiente de OK). `1an3cktg7t5` con `agente-listo` (OK del 15-dic).
Siguiente: web comercial `1an3cktg9w0` (acordada; diseño de Gestoría Algárate, datos del aviso legal en la tarea).

**AWS, 15-dic:** dominios en Route 53 de la cuenta ReservArte (renovación automática; bloqueo de transferencia en
`masquecitas.com`); SES en `eu-south-2`, plan Essentials (sin cuota fija): identidad `masquecitas.com` verificada, Easy DKIM
2048, MAIL FROM `correo.masquecitas.com`, DMARC `p=none` (`869d7exmk` cerrada). Salida del sandbox (`869d7exqg`)
aplazada hasta la web comercial y el envío real.

Último cierre: `1an3cktg5qe` **F4a, cola nocturna** (15-dic, Ubuntu; ia-local#6 y PR #152). **Cron PAUSADO la noche del 15-dic** (con OK de Guillermo, para comparar modelos locales con razonamiento: Qwen3.8-27B Q6_K y `qwen3.6:27b-coding`; línea comentada con `#PAUSA-20261215`; reactivar con `crontab -l | sed 's/^#PAUSA-20261215 //' | crontab -`). Normalmente, cada día a la
01:00, `agente-cola --perfil-noche --salud --max-claude 4 --maximo 6` (tope subido el 15-dic con OK de Guillermo; quitarlo: `crontab -l | grep -v '# AgenteCola$' | crontab -`); resumen
en `~/ia-local/agente/logs/cola-ultima.md`. Primera noche: PR #150 (fusión automática), PR #151 (fusionado por
Guillermo; deuda `1an3cktg7t5` para `Hash`, bloquea `1an3cktfxwp`) y `5xj` fallida por `scope-check.sh`,
arreglado en el PR #152 (`1an3cktg7k7`). Sin `agente-listo` en `1an3cktg7t5`: pendiente del OK de Guillermo.

Prompts de documentación F1 y F2 **aplicados** (PR #148 y PR #149, fusionados): `prompts/2026-12-14-fabrica-f1.md`
y `prompts/2026-12-14-fabrica-f2.md` (incluye el parche 10.0.16 y H-58). Al aplicarlos, revisar con
Guillermo las advertencias de la IA contra el código.

Último cierre: `1an3cktg1cu` **F3, piloto medido** (14-dic): diez tareas reales por la fábrica,
PR #138 a #146 fusionados por Guillermo (tests de validadores y de APIs de la SPA, y la deuda
`869f8t7h0` del email, cerrada). Arreglos de la fábrica en ia-local#4 (guarda de `npm`, sin notas
del agente, mensaje de commit del revisor) y #5 (`--modelo`). `devstral:24b` descartado (no usa las
herramientas). La batería creció con esos tests: sin recontar.

Anterior: `1an3cktg06w` **F2c** (ia-local#3, 14-dic): `agente-cola` (tope, escalado, parada
por bloque, cerrojo), métricas, reindexado de Qdrant antes de cada tarea y hook de progreso solo en
ReservArte.

Anterior: `1an3cktg06v` **F2b** (ia-local#2): `agente-tarea`; primer PR de la fábrica, **#137**.

Anterior: `1an3cktg06u` **F2a** (ia-local#1): repo privado e imagen `agente-reservarte`.

Anterior: `1an3cktfzr7` **ASP.NET Core y EF Core 10.0.16** (PR #136, 14-dic, Ubuntu): quita
las vulnerabilidades de Identity 10.0.12 y fija `Microsoft.Bcl.Cryptography` 10.0.16 (CVE-2026-128145);
`--vulnerable` limpio. **En Mac y Windows:** runtime ≥ 10.0.16 (`dotnet --list-runtimes`) y
`dotnet tool update -g dotnet-ef --version 10.0.16`. Documentación: en `prompts/2026-12-14-fabrica-f2.md` (pins de
`CLAUDE.md`, 10.0.16 y `Bcl.Cryptography`, para el vol. 2).

Anterior: `1an3cktfy37` **Fábrica local F1c** (PR #135, 14-dic, Ubuntu): regla de ESLint de
theming, `check-schema.sh`, `ArchitectureTests` y licencias con script propio; todo en `verify.sh`
(12 pasos) y en el CI. Batería: unit backend 669/669, integración 202/202, Vitest 254/254.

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

- **Atomización del 14-dic** (37 subtareas nuevas; `agente-listo` en las 23 de fábrica con su OK del 14-dic): 5.7 (`1an3cktg5x4`-`5x6`),
  5.8 (`5x7`-`5xc`), `869fc1a48` (`5xd`, `5xe`), 5.9 (`5xf`-`5xu`), 5.10 y 5.11 (`5xv`-`5xz`); Fase 6: 6.7
  (`5y8`, `5y9`), `869en8a17` (`5ya`-`5yc`), `869f1mqah` (`5yd`, `5ye`), E2E en CI (`5yg`, `5yh`) y DP-04 (`5yj`).
  Decisiones técnicas resueltas el 14-dic (A en las cinco: H-60 a H-64; H-64 resuelve DP-04, y 6.1-6.3 atomizadas el 14-dic: `1an3cktg5zd`-`5zm`, ocho subtareas con `agente-listo` desde el 14-dic); pendientes
  de producto `5x4` y `5xv`. Con paquete nuevo, en sesión: `5x6` (SES), `5xc` (dashboard), `5xg` (Data
  Protection), `5xu` (WAHA). `1an3cktfxwn` ahora usa `ReminderEmailLayout` (`5x5`) y espera a esa tarea.
  Sin atomizar: lo que depende de la infraestructura (CSP, IP tras proxy, 6.10).

- **Token de ClickUp:** en el equipo Linux (Ubuntu, 13-dic) ya está en
  `~/.config/reservarte/clickup-token` (permisos 600), con Node 24 por nvm; `clickup.mjs lists`
  responde. **Mac, 15-dic:** el mismo fichero (600), `clickup.mjs lists` responde; SDK 10.0.405 con
  runtime 10.0.16 (`dotnet-install.sh` en `/usr/local/share/dotnet`), `dotnet-ef` 10.0.16 y `develop`
  al día (`139406f`): `dotnet build` sin avisos. Falta el
  Windows: `setx CLICKUP_TOKEN "pk_..."` (reiniciar Claude Code) o el mismo fichero.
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
  entra siempre por el portal de acceso con `guillermo`, nunca como raíz. **Dominio (15-dic, H-67):**
  `masquecitas.com` y `morethanbrows.es` registrados (`masquecitas.es`, pendiente); `{centro}.masquecitas.com` siempre y
  dominio del cliente opcional (piloto `citas.morethanbrows.es`); tarea `1an3cktg8pr` en backlog. Siguiente trámite: SES (`869d7exmk`). No hay rama abierta.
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
- DP-04 resuelta el 2026-12-14 (H-64): `SameSite=Strict` y cabecera obligatoria.
- DP-02 Librería de gráficas (propuesta: vue-chartjs) → al llegar al dashboard.
- (DP-03 resuelta el 2026-09-28: AwesomeAssertions, H-35.)
- Resto en `decisiones.md` → «Pendientes».

## Documentación acumulada para el próximo prompt

- `prompts/2026-12-14-fabrica-f1.md` **aplicado** (PR #148, fusionado: ADR-043 a ADR-046) y
  `prompts/2026-12-14-fabrica-f2.md` **aplicado** (PR #149, fusionado: ADR-047, pins 10.0.16). Advertencias de los dos revisadas contra el código el 14-dic.
- Para el prompt del bloque de la fábrica (al cerrar F4): resultado del piloto F3 y reparto H-59
  (vol. 3 §10.1.3, método, sin recuentos); la comprobación de GPU antes de la cola; F4a: cola nocturna en cron (01:00, perfil de noche, salud de `develop`, resumen)
  y el test de `scope-check.sh` en `verify.sh` y el CI.
- F5c (16-dic): **H-70**, WAHA con un servidor Core por centro asignado por los operadores (configuración
  `WhatsApp:Waha:Servers:<organizationId>` con `BaseUrl` y `ApiKey`; desaparecen `WhatsApp:Waha:BaseUrl` y `ApiKey` y la
  sesión que escribía el Admin); y, con `5zk`, el refresh token **solo** en la cookie (fuera del JSON y del cuerpo de
  `/auth/refresh-token`; el login social ya no pasa tokens por la URL). Al implementarse.
- Decisiones H-60 a H-64 (14-dic) para sus ADR: API de configuración de recordatorios, dashboard de
  Hangfire solo en desarrollo, WhatsApp por centro con Data Protection, E2E en CI en dos suites y
  cookie de refresh con `SameSite=Strict` + cabecera (resuelve DP-04). Van con el bloque de la
  Fase 5 o al implementarse; DP-04 sale de las pendientes del vol. 3.
- `appsettings.Production.json` fija `Serilog:Region` en `eu-west-1`; con D-29 es `eu-south-2`. Se
  corrige al montar la infraestructura (Fase 6).
- Vol. 3, meses 1-2 y checklist §12.2 con PRs y recuentos: se limpian al tocarlos (no reescribir
  historia de golpe).
- Falsos positivos ya revisados (no reabrir): `AspNet.Security.OAuth.Apple` 10.0.0 tiene numeración
  propia; ADR-032 cita los 133 € como presupuesto antiguo; ADR-021 sigue «pendiente» porque no se
  reescribe. Del PR #148: ADR-042 sin enlace a ADR-043 (los ADR aceptados no se reescriben; basta el índice);
  `fabrica-local.md` «fusión manual» (líneas 379 y 394 describen el cambio de regla, no la regla vigente).
  Del PR #149: las dos menciones a 10.0.12 (vol. 1 §4.1.2 y vol. 2 §9.2.1, nota v4) son registros
  fechados y se quedan; ADR-042 sin enlace a ADR-047, mismo criterio.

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
  `DOTNET_ROOT=$HOME/.dotnet` y el `PATH` él mismo. `dotnet-ef` 10.0.16 (y runtime 10.0.16); Node 24.24.0 por nvm;
  Docker 29.1.3 sin sudo; `gh` con sesión de TakerVare; git como `takervare`. `reservarte-pg`
  (PostgreSQL 18.7) creado desde cero: las 6 migraciones (hasta `AddReminders`), esquema `hangfire`
  y solo lo que siembra `DevSeeder` (sin `seed_demo` ni los datos del Mac). User Secrets copiados
  del Mac (JWT, Google, Meta y la cadena de conexión, con la misma contraseña). Token de ClickUp en
  `~/.config/reservarte/clickup-token`. Playwright con Chromium, Firefox y WebKit. Sin `.env` local
  (vale `.env.development`). Verificado el 13-dic: unit backend 661/661, integración 202/202, unit
  frontend 238/238, lint y build, login de `guille@svalero.com` contra la API; E2E sin lanzar.
  El puerto 3000 queda libre para la SPA: la interfaz de Open Executive se movió al 3001 el 13-dic.
