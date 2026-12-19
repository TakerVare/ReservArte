# Historial del proyecto

> Registro de lo hecho, para leer bajo demanda. Las entradas nuevas van arriba, en «Entradas»,
> con este formato: fecha, ID de ClickUp, PR, qué se hizo, decisiones (con su ID de
> `decisiones.md`), evidencia y batería. Debajo está, íntegro, el registro del `CLAUDE.md` anterior
> (hasta el 2026-09-23), con las correcciones del 2026-09-24 marcadas en cursiva.

## Entradas

### 2026-12-18 — Dependencias de la SPA (`869fpqh6n`, PR #219), revisión nocturna y área de usuario a la fábrica

- **Qué:** `npm audit fix` y versiones explícitas (`vue` ^3.5.48, `vue-i18n` 11.5.2, `vitest` 5.1.2, `happy-dom` 21.0.4,
  `@vue/test-utils` 2.6.0, `vite-svg-loader` ^5.1.3, todas MIT): `npm audit` de 42 (2 críticas) a 11 (0 críticas). Quedan
  `zod` 3 y `@vee-validate/zod` (subtarea `1an3ckthe1j`, migrar a zod 4) y 9 moderadas de herramientas sin arreglo.
  En sesión: la fábrica no tiene red y no cambia paquetes.
- **Evidencia:** unit 388/388 (59 ficheros), E2E Chromium 124/124, `verify.sh frontend` OK, CI en verde.
- **Noche del 17 al 18-dic (revisión delegada):** fusionados #210-#212, #214-#217; #213 cerrado (formulario de Meta que
  se cerraba tras un error); `5zk` falló por alcance (ruta del test sin nombrar en la atomización) y salió en #218, fusionado
  tras la prueba manual de Google.
- **Área de usuario a la fábrica (opción A):** `c93`-`c96` pasan al ejecutor local con tests protegidos validados con
  referencia y mutaciones (13, 10, 10 y 7 tests). Corrección de diseño en `c94`: la cookie `ra_refresh` va acotada a
  `/api/v1/auth`, así que cambiar la contraseña revoca todas las sesiones y fija una cookie nueva. `c93` hecha por Qwen
  en 37 min (#221). #220 (`5zm`) llevaba un error de la especificación (Clientes solo para Admin y Manager); corregido en
  la rama (las empleadas leen clientes, como permite la API).

### 2026-12-16 — Revisión final exigente de la fábrica (ia-local#17 y PR #200)

- **Qué:** `agente/tarea/revision.sh`. El revisor lee cada fichero de código cambiado y a quién lo llama, repasa una lista
  de seguridad (entrada del usuario en URL, rutas o SQL; aislamiento entre centros; roles; secretos) y cita `ruta:línea`.
  Un APROBADO que no cita cada fichero de código se repite una vez; si siguen faltando, queda `SIN_EVIDENCIA` y no se
  fusiona solo. Opus solo cuando la revisión decide la fusión; si el PR esperará a Guillermo, revisa Sonnet.
- **Por qué:** el 16-dic hubo 36 revisiones de 6 a 24 s (Opus agotó su tope antes de las 03:11), y Sonnet aprobó en 6 s el
  PR #193 con la sesión de WAHA compartible e inyectable.
- **Evidencia:** la revisión del PR #193 repetida con el prompt nuevo da CAMBIOS con los dos fallos, con Sonnet (25 s) y con
  Opus (38 s); `revision-test.sh` 13/13; `revisar()` simulado en 6 escenarios. `~/ia-local` actualizado entre tareas.
- **Mismo día:** revisados y fusionados #198 (`5zg`) y #199 (`3vv`, A2). Su CI había fallado por un fallo de Docker Hub al
  bajar la imagen de PostgreSQL (349 tests sin ejecutar); al relanzarlo, verde. Deuda `1an3ckth5ae` (retirar `WahaSession`).

### 2026-12-16 — GPU por CDI, F5c de WhatsApp y de auth, PR #190 a #197 de la fábrica

- **C, GPU de la fábrica (ia-local#16):** `ollama` pide las GPU por CDI, así que un `systemctl daemon-reload` ya no se las
  quita (probado con un testigo que sí las pierde). `gpu.sh` (#15) queda como red.
- **A, F5c de WhatsApp:** tests de aceptación y referencia para `5xm`, `5xq`, `5xp`, `5xr` y `5xt`. La fábrica las hizo:
  PR #190 (`5xm`), #191 (`5xq`), #192 (`5xp`, fusión automática; revisada por Claude después), #193 (`5xr`) y #195 (`5xt`).
- **Revisión del PR #193 (ya fusionado):** el nombre de la sesión de WAHA lo escribía el Admin, sin unicidad entre centros y
  sin escapar en la ruta. Deuda `1an3ckth3vv`; al investigarla, WAHA Core solo admite la sesión `default` → **H-70** (A2,
  un servidor por centro). Paquete con 6 ficheros de tests (11 de 11 mutaciones cazadas). El primer intento de la fábrica
  se declaró BLOQUEADO con razón: la variante `waha` de `MetaStatusTests` (PR #195, posterior a la validación) esperaba 200
  donde ahora hay 409. Se añadió ese fichero a las rutas permitidas y la tarea volvió a la cola.
- **B, F5c de auth (6.1-6.3):** las ocho subtareas con tests y referencia, todas `ejecutor-local` y `fusion-manual`:
  `5zd` (cookie del refresh; 14 de 16 mutaciones, las 2 restantes equivalentes), `5ze` (lectura de la cookie con cabecera
  anti-CSRF; 11/11), `5zf` (logout; 6/6), `5zh` (token en memoria y recuperación al recargar; 12/12), `5zj` (renovación
  ante un 401 con un único refresh en vuelo; 10/10), `5zk` (OAuth sin tokens en la URL; el refresh token sale del JSON y
  del cuerpo; 8/8) y `5zm` (guard por rol y destino tras el login; 9/9). `5zg` no lleva tests protegidos.
  - `5zd` fija también la cookie al registrarse (sin eso, la clienta se quedaría sin sesión renovable).
  - Fallo de diseño cazado al validar `5zk`: la memoización de `restoreSession` usaba el `this` de Pinia como clave de un
    `WeakMap`, que no es estable entre el guard del router y los componentes, y lanzaba tres refresh por carga (cada uno
    rota el token). Se usa `toRaw(this)`; nota añadida a `5zh` y el E2E de `5zk` lo vigila.
  - `5zm` lleva al personal a `/citas` tras el login, lo que obliga a cambiar una línea en 10 specs E2E existentes
    (listadas en la tarea, revisión en la fusión manual).
  - Evidencia con todas las referencias juntas: `verify.sh all` (unit 869, integración 312), E2E 109/109.
- **Fábrica:** PR #194 (`5zd`), #196 (`5ze`) y #197 (`5zf`) fusionados por Guillermo. La revisión final es
  superficial (Opus 13-27 s; Sonnet, al pasar el tope, unos 10 s sin leer ficheros): propuesta pendiente de endurecerla.
- **Deudas nuevas:** `1an3ckth2ty` (avisos de WhatsApp sin proveedor: warning sin traza), `1an3ckth2vk` (vigilantes
  inotify en los tests de integración) y `1an3ckth3vv` (WAHA, H-70).
- **Batería de `develop`:** sin recontar tras los PR de la fábrica (la mide su verificación y el CI).

### 2026-12-16 — Data Protection e `ISecretProtector`: `1an3cktg5xg` (PR #189)

- **Qué:** paquete `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` 10.0.16 (MIT, y sus transitivas MIT;
  `--vulnerable` limpio). `AppDbContext` implementa `IDataProtectionKeyContext` (tabla del sistema `DataProtectionKeys`,
  sin `OrganizationId` ni filtro, excepción en `TenantQueryFilterTests`). `AddDataProtection().SetApplicationName("ReservArte")
  .PersistKeysToDbContext<AppDbContext>()`. `ISecretProtector` (`Protect`, `Unprotect`, que lanza `CryptographicException`)
  y `DataProtectionSecretProtector` con propósito `ReservArte.WhatsApp.v1`. Migración `20261216115152_AddDataProtectionKeys`.
- **Decisiones:** aplica H-62. Deuda `1an3ckth1p5`: la API avisa de que las claves quedan sin cifrar en reposo (una copia
  de la base lleva token y clave); en producción, KMS o certificado (Fase 6).
- **Evidencia:** `verify.sh backend` OK; 7 unitarios del protector (ida y vuelta, manipulado, otro propósito, otras
  claves, vacío), test de metadatos y 2 de integración (claves en PostgreSQL; otra instancia con la misma base descifra).
  Los tests de aceptación de `5xm` (17 + 1) y `5xq` (15) pasan con el protector real. Base desechable: el script crea 9
  migraciones, la API arranca y guarda 1 clave. CI verde.
- **Incidente:** el primer intento lanzó `create_ReservArteDB.sql` sin `-v db=` y aplicó 3 migraciones a `reservarte` del
  Ubuntu (2 ya en `develop` y la del PR). Lección: el script siempre con `-v db=<desechable>`; comprobar `reservarte` antes y
  después. Guillermo lo da por bueno.
- **F5c, mismo día:** `5xq` re-atomizada con 15 tests de integración (13 mutaciones cazadas) y `5xm` con 18; las dos a
  `ejecutor-local` con `fusion-manual`.
- **Batería:** unit 829/829, integración 269/269.

### 2026-12-16 — F5b, fábrica continua 24 h: `1an3cktgvdf` (ia-local#11 y PR #163)

- **Qué:** `agente-continuo.sh` y el servicio de usuario `agente-fabrica.service` (Restart=always, linger) sustituyen al cron de la cola nocturna.
  - Vueltas de `agente-cola` de hasta 3 tareas, con un tope diario de 4 con Claude como ejecutor (contado en `metricas.csv`); sin trabajo, espera de 15 min.
  - Perfil único de Ollama (128k × 1, ahora el valor por defecto de `docker-compose.yml`).
  - Salud de `develop` y resumen del día anterior a las 06:00; pausa con `agente/PAUSA`.
  - `/revisar-agente` revisa el periodo desde la última revisión.
- **Decisión:** Guillermo, 16-dic: trabajo continuo 24 h, sin ciclos de día y noche.
- **Evidencia:**
  - El bucle cede con otra cola en marcha y no coge tareas en pausa.
  - El contador diario y el resumen funcionan con los datos reales (15-dic: 16 tareas, 9 con PR).
  - Servicio activo y habilitado; desde él hay acceso a Docker, Ollama y .NET (`systemd-run --user`).
  - `instalar.sh` se cortó tras retirar el cron (`grep -v` con `pipefail`). No se perdió nada: era la única línea. Se terminó a mano y está arreglado en ia-local#12.

### 2026-12-15 — F5a, flujo de cuatro fases de la fábrica: `1an3cktgvde` (ia-local#10 y PR #162)

- **Qué:**
  - Tests de aceptación de Claude **protegidos**: `tests-protegidos.py` los extrae de la descripción, los crea en el clon, los monta en solo lectura en cada contenedor del agente y los restaura si cambian (entonces no hay fusión automática).
  - Qwen3.8 implementa (`IA_MODELO_LOCAL`, 60 min por ronda) y Qwen3.6 coding revisa y corrige (`IA_MODELO_REVISOR`).
  - Revisión final con **Opus** (`IA_MODELO_REVISION`), con tope de 12 al día (`IA_REVISION_MAX_DIA`). Después, o sin veredicto, revisa Sonnet. Cada llamada queda en `agente/logs/cuota-claude.tsv`.
  - **Cerrojo de máquina** (`agente/maquina.lock`) en cada tarea y en la salud nocturna; `con-maquina.sh` para las validaciones de Claude.
  - Reglas en `fabrica.md`, `AGENTE.md`, la plantilla de tarea atómica y `CLAUDE.md`.
- **Decisiones:** Guillermo mantiene el diseño de F5a tras la medición del revisor (Qwen3.6 aprobó las 5 tareas y se le escapó el `\r\n` de 5x5).
- **Evidencia:**
  - `tests-protegidos-test.sh` 11/11.
  - 14 descripciones re-atomizadas extraídas idénticas byte a byte a los paquetes validados.
  - Escritura, `rm` y `sed -i` bloqueados en el contenedor.
  - Prueba real `gm64 --sin-entrega`: 10 min; verificación al primer intento; Qwen3.6 corrigió un fichero; Opus APROBADO en 11 s; el test, idéntico al paquete.
  - La primera prueba cazó un fallo del recuento de la cuota con `pipefail`, corregido antes del PR.
  - CI de #162 en verde.
  - `agente-cola --simular` cogería `1an3cktfxwm`.
- **Batería:** sin cambios (no toca el código de ReservArte).

### 2026-12-15 — F4c, primeras tareas locales de la división: `1an3cktgm5v` y `1an3cktgm5x` (PR #158 y #159)

- **Qué:** primeras dos subtareas locales creadas al dividir las de Claude (F4c, «Dividir mejor»), ejecutadas en una cola de día (`--max-claude 0`): DTO y validador de recordatorios (13 min) y lecturas de configuración del repositorio (7 min).
- **Resultado:** las dos con verificación OK y revisión CAMBIOS. En #159, fallo real: `GetConfigurationsAsync` devolvía entidades con seguimiento (ahora `AsNoTracking`, con test del `ChangeTracker`). En #158, solo los tests (10 casos, con los límites y la ventana horaria incompleta). Claude corrigió las dos en sus ramas: `verify.sh backend` 8/8, CI en verde. Guillermo fusionó; `develop` compila sin avisos. Desbloquea `1an3cktgm5y`.
- **Balance del día:** 5 tareas locales, 5 con correcciones, 3 con fallos reales; refuerza la propuesta del segundo intento tras la revisión.

### 2026-12-15 — Cola de día de la fábrica: `1an3cktg5x5`, `1an3cktg5xj` y `1an3cktg7t5` (PR #155 a #157)

- **Qué:** Guillermo pidió no dejar la fábrica parada de día. Se lanzó `agente-cola --maximo 3 --max-claude 0 --perfil-noche` a mano (sin tocar el cron) con las tres tareas locales listas. La comprobación de GPU falló una vez y se recuperó al reiniciar Ollama.
- **Resultado:** 3 de 3 PR en 25 min, todas con verificación y alcance OK al primer intento:
  - `5x5`: el HTML del email, 10 min;
  - `5xj`: `IWhatsAppSender` y E.164, 4 min;
  - `7t5`: el hash del token sobre UTF-8, 6 min.

  La revisión de Claude pidió **CAMBIOS en las tres**, con fallos reales que los tests del agente no cazaban:
  - pie con `DateTime.Now`, sin normalizar `\r\n` y colores sin su origen;
  - `+34` a cualquier número local y `+` en medio;
  - fechas con `BeCloseTo`.

  Claude los corrigió en sus ramas en la sesión (`verify.sh backend` 8/8; CI en verde) y Guillermo fusionó.
- **Lección:** el modelo local cumple la verificación pero se deja detalles de la descripción. Propuesta para después de F4: devolver la revisión al modelo local para un segundo intento antes de abrir el PR.
- **Nota de entorno:** en la shell de Claude Code, `verify.sh` necesita `DOTNET_ROOT=$HOME/.dotnet`. Sin él, `dotnet ef` no arranca y salta `backend-schema`.
- **Batería:** unit backend 728/728, integración 203/203.

### 2026-12-15 — `1an3cktg9w0` Web comercial en masquecitas.com (PR #154)

- **Entregado:** web estática «Más que citas» en `web-comercial/`, con estas páginas:
  - portada: qué es, qué correos enviamos y cuáles no, cómo dejar de recibirlos y contacto;
  - aviso legal (LSSI-CE art. 10, con los datos de Guillermo);
  - política de privacidad (responsable de la web y encargado de los datos de los centros; AWS en eu-south-2);
  - página 404.

  No lleva JavaScript, cookies ni formularios. Paleta y tipografía de gestoriaalgarate.com, por decisión de Guillermo, sin su nombre ni su logo. Logo propio (calendario con «+»). Montserrat y PT Sans autoalojadas (Fontsource 5.3.1, OFL 1.1).
- **Infraestructura** (`web-comercial/infra/crear-infra.sh`, idempotente; cuenta ReservArte):
  - bucket S3 privado `masquecitas-web` (eu-south-2);
  - ACM en us-east-1 con validación DNS;
  - CloudFront `E31SBDJJ4TSVEO` con OAC, `SecurityHeadersPolicy`, 404 propia y una función que redirige `www` al dominio;
  - alias A y AAAA en Route 53.

  Para publicar: `web-comercial/desplegar.sh`.
- **CLI de AWS 2.44.0 en el Ubuntu:** instalada en `~/.local/bin` con la firma GPG verificada (huella `FB5D…475C`). Perfil SSO `reservarte`, rol AdministratorAccess. Por SSH, hay que entrar con `--use-device-code`: el callback a `127.0.0.1` no llega al Mac.
- **Evidencia:**
  - axe (WCAG 2.1 AA) sin violaciones en las 5 vistas;
  - en producción: 200 en las páginas, 301 en `www` y en `http`, 404 propia y 403 al bucket directo;
  - cabeceras HSTS, `nosniff`, `X-Frame-Options` y `Referrer-Policy`;
  - certificado con `masquecitas.com` y `www`;
  - lista de supresión de SES activa (BOUNCE, COMPLAINT).
- **Pendiente:** los textos legales son provisionales hasta `869f6r7e7`. El contacto es `admin@gestoriaalgarate.com` hasta que haya un buzón en el dominio.

### 2026-12-15 — `1an3cktg5qe` Fábrica local F4a: cola nocturna (y `1an3cktg7k7`, PR #152)

- **Entregado (ia-local#6):** comprobación de GPU antes de la cola, `--salud` (`verify.sh all` sobre
  `develop` en un clon limpio), resumen en `agente/logs/cola-ultima.md` y `agente-programar`. Cron
  instalado el 14-dic con el OK de Guillermo: cada día a la 01:00, `agente-cola --perfil-noche --salud`.
- **Primera noche (15-dic, 01:00-01:43), tres tareas:**
  - `1an3cktfxwh` (`MessageTemplateRenderer`): el modelo local falló 3 veces en `backend-format`; se
    escaló a Claude, que la resolvió al primer intento. Revisión aprobada, CI en verde y **PR #150
    fusionado por la fábrica**: primera fusión automática.
  - `1an3cktfxwj` (tokens de los enlaces): local, verificación OK al tercer intento; revisión CAMBIOS
    y `fusion-manual` → PR #151, fusionado por Guillermo **sin** los cambios. El fallo de `Hash`
    (decodifica base64 y lanza con un token inventado) pasa a la deuda `1an3cktg7t5`, que bloquea el
    endpoint público `1an3cktfxwp`.
  - `1an3cktg5xj` (`IWhatsAppSender`): falló por alcance aunque el agente creó justo los 3 ficheros
    pedidos.
  - Funcionaron la carga al 100 % en GPU, el cupo de una tarea de Claude (saltó tres), la parada por
    bloque, la salud de `develop` (OK) y la vuelta al perfil de día.
- **Fallo encontrado:** `scope-check.sh` solo leía la primera ruta entre comillas invertidas de cada
  línea, y 33 de las 41 tareas `agente-listo` llevan varias rutas por línea (la atomización del 14-dic).
  **Arreglo `1an3cktg7k7` (PR #152):** cuentan las rutas separadas por coma, «;» o «y»; un `código`
  dentro de un paréntesis no es ruta; «(nuevo)» va con su ruta. Test `scripts/tests/scope-check.test.sh`
  (10/10) en `verify.sh backend` (paso `backend-scripts`) y en «Backend CI». Contra el clon de 5xj:
  `ALCANCE: OK · 3 ficheros`. `5xj` vuelve a la cola sin `agente-fallido`.
- **Regla que se mantiene:** `tests/**` no basta para modificar un test existente; hace falta la ruta
  exacta o un glob que empiece en una carpeta de tests concreta.
- **Menor, sin arreglar:** en un intento «sin cambios», `implementar.sh` hace `grep` de
  `/salida/verify-N.log`, que no existe (error inofensivo en el log).

### 2026-12-14 — `1an3cktg1cu` Fábrica local F3: piloto medido

- **Tareas:** diez atómicas reales, cinco de backend y cinco de frontend, de 30 a 90 minutos. Siete
  son tests de validadores y de APIs de la SPA, dos son la deuda `869f8t7h0` del email y la última es
  `LoginForm`.
- **Ejecución:** `agente-tarea` con `qwen3-coder:30b` y `--sin-fusion`. Guillermo revisó y fusionó
  cada PR.
- **Resultado:**
  - primera pasada: 6 de 10;
  - con los arreglos: **9 de 10 PR fusionables sin retoques** (#138 a #146). El #146 lleva una
    desviación menor del test.
  - **Criterio cumplido.**
  - Cada tarea que sale bien tarda unos 7 minutos.
  - 1hk (`LoginForm` con VeeValidate, 90 min) falló dos veces y pasa a `ejecutor-claude`.
- **Fallos ajenos al modelo y su arreglo:**
  - el agente dejaba `MEMORY.md` en el repo;
  - `npm install` sin red vaciaba `node_modules`;
  - el test de fxva chocaba con el límite de login que comparten los tests de integración; lo
    resuelve una instancia propia con `WithWebHostBuilder`, y la lección va a la atomización.

  Los arreglos de la fábrica están en ia-local#4:
  - un freno a `npm`;
  - el agente ya no deja notas propias en el repo;
  - el revisor propone el mensaje de commit;
  - el registro dice cuándo falla el alcance;
  - agotar los intentos sale como un fallo normal.

  En ia-local#5, la opción `--modelo`.
- **`devstral:24b`:** no maneja las herramientas de Claude Code a través de Ollama; describe el plan y
  termina sin editar. Descartado y borrado.
- **Incidente:** Ollama perdió las GPU (NVML), cargó el modelo en la memoria del sistema y el kernel
  lo mató por falta de memoria. Se arregló con `docker restart ollama`, con el OK de Guillermo. Para
  F4, la cola comprobará las GPU antes de empezar.
- **Decisión:** H-59, el reparto entre el modelo local y Claude. Deuda `869f8t7h0` cerrada.

### 2026-12-14 — Bloque F2 de la fábrica local cerrado (orquestador)

- Entregado en el repo privado `TakerVare/ia-local`:
  - F2a: imagen `agente-reservarte`;
  - F2b: `agente-tarea`, de ClickUp a PR sin secretos ni internet;
  - F2c: `agente-cola`, métricas, índice y hook.
- Primer PR de la fábrica: ReservArte#137. Decisión nueva: H-58 (código y aislamiento de la fábrica).
- Prompt de documentación: `prompts/2026-12-14-fabrica-f2.md`, que incluye el parche 10.0.16. Va
  **después** del de F1, que sigue pendiente.
- Métricas: ≈ 12 h de plan en ≈ 1 h 50 min de reloj. Pendiente ≈ 144 h, factor 0,8.
  - MVP probable a principios de febrero de 2027, sin cambios.
  - Avance sin cambios: MVP ≈ 74 %, proyecto ≈ 36 %.
- Sin demo: el bloque no cambia nada visible para el centro.

### 2026-12-14 — `1an3cktg06w` Fábrica local F2c: `agente-cola`, métricas, índice y hook (ia-local#3)

- **`agente-cola`:**
  - coge tareas en `backlog` con `agente-listo` y dependencias cerradas, por prioridad y por
    antigüedad;
  - reindexa antes de cada tarea;
  - topes `--maximo` (3) y `--max-claude` (1);
  - escala a Claude cuando falla el modelo local;
  - tras un fallo, ninguna otra tarea de ese bloque entra en la ejecución;
  - cerrojo `flock`; opciones `--simular` y `--perfil-noche`;
  - limpia los clones de más de 7 días.

  **Sin programar en cron: queda para F4.**
- **Métricas:** `agente/metricas.csv`, una fila por tarea. El agente se para si se declara
  BLOQUEADO.
- **Índice:** el MCP `buscador` está disponible para el agente; `agente-indexar-reservarte` trabaja
  sobre un clon limpio de `develop`. La primera indexación: 694 ficheros en 20 min; las incrementales
  tardan 2 s.
- **Hook «Stop»:** solo se ejecuta en el ReservArte principal. Está versionado en `ia-local/hooks` y
  enlazado desde `~/.claude/hooks`.
- **Evidencia,** con un bloque de prueba que luego se canceló:
  - tope: procesa 1 tarea de 3 listas;
  - cerrojo: una segunda cola sale en 0,02 s;
  - escalado: la tarea pasa del modelo local a Claude, y Claude, a través del proxy, responde
    BLOQUEADO, lo correcto;
  - la hermana de bloque no entra; la tarea de fuera del bloque sí se procesa;
  - el hook, probado con un HOME falso.
- **Fallos corregidos:**
  - separador de campos vacíos;
  - intentos acumulados entre ejecuciones;
  - reintentos tras BLOQUEADO;
  - orden entre tareas del mismo día.

### 2026-12-14 — `1an3cktg06v` Fábrica local F2b: `agente-tarea` (ia-local#2) y primer PR de la fábrica (#137)

- `agente-tarea <id>` (repo privado `ia-local`): tarea de ClickUp → clon y dependencias en el host →
  PostgreSQL desechable → implementación en `agente-reservarte` en la red `agente-interna`
  (`--internal`: sin internet ni tokens) → verificación en limpio y `scope-check` en el host →
  revisión de Claude en solo lectura → commit, push y PR con la plantilla → fusión a `develop` solo
  si se cumple `.claude/rules/fabrica.md` (`fusion.sh`, 20 tests). Única salida: `agente-proxy`
  (tinyproxy), solo `api.anthropic.com`. Fallo o interrupción: `agente-fallido` y comentario.
- Lecciones del modelo local (`qwen3-coder:30b`, 64k): Claude Code reserva 32k para la respuesta y
  compactaba cada pocos turnos hasta olvidar que había terminado → `CLAUDE_CODE_MAX_OUTPUT_TOKENS=8192`;
  `CLAUDE.md` + `estado.md` (≈ 10k tokens) se tapan en el contenedor (manda `AGENTE.md`).
- Prueba real: tarea `1an3cktg0e2` (tests de `uiStore`) → **PR #137, el primero de la fábrica**: 1
  intento, 3 min, revisión aprobada, CI verde; fusionado por Guillermo (`--sin-fusion` a propósito).
  Prueba negativa `1an3cktg0e4`: `scope-check` lo cazó; el modelo intentó esquivarlo escribiendo en
  la ruta permitida y rompió `node_modules` del clon; `agente-fallido` sin PR; cancelada.
- Batería: Vitest 258 (254 + 4 de `uiStore`); backend sin cambios.

### 2026-12-14 — `1an3cktg06u` Fábrica local F2a: repo privado e imagen `agente-reservarte` (ia-local#1)

- `~/ia-local` versionado en el repo **privado** `TakerVare/ia-local` (decisión de Guillermo del
  14-dic: el código de la fábrica no va en ReservArte, que es público). `main` empieza con la
  importación tal cual; fuera, `OpenExecutive/`, `.env`, logs y `.bak`. Escaneo de secretos: 0.
- Imagen `agente-reservarte` (`agente/reservarte/Dockerfile`, `agente-imagen`): Node 24.24.0, SDK
  10.0.405 (runtime 10.0.16), `dotnet-ef` 10.0.16, Chromium de Playwright 1.62.1, Claude Code
  2.1.346, buscador del índice; versiones como `ARG`; usuario `node` (uid 1000). 3,56 GB.
- Clave para trabajar sin red: restaurar en el host y montar el clon y `~/.nuget/packages` (solo
  lectura) **en la misma ruta que en el host** (`project.assets.json` guarda rutas absolutas).
- Evidencia, con `--network none` y sin tokens en el entorno: `verify.sh frontend --offline` OK,
  `dotnet build` con 0 avisos, unit 669/669, `check-schema` y `dotnet format` OK; clon sin cambios.
  La integración (PostgreSQL en la red interna) queda para F2b.

### 2026-12-14 — `1an3cktfzr7` ASP.NET Core y EF Core 10.0.16 (PR #136, parche de seguridad)

- Toda la familia de ASP.NET Core, EF Core e Identity, de 10.0.12 a **10.0.16**: quita
  GHSA-fq9x-gv3c-8fxr (alta) y GHSA-47j5-f64q-w7xc (moderada) de Identity.
- Por el camino apareció CVE-2026-128145 (GHSA-jhxf-6qff-p2jg, DoS, alta) en
  `Microsoft.Bcl.Cryptography` 10.0.2, que trae `Microsoft.IdentityModel.Tokens` 8.19.2 (ni la 8.25.0
  la sube): fijado a 10.0.16 en Infrastructure con comentario. IdentityModel sigue en 8.19.2.
- `dotnet-ef` 10.0.16 en el CI, en `verify.sh` y en Ubuntu; `CLAUDE.md` con los pins nuevos y la
  comprobación `--vulnerable --include-transitive`.
- `check-schema` cazó su primer caso real: EF 10.0.16 escribe otro `ProductVersion` en
  `__EFMigrationsHistory`; `create_ReservArteDB.sql` regenerado (solo esas 6 líneas). Ojo:
  `regenerate-create.sh` usa la build Debug; hay que compilar antes.
- Evidencia: `--vulnerable` limpio en los 7 proyectos; 0 avisos NU190x (antes 6); `verify.sh all` 12
  pasos OK; login real en Development 200 con JWT, llamada autenticada 200, contraseña mala 401;
  esquema en base desechable (29 tablas, 6 migraciones) y borrada; CI verde.
- Pendiente en Mac y Windows: runtime ≥ 10.0.16 y `dotnet tool update -g dotnet-ef --version 10.0.16`.
- Batería: unit backend 669/669, integración 202/202, Vitest 254/254.

### 2026-12-14 — Bloque F1 de la fábrica local cerrado (harness en el repo)

- Entregado: `scripts/verify.sh` (12 pasos, lo mismo que el CI), `RESERVARTE_TEST_PG`,
  `scope-check.sh`, `repo-map.sh`, `.claude/agente/AGENTE.md`, regla de ESLint de theming,
  `check-schema.sh`, `ArchitectureTests` y licencias con script propio. PRs #133, #134 y #135; deuda
  `1an3cktfy42` (SDK de Microsoft en Ubuntu).
- Decisiones: H-57 (licencias). Prompt de documentación `prompts/2026-12-14-fabrica-f1.md`, con todo
  lo acumulado de la Fase 5 (5.1-5.5) y ADR nuevos para H-48, H-49, H-50 y H-57.
- Métricas: ≈ 16 h de plan en ≈ 2 h de reloj. Pendiente ≈ 156 h, factor 0,8; MVP probable a
  principios de febrero de 2027. Avance: MVP ≈ 74 %, proyecto ≈ 36 % (detalle en `plan.md`).
- Sin demo: el bloque no cambia nada visible para el centro.

### 2026-12-14 — `1an3cktfy37` Fábrica local F1c: invariantes mecánicas (PR #135)

- Theming: regla local de ESLint `reservarte/theming` (`reservarte-web/eslint-rules/theming.js`,
  sin dependencias) en `src/**/*.{vue,ts}` menos los tests. Paleta de Tailwind, blanco y negro, hex,
  funciones de color numéricas y fuentes literales, en script y plantilla (sin comentarios). El
  mensaje propone el token. 16 tests con `RuleTester` en Vitest (`eslint-rules/__tests__/`).
- Esquema: `scripts/check-schema.sh` regenera en un temporal y compara; `regenerate-create.sh`
  admite `EF_CONFIGURATION` y `SCHEMA_OUT`. En `verify.sh` (`backend-schema`) y en el Backend CI.
- Arquitectura: `ArchitectureTests` (8 tests): capas por ensamblado **y** por `ProjectReference`
  (una constante se copia en línea y no deja referencia: el primer caso negativo no falló por eso),
  `ErrorCodes` con prefijo de dominio, valores únicos y nombre = valor en PascalCase, y controladores
  sobre `ApiControllerBase` con acciones `IActionResult` (excepción: `HealthController`). Los tests
  unitarios referencian ahora el proyecto de la API.
- Licencias: script propio `scripts/check-licenses.mjs` en lugar de `license-checker` (decisión de
  Guillermo del 14-dic): npm desde el lockfile y NuGet desde los `.nuspec` de la caché, sin red.
  `scripts/licenses-allowed.json`: producción solo permisivas; MPL-2.0 y CC-BY-4.0 solo en
  desarrollo; excepciones por `paquete@versión` con motivo (Hangfire LGPL-3.0, H-50). En los dos CI
  y en `verify.sh`.
- Evidencia: cada comprobación falla con un caso introducido y revertido (tabla en el PR #135);
  `verify.sh all` con 12 pasos OK; CI en verde con los pasos nuevos ejecutados (418 npm + 147 NuGet).
- Batería: unit backend 669/669 (+8), integración 202/202, Vitest 254/254 (+16).
- Hallado: vulnerabilidades nuevas en `Microsoft.AspNetCore.Identity.EntityFrameworkCore` y
  `Microsoft.Extensions.Identity.Core` 10.0.12 (GHSA-47j5-f64q-w7xc moderada, GHSA-fq9x-gv3c-8fxr
  alta), pendientes de decisión.
- Ciclo: `empieza`, PR #135 y merge el 14-dic. Cierra F1 de la fábrica local.

### 2026-12-14 — `1an3cktfy42` Deuda Ubuntu: SDK de .NET de Microsoft en lugar del de apt

- El SDK de apt (`10.0.116`, compilado por Ubuntu) abortaba con `Internal CLR error (0x80131506)`:
  1 de cada 6 builds el 13-dic y tres veces más durante F1a y F1b (`verify.sh` lo reintentaba).
- Instalado `10.0.405` (runtime 10.0.16) con `dotnet-install.sh --channel 10.0 --quality GA` en
  `~/.dotnet`, sin sudo; Guillermo desinstaló los paquetes de apt. `~/.bashrc`: `DOTNET_ROOT` y
  `~/.dotnet` primero en el `PATH`. Al quitar `/usr/bin/dotnet`, los shells no interactivos se
  quedaron sin `dotnet`: enlace `~/.local/bin/dotnet` y `DOTNET_ROOT` en `~/.profile`. Copias de los
  dos ficheros en `~/.bashrc.bak-20261214` y `~/.profile.bak-20261214`.
- Evidencia: `dotnet --list-sdks` solo muestra `10.0.405`; `dotnet-ef` 10.0.12 en shell de login;
  `verify.sh backend` 10 veces seguidas en caliente y 3 en frío (servidores de compilación parados
  y `bin`/`obj` borrados): 13/13 OK, **0 reintentos**; unit 661/661 e integración 202/202.
- Pendiente: la imagen `agente-reservarte` (F2/F3) debe usar este mismo SDK de Microsoft.

### 2026-12-14 — `1an3cktfy36` Fábrica local F1b: scope-check, mapa del repo y `AGENTE.md` (PR #134)

- `scripts/scope-check.sh <fichero-de-rutas> [base]`: compara el diff respecto al merge-base con
  `origin/develop` (commiteado, modificado y nuevo sin seguir) con las rutas permitidas. Lee la
  sección «## Rutas permitidas» de la descripción de ClickUp tal cual, o una lista simple. Globs:
  `*` no cruza carpetas y `**` sí. Un test que ya existía solo se toca con una ruta exacta o un glob
  que empiece en una carpeta de tests; «(nuevo)» exige que el fichero sea nuevo. Cada fichero que
  sobra sale con el comando que lo deshace; sale con 0, 1 o 2.
- `scripts/repo-map.sh [-o fichero]`: mapa determinista en Markdown (bash, awk y git). Del backend,
  tipos de C# con sus miembros públicos (firmas en varias líneas incluidas); de la SPA, rutas,
  páginas, componentes y exportaciones. Es aproximado (awk, no Roslyn).
- `.claude/agente/AGENTE.md` (70 líneas), que en modo agente manda sobre `CLAUDE.md`, y una línea en
  la sección «Fábrica local» de `CLAUDE.md` que lo dice.
- Evidencia: diez casos de `scope-check` en un worktree desechable con la descripción real de
  `1an3cktfxwh` (dentro → 0; fichero de más, test existente con glob general, «(nuevo)» que ya
  existía, borrado y subcarpeta con `*` → 1; sin rutas → 2); `repo-map` en 2,5 s y 674 líneas, con
  `ReminderService` y `AppointmentsPage`, idéntico entre ejecuciones; `verify.sh all --offline` con
  código 0; CI en verde.
- Deuda creada: `1an3cktfy42` (SDK de .NET de Microsoft en Ubuntu, antes de F2).
- Ciclo: `empieza` el 13-dic, PR #134 y merge el 14-dic.

### 2026-12-13 — `1an3cktfy35` Fábrica local F1a: `verify.sh` y PostgreSQL externo (PR #133)

- `scripts/verify.sh <backend|frontend|all|e2e> [--offline] [--all-browsers]`: los mismos pasos que
  `backend-ci.yml` y `frontend-ci.yml`, una línea por paso con OK o FALLO y su duración, las últimas
  40 líneas del log si algo falla y los logs completos en `.verify-logs/` (ignorado por git). Sale con
  0, 1 o 2 (uso incorrecto). Un paso que no se puede ejecutar cuenta como fallo, nunca como éxito.
  `--offline` es para el contenedor del agente, que no tiene red.
- Si un proceso muere por señal (134 o 139), el paso se reintenta una vez y se dice: el SDK de .NET
  de Ubuntu (`10.0.116`, apt) aborta de forma intermitente con «Internal CLR error». Saltó tres veces
  el 13-dic (dos en restore y una en build), y en las tres el reintento pasó.
- `ApiFactory`: con `RESERVARTE_TEST_PG` crea `reservarte_tests_<aleatorio>` desde la base
  `postgres`, la usa y la borra con `DROP … WITH (FORCE)` tras vaciar los pools. Ignora la base de la
  cadena. Sin la variable, Testcontainers como antes.
- `CLAUDE.md`, paso 4 del flujo: antes del PR, `scripts/verify.sh <zona>`.
- Evidencia: `verify.sh all` con código 0; casos negativos de lint, test y formato con código ≠ 0
  (probados y revertidos); integración 202/202 con `RESERVARTE_TEST_PG` y `DOCKER_HOST` roto a
  propósito, con la base temporal vista durante la ejecución, 0 al acabar y los mismos contenedores
  antes y después; `verify.sh e2e` 90/90 en Chromium sin la API; CI del PR en verde.
- Batería: unit backend 661/661, integración 202/202, Vitest 238/238, E2E Chromium 90/90.
- Ciclo: `empieza`, corte de la sesión durante el E2E (retomada sin pérdidas, la rama aún no estaba
  subida), PR #133 y merge el 13-dic.

### 2026-12-13 — `1an3cktfy0n` Fábrica local F0: reglas del juego (PR #131) y ADR-042 (PR #132)

- Alta del equipo Ubuntu (2 × RTX 5060 Ti) y propuesta de fábrica de software local con el patrón
  «harness engineering» (`fabrica-local.md`). Guillermo decidió las once cuestiones el 13-dic (H-56):
  cola en ClickUp, agente sin secretos ni internet, Open Executive bajo demanda (sin Gmail ni
  Telegram), índice semántico desde el principio con reindexado tras cada tarea, atomizador,
  decisiones técnicas por defecto a los 3 días, escalado con tope, fusión automática acotada a
  `develop` y orden B (F0-F4 antes de la Fase 5). La pausa del 11-nov queda levantada.
- 5.6 atomizada en 10 subtareas con DoD ejecutable más el indicador de la agenda; H-54 (confirmar
  registra `AttendanceConfirmedAt`) y H-55 (token con hash SHA-256).
- F0: `CLAUDE.md` (sección breve, excepción a «una tarea a la vez» para `agente-listo`, tres
  equipos; 208 líneas), `.claude/rules/fabrica.md`, `clickup.mjs` con `tags`, `tag`, `--tag` y
  `create --tags`, plantilla `plantillas/tarea-atomica.md` y prompt del ADR.
- Evidencia: 9 etiquetas creadas en los 5 espacios (cada lista es un espacio); filtro por varias
  etiquetas (1 y 0 resultados esperados); etiqueta inexistente rechazada sin escribir; CI del PR en
  verde. Open Executive: interfaz movida al 3001, contexto subido con `oe-sync-reservarte.sh`.
- Documentación: ADR-042 y vol. 3 §10.1.3 (PR #132). La advertencia de la IA (frase «fusión siempre
  manual» en `fabrica-local.md` §5) se corrigió al cerrar.
- Ciclo: `empieza`, PR #131 y merge el 13-dic.

### 2026-12-01 — `1an3cktd7bt` ClickUp por API REST con `clickup.mjs` (PR #130)

- El límite de 100 llamadas al día era del conector MCP, no de ClickUp. Con token personal, la API
  REST v2 da 100 peticiones por minuto. Guillermo descartó, a la vista de la prueba, el fichero local
  de tareas que había propuesto. Decisión en H-53.
- `.claude/scripts/clickup.mjs` (Node 24, sin dependencias): `lists`, `tasks` (filtros de lista,
  estado y padre; `--closed`, `--json`), `get` (`--comments`), `status` (en lote, validado contra los
  estados de la lista), `comment`, `create` (subtarea en la lista del padre) y `depend`/`undepend`.
  Ante un 429, espera al reinicio del minuto y reintenta. `CLAUDE.md` → «ClickUp», `gestion.md` §8 y
  la tabla de riesgos, y las skills `/estado`, `/siguiente` y `/cerrar-bloque` lo usan; el conector
  queda de respaldo.
- Evidencia contra el ClickUp real: 5 listas, 273 tareas, en 6 peticiones; `status "in development"`
  en Infra rechazado sin escribir; subtarea de prueba creada, con dependencia puesta y quitada y
  comentario, y borrada (`DELETE` 204); 120 peticiones en 20 procesos paralelos en 27 s, sin fallos
  (los 429 esperaron y reintentaron); sin token, error claro con exit 1; `grep` sin tokens en el repo.
  La propia tarea se creó, se movió y se cerró con el script.
- Sin código de la aplicación: batería sin reejecutar; `dotnet build` de `develop` tras el merge, 0
  errores. El CI no corrió en el PR, porque no salta con cambios solo en `.claude/` y `CLAUDE.md`.
- Pendiente de Guillermo: regenerar el token (se pegó en el chat) y guardarlo en los dos equipos.
- Ciclo: `empieza` a las 10:04, PR a las 10:07 y merge a las 10:09 (1-dic).

### 2026-11-23 — Alta y estructura de la cuenta de AWS (sin PR; trámite de Guillermo guiado por Claude)

- Sin código: todo en la consola de AWS, paso a paso con capturas. Decisiones en H-52.
- Cuenta personal existente revisada: facturas de noviembre a 0,00 USD, sin servicios con cargo
  (había visitas antiguas a Amazon Q Business y Polly, sin recursos), sin créditos ni plan gratuito.
- Montado: presupuesto «Gasto cero - toda la organizacion»; AWS Organizations con la cuenta personal
  como administración y la cuenta miembro **ReservArte**; acceso raíz centralizado (credenciales raíz
  de ReservArte: «Ausente»); IAM Identity Center de región única en `eu-south-2` con MFA siempre
  obligatorio; usuario `guillermo` con el conjunto `AdministratorAccess` en las dos cuentas; región
  `eu-south-2` activada en ReservArte; acceso de IAM a la facturación; contacto de seguridad.
- Tropiezos y su causa: (1) el usuario raíz no puede abrir sesiones privilegiadas en cuentas miembro
  («RootSession may not be assumed by root accounts»): la comprobación se hizo con `guillermo`;
  (2) ReservArte no salía en el portal porque Identity Center en una región de activación opcional solo
  gestiona cuentas que la tienen activada. Arreglo desde CloudShell: `aws organizations
  enable-aws-service-access --service-principal account.amazonaws.com` (acceso de confianza de
  Account Management) y `aws account enable-region --region-name eu-south-2` para ReservArte; tras
  `ENABLED`, la asignación se reenvió y apareció.
- Evidencia: portal de acceso con las dos cuentas; consola de ReservArte como
  `AdministratorAccess/guillermo`; `get-region-opt-status` → `ENABLED`; presupuesto «En buen estado».
- Pendiente: dominio (`869f6r785`), correo raíz de ReservArte al dominio propio, y en la Fase 6
  presupuesto mensual de ≈ 40 € (avisos al 80 % y 100 %) y un rol de solo lectura para el día a día.

### 2026-11-11 — `869fpqh6j` IA de documentación en Devin: `AGENTS.md` (PR #129)

- Guillermo deja Cursor y usa Devin como IA de documentación. Las instrucciones permanentes pasan de
  `.cursor/rules/ia-documentacion.mdc` a `AGENTS.md`, en la raíz (Devin lo carga solo, hasta 16 KiB;
  el fichero ocupa 4 KiB). La regla de Cursor y la carpeta `.cursor/` se retiran, para no tener dos
  copias. `plantillas/instrucciones-ia-documentacion.md` lleva el mismo texto; `gestion.md` §9 y el
  invariante «Documentación» de `CLAUDE.md` apuntan a `AGENTS.md` y a Devin.
- Novedad respecto a Cursor: sección «Git» para Devin (rama `docs/<tema>` desde `develop`, PR contra
  `develop` con `docs:`, sin push directo ni merge, sin tocar nada fuera de `Documentation/`). Con
  Cursor el commit lo hacía Guillermo a mano. **Guillermo no ha confirmado todavía esa sección de
  forma expresa** (el PR está mergeado con ella).
- Sin código de la aplicación: batería sin reejecutar. Evidencia: CI en verde en el PR
  (`build-test-format` y `lint-build`); `dotnet build` de `develop` tras el merge, 0 avisos y 0 errores.
- En la misma sesión, puesta a punto del Windows (no es parte del PR): WinNAT reservaba los rangos
  5386-5485 y 5486-5585, que pisaban el 5432 de PostgreSQL y el 5555 de la API. Con WinNAT parado,
  `netsh int ipv4 add excludedportrange protocol=tcp startport=<puerto> numberofports=1
  store=persistent` para los dos. Después, API arrancada en Development: 6 migraciones aplicadas
  (`dotnet ef migrations list` sin pendientes), esquema `hangfire` (12 tablas), configuración del
  piloto y ficha de empleado de `guille@svalero.com`; `/health` 200 y `/swagger` 200.
- ClickUp: la tarea está en la lista Technical Specs (Docs), así que su estado final es `publish`.
- Ciclo: `empieza` a las 10:35, PR a las 10:37 y merge a las 11:14 (11-nov).

### 2026-10-06 — `869d7f5zq` Recordatorios: programación con Hangfire (PR #128)

- Paso 5.5 (trabajo del 5-oct; merge el 6-oct). `IReminderService.ScheduleForAppointmentAsync` se
  llama al confirmar una cita y al editarla: crea un `ReminderLog` `pending` por recordatorio vigente
  y canal y encola un job de Hangfire para su hora (`ReminderSchedule.SendAtUtc`: hora del centro
  menos la antelación; fuera de la franja, al inicio de la franja de ese día). `ReminderJob` fija el
  tenant de sus argumentos y vuelve a mirar la cita al dispararse (`ProcessDueAsync`): por eso no se
  cancelan jobs al mover o cancelar una cita. El envío es la 5.6: hoy el aviso queda `pending`.
- Decisión de Guillermo (H-50): almacenamiento de Hangfire en PostgreSQL con `Hangfire.PostgreSql`
  1.21.1 (LGPL-3.0, como `Hangfire.Core`; arrastra Dapper y Dapper.AOT, Apache-2.0), en el esquema
  `hangfire` de la misma base. Cierra el punto D de H-37.
- `AddBackgroundJobs`: `Hangfire:Storage:Provider` = `PostgreSql` o `None` (vacío no arranca; `None`
  solo en Development). Recordatorio por defecto del piloto en `DevSeeder` y `seed_demo` (email 24 h
  antes, de 09:00 a 21:00).
- Evidencia: build sin avisos, format 0; unit backend 661/661 (+29), integración 202/202 (+9, con la
  cola capturada: horas exactas en UTC, reprogramación sin duplicados, Canarias, centro equivocado);
  Hangfire real sobre `ra_hangfire` (borrada): job `Scheduled` para las 12:17:00Z y `Succeeded` a su
  hora, con Npgsql 10.0.3. CI en verde. E2E sin reejecutar.
- Queda abierto: solo las citas confirmadas tienen avisos, y las confirmadas antes del PR no; si la
  cola falla al confirmar, el aviso se pierde (solo log, sin barrido); en producción el usuario de la
  base debe poder crear el esquema `hangfire`; dashboard sin exponer hasta la 5.8.
- Ciclo: ≈ 13 min de trabajo entre `empieza` (5-oct 14:06) y el PR (14:19); merge el 6-oct a las 07:11.

### 2026-10-05 — `869d7f5wx` Recordatorios: entidades y migración (PR #127)

- Paso 5.4, primera subtarea del bloque `869d7edh9`. Se mapean `MessageTemplate`,
  `ReminderConfiguration`, `ReminderLog` y `ConfirmationToken` (bocetos en `Ignore`, con
  `OrganizationId` entero): `OrganizationId` Guid propio y query filter cerrado, catálogos como
  constantes con CHECK, migración `AddReminders` y `create` regenerado. Sin API ni envío todavía.
- Decisiones (H-49, aprobadas con el PR): claves `int` en vez de los `Guid` del boceto; `both` solo en
  la configuración y un `ReminderLog` por canal, con índice único por cita, recordatorio y canal
  (idempotencia del job); `SentAt` nulo hasta el envío; únicos solo entre vigentes; cascada desde la
  cita y `Restrict` en plantilla y recordatorio; sin datos demo hasta la 5.5.
- Evidencia: build sin avisos, format 0, sin cambios de modelo pendientes; unit backend 632/632 (+10),
  integración 193/193 (+19, `ReminderSchemaTests` contra PostgreSQL: CHECK, únicos, borrados y
  aislamiento); base desechable `ra_reminders` (drop → create ×2 → demo ×2) con 8 CHECK, 8 FK y 13
  índices, y la API arrancada contra ella con los endpoints existentes en 200. CI en verde. E2E sin
  reejecutar (no cambia la SPA ni ningún endpoint).
- Aprendido: en PostgreSQL un `ON DELETE RESTRICT` que salta da `23001`, no `23503`; un nombre de
  índice generado de más de 63 caracteres se trunca con `~` (se le dio `HasDatabaseName`).
- Queda abierto: guardar el token de confirmación en claro o su hash (decidir en la 5.6); sembrar la
  plantilla y el recordatorio por defecto del piloto (5.5).
- Ciclo: ≈ 16 min según los commits `empieza` (13:47) y merge (14:03).

### 2026-10-05 — `869f6r71x` Configuración del centro en la SPA y zona horaria desde la API (PR #126)

- Paso 5.3. Pantalla `/configuracion` (`SettingsPage` + `SettingsForm`, VeeValidate + Zod con los
  rangos de la API): zona horaria (Península y Baleares o Canarias; otra ya guardada se conserva),
  cancelación tardía y no presentaciones antes de bloquear, en un PUT completo. La entrada del Área de
  administración solo la ven Admin y Manager.
- `organizationStore` da la zona del centro (`Europe/Madrid` mientras no carga o si falla) y desaparece
  `CENTER_TIME_ZONE`: `absence-dates.ts` la recibe como argumento y `AbsenceList`, `AbsenceDialog` y
  `AllergyTestPanel`, por la prop `timeZone`. Con esto H-18 y D-19 quedan cerradas también en la SPA.
- Decisión de Guillermo (5-oct, añadida a H-48): la lectura de la configuración se abre a cualquier
  rol autenticado; la escritura sigue en Admin y Manager.
- Fuera de alcance, con subtarea en backlog (`869fc1a48`): el recordatorio por email que nombraba la
  tarea, a la espera de su API (`869d7f6aa`, 5.8).
- De paso: `services.spec.ts` fallaba a ratos en Chromium en `develop` (6 de 8) por un
  `getByLabel('Categoría')` ambiguo mientras se cerraba el diálogo; corregido con `exact`.
- Evidencia: unit backend 622/622, integración 174/174 (cuatro casos de 403 pasan a dos de «leen pero
  no cambian»), unit frontend 238/238 (+22), E2E 270/270 (+21) en tres navegadores; lint, build y format
  en verde; CI en verde. Chromium real sin red simulada contra la API sobre `ra_settings` (borrada):
  PUT 200 de la admin, ausencia de 16:00 a 20:00 guardada como 15:00Z-19:00Z con el centro en Canarias,
  y 403 sin cierre de sesión para la empleada. La extensión de Chrome no estaba conectada.
- Queda abierto: una empleada puede abrir `/configuracion` por URL y leer (guards por rol, 6.3); los
  dos umbrales siguen sin aplicarse en el backend.
- Ciclo: ≈ 20 min según los commits `empieza` (13:25) y merge (13:45).

### 2026-10-05 — `869f74u7y` OrganizationSettings mínimo y zona horaria por centro (PR #125)

- Paso 5.2. Entidad `OrganizationSettings` (una fila por centro, `OrganizationId` único, query filter
  cerrado, FK `Restrict`) con `TimeZone` (IANA), `CancellationHoursThreshold` y `MaxNoShowsBeforeBlock`;
  migración `AddOrganizationSettings`, `create` regenerado y fila del piloto en `seed_demo` y en
  `DevSeeder` (también en bases ya sembradas). `GET|PUT /api/v1/organization/settings` (Admin o Manager).
- `IBusinessClock` (scoped, una consulta por petición) sustituye el `Europe/Madrid` fijo en
  `AvailabilityService`, `ServiceAvailabilityService` y `AppointmentBookingService` (ventana de la
  clienta, cita activa y avisos de alergia). Deuda de H-18 y D-19 cerrada en el backend.
- Decisiones (H-48): un centro sin fila funciona con los valores por defecto y el primer PUT la crea;
  el PUT reemplaza la configuración entera; solo zonas IANA que el servidor resuelva
  (`UnknownTimeZone`); rangos 0-720 h y 1-99; los tests que cambian la configuración usan un centro
  propio (`CreateOrganizationAsync`).
- Evidencia: build sin avisos, format 0, sin cambios de modelo pendientes; unit backend 622/622 (+27),
  integración 176/176 (+16); base desechable `ra_settings` (drop → create ×2 → demo ×2) con la API real
  contra ella (200 admin, 400 `UnknownTimeZone`, 403 empleada y clienta, 401 sin token); con el centro
  en `Atlantic/Canary`, una ausencia de 10:00Z a 11:00Z bloquea las 10:00 y no las 11:00. CI en verde.
  E2E sin reejecutar (la SPA no cambia).
- Queda abierto: la SPA conserva su zona fija (`CENTER_TIME_ZONE`) y el GET es solo de Admin y Manager
  (lo decide 5.3, `869f6r71x`); los dos umbrales se guardan pero no se aplican (`869f7axeg`,
  `869f2gtyv`); la ventana de reserva sigue en `Organizations`; dos primeros PUT simultáneos del mismo
  centro dan 500 al segundo.
- Ciclo: ≈ 25 min según los commits `empieza` (08:13) y merge (08:38).

### 2026-10-02 — `869f6r5vy` Filtros de tenant cerrados y ámbito de sistema (PR #124)

- Paso 5.1. Los 20 query filters pasan a «ámbito de sistema, o tenant resuelto e igual»: sin
  organización, ninguna fila (antes, todas). `AppDbContext.EnterSystemScope(reason)` (con contador,
  exige motivo) y `AppDbContext.ForSystem(options, reason)` para tests y herramientas son el único
  camino para ver varios centros. El `DevSeeder` trabaja en él y ya no usa `IgnoreQueryFilters()` (no
  queda ninguno en el código). `BackfillCustomerProfiles` ya no existía.
- Tests: 6 ficheros de unitarios pasan a `ForSystem` para preparar y comprobar datos; los dos que
  fijaban el comportamiento abierto se reescribieron; 2 de integración simulan el futuro job contra
  PostgreSQL.
- Evidencia: unit backend 595/595, integración 160/160; 6 mutaciones cazadas (la del seeder sobrevivía
  mientras usaba `IgnoreQueryFilters()`); la API real resiembra sin duplicados.
- Queda sin hacer, a decisión de Guillermo: un test que vigile que `EnterSystemScope` solo se usa en el
  seeder y en los jobs.
- Ciclo: ≈ 11 min según los commits `empieza` (14:42) y merge (14:53).

### 2026-10-02 — Cierre de la Fase 4 (bloque «Gestión: empleados, clientes y servicios», `869d7edt7`)

- Entregado: componentes base y `DataList` (3.8 y 3.9, PRs #111 y #113, del 1-oct); empleados con
  horario y ausencias (PR #119) y los servicios que presta cada uno (PR #120); clientes (PR #121) y su
  ficha completa con consentimientos, alergias y bloqueo (PR #122); catálogo de servicios con
  variaciones (PR #123). Sin Figma propio salvo la lista y la ficha de usuario: el resto, con el
  estilo de la app.
- Decisiones: H-47 (retirar el consentimiento de datos da de baja la ficha). Guillermo pidió al
  revisar 4.1b y 4.2b, la foto del empleado como deuda (`869faz11u`) y ficha de empleado para su
  cuenta. El dashboard (`869d7fc7e`) salió del bloque: tarea suelta `869fb3r11`, opcional en la Fase 6.
- Arreglos de paso: cambiar de pestaña recargaba las fichas (y perdía lo editado);
  `agenda.spec.ts` cerraba la sesión con la API real en marcha.
- Métricas: ≈ 62 h de plan en ≈ 4 h 40 min de reloj (≈ 13 veces); 5 PRs el 2-oct. Batería al
  cierre: unit backend 592, integración 158, unit frontend 216, E2E 249.
- Previsión: MVP probable hacia el 20 de noviembre de 2026 (antes, 4 de diciembre); MVP ≈ 70 %,
  proyecto ≈ 35 %.
- Prompt de documentación: `prompts/2026-10-02-fase-4-gestion.md` (incluye lo pendiente de la
  auditoría de octubre y ADR-041 para H-47).

### 2026-10-02 — `869d7fc6b` Servicios: lista y ficha (PR #123)

- Paso 4.3, sin Figma propio (patrón de las fichas). Lista `/servicios` con categoría, duración y
  precio, filtros de estado y categoría (las retiradas no se ofrecen) y baja con confirmación. Ficha
  con Datos (`ServiceForm`: categoría nueva en `CategoryDialog`, prueba de alergia con antelación; los
  números vacíos son «falta», no 0) y Variaciones (ajuste con signo y total resultante; aviso si la
  duración quedaría en 0 o menos). Sin cambios de backend.
- Fuera: tarifas por nivel (el piloto no las aplica), paquetes y gestión completa de categorías.
- Evidencia: unit frontend 216/216, E2E 249/249; 6 mutaciones cazadas; contra la API real (servicio y
  categoría de prueba, de baja).
- Ciclo: ≈ 1 h 51 min del `empieza` (11:32) al merge (13:23), con una pausa por el límite de uso.

### 2026-10-02 — `869fazwwe` Ficha de clienta completa: consentimientos, alergias y bloqueo (PR #122)

- Paso 4.2b, pedido por Guillermo al aprobar el PR #121. API y pantalla para dar y retirar
  consentimientos (Admin y Manager; retirar conserva `grantedAt`; **retirar `data_processing` da de
  baja la ficha**, H-47, con confirmación en la SPA), alergias (alta, edición y baja lógica, todo el
  personal) y bloqueo con motivo (Admin y Manager). Sin migración.
- `DevSeeder.EnsureAdminEmployeesAsync`: ficha de empleado para `guille@svalero.com` (sin horario ni
  servicios), también en bases ya sembradas.
- Evidencia: unit backend 592/592, integración 158/158, unit frontend 209/209, E2E 234/234; 6
  mutaciones cazadas; contra la API real con la clienta de prueba (id 10, queda de baja).
- Punto abierto, llevado como comentario a `869f6r7b3`: «Reactivar» no exige el consentimiento de
  datos porque las altas con Google no tienen ninguno.
- Ciclo: ≈ 36 min del `empieza` (10:54) al merge (11:30).

### 2026-10-02 — `869d7fc34` + `869d7fc51` Clientes: lista y ficha (PR #121)

- Paso 4.2, sin Figma propio (patrón de Empleados, por indicación de Guillermo). Lista `/clientes` con
  foto, categoría, «Bloqueado» y «De baja», filtros de estado y categoría y baja con confirmación.
  Ficha con Datos (alta con consentimientos RGPD, `data_processing` obligatorio, sin tarjeta
  guardada; al editar, solo lectura), Notas con autora, Alergias (última prueba y registro en hora del
  centro; alergias solo lectura) y Citas (historial con «Ver más»).
- API: `CustomerNoteDto.EmployeeName` (la ficha la ve todo el personal; la lista de empleados no).
- Arreglo de paso en la ficha de empleado (venía del PR #119): cambiar de pestaña la recargaba y se
  perdía lo editado; el `watch` observa ahora una clave de texto. E2E de regresión.
- Evidencia: unit backend 583/583, integración 150/150, unit frontend 205/205, E2E 225/225; 5 de 6
  mutaciones cazadas (la sexta era una línea redundante, retirada); contra la API real (la prueba de
  alergia de Carmen se devolvió a vacío). Queda «Prueba Cliente Claude» (id 10), de baja.
- Guillermo, al aprobar: `guille@svalero.com` debe tener ficha de empleado (sin ella no firma notas) y
  para el piloto hacen falta la edición de consentimientos, alergias y bloqueo (la API no la tiene).
- Ciclo: ≈ 22 min del `empieza` (10:21) al merge (10:43).

### 2026-10-02 — `869faz10y` Servicios que presta cada empleado (PR #120)

- Paso 4.1b, pedido por Guillermo al aprobar el PR #119. `GET|PUT /api/v1/employees/{id}/services`
  (Admin y Manager; el PUT reemplaza el conjunto: baja lógica de lo que sale, reactivación con su
  nivel, altas con nivel 1; servicio inexistente, retirado o de otro centro → 400 `serviceIds[i]`
  `UnknownService`; un Manager no toca a un Admin). Pestaña «Servicios» en la ficha: catálogo activo
  por categoría, solo casillas (decisión de Guillermo: sin nivel visible). El alta lleva a ella.
- Antes, la tabla `EmployeeServices` solo la rellenaba el seeder: un empleado dado de alta desde la
  app no salía en ninguna reserva.
- Evidencia: unit backend 582/582, integración 149/149, unit frontend 194/194, E2E 198/198, 6
  mutaciones cazadas; contra la API real con María (la reserva la incluye al asignar; el nivel 5 se
  conserva al quitar y volver a poner; servicios restaurados).
- ClickUp: tarea creada al recuperar el cupo (la rama empezó como local provisional); deuda de la
  foto del empleado en `869faz11u`.
- Ciclo: ≈ 1 h 19 min del `empieza` (09:01) al merge (10:20), con la espera del cupo de ClickUp.

### 2026-10-02 — `869d7fbyt` + `869d7fc0h` Empleados: lista, ficha, horario y ausencias (PR #119)

- Paso 4.1. Lista `/empleados` según Figma «CRUD» (`387:56720`) con la foto a la izquierda (petición de
  Guillermo; iniciales si no hay), el rol y un filtro Activos/De baja; «Eliminar» = baja lógica con
  `ConfirmDialog`. Ficha `/empleados/:id` y `/empleados/nuevo` según «Detalle usuario» (`387:56778`)
  más la fecha de alta; pestañas en la URL: Datos, Horario (`ScheduleEditor`, lunes = 0, semana
  entera en un PUT) y Ausencias (hora de Madrid ↔ UTC con `CENTER_TIME_ZONE`). El alta lleva a
  Horario. Nuevos `Avatar` y `apiPagedRequest`; páginas con carga diferida (el bundle inicial superaba
  los 500 kB).
- Arreglo de paso: `agenda.spec.ts` cerraba la sesión si la API real estaba en marcha (llamada sin
  simular → 401 con el token falso); ruta de reserva, regla anotada.
- Evidencia: unit 191/191, E2E 195/195 con axe, 6 mutaciones cazadas, recorrido contra la API real
  (tramos y ausencias comprobados en la API, cambio de hora incluido). Queda en la base del Mac
  «Prueba Ficha Claude» (id 8), de baja.
- Guillermo, al aprobar: añadir en la ficha un módulo con los **servicios que presta** cada empleado
  (la tabla `EmployeeServices` existe y la usa el cálculo de huecos, pero no tiene API) y llevar la
  **foto del empleado** a deuda.
- Ciclo: ≈ 29 min del `empieza` (08:20) al merge (08:49).

### 2026-10-01 — Cierre de la Fase 3 (bloque «Agenda, reserva y modales», `869d7edvq`)

- Entregado (30-sep y 1-oct, PRs #105-#118): cimientos del frontend (URL relativa, Vitest, vue-i18n 11,
  componentes base, listado de gestión), navegación plana con la pantalla de Usuario, Mis citas y
  Contacto, API y pantalla de reserva, listado de citas del personal y CancelModal. Fuera del plan:
  Contacto por anchos, admin de Google en desarrollo y el bug de Mis citas.
- Decisiones: H-42 (pantallas de la clienta), H-43 (sin usuarios genéricos), H-44 (la clienta reserva
  y modifica la suya), H-45 (una sola pantalla de reserva y un listado en vez de agenda y wizard),
  DP-07 (FullCalendar, tras el MVP).
- Cancelado o trasladado: agenda (3.10), wizard (3.12), AppointmentCard (3.11), RescheduleModal (3.13)
  y arrastre (3.15); la lista de espera, a post-piloto (`869fakvt9`).
- Métricas: 14 tareas en dos días; ciclos de 7 min a 1 h; ≈ 79 h de plan. Pendiente ≈ 180 h; MVP
  probable hacia el 4 de diciembre de 2026. Avance: MVP ≈ 59 %, proyecto ≈ 30 %.
- Prompt de documentación: `prompts/2026-10-01-fase-3-frontend.md` (ADR-036 a ADR-039).

### 2026-10-01 — `869d7fcfy` CancelModal (PR #118)

- Paso 3.14: `CancelAppointmentDialog` con selector de motivo (de clienta o de personal, propuestos por
  Claude) y «Otro motivo» con texto; sin penalización en el piloto. En «Cancelar» de Mis citas (que no
  hacía nada) y en el detalle del listado del personal (`canCancel`). 3.15 cancelada por decisión de
  Guillermo (colores hechos, arrastre descartado).
- Evidencia: unit 162/162, E2E 171/171 con axe, 3 mutaciones cazadas, contra la API real (estado,
  quién canceló y motivo comprobados en la base). Las citas 13 y 14 de la base del Mac, creadas con la
  cuenta de Google de Guillermo, no se tocaron.
- Ciclo: ≈ 8 min del `empieza` (16:14) al merge (16:22).

### 2026-10-01 — `869fajn7g` Listado de citas del personal (PR #117)

- Encargo de Guillermo tras el bug de Mis citas: el personal consulta las citas en el Área de
  administración. Sin diseño en Figma (estilo de la app). `/citas` con vistas de día, semana (lunes a
  domingo) y mes elegidas por Guillermo, navegador por bloques, «Hoy», filtro por empleada, color por
  estado, detalle (`AppointmentDetailDialog`) con acciones según estado y rol, y «Modificar» →
  `/reservar?cita=<id>` (modifica esa cita y vuelve al listado). «Citas» del Área de administración
  abre el listado.
- 3.11 cancelada (cubierta); de 3.15 quedan hechos los colores y el arrastre se propone descartar.
- Evidencia: unit 161/161, E2E 165/165 con axe, mutaciones cazadas, recorrido contra la API real con
  citas de prueba (retiradas).
- Ciclo: ≈ 19 min del `empieza` (15:53) al merge (16:12).

### 2026-10-01 — `869fajbw0` Bug: Mis citas mostraba al personal las citas de las clientas (PR #116)

- Reportado por Guillermo: tras reservar como personal, Mis citas enseñaba la cita de la clienta (la API
  da al personal el centro entero). Criterio: Mis citas solo con las citas de la cuenta como clienta; el
  personal las consultará en el listado del Área de administración.
- Corrección: `authStore.currentUserId` (usuario o `sub` del token, `jwt.utils.ts`) y `customerId` en
  Mis citas y en la cita activa propia de `useBooking`. Esto cierra además un riesgo mayor: el personal
  que recargaba `/reservar` podía modificar la próxima cita de otra clienta.
- Evidencia: unit 146/146, E2E 144/144 (uno reproduce el caso), 2 mutaciones cazadas, caso reproducido
  contra la API real; citas de prueba retiradas.
- Ciclo: ≈ 7 min del `empieza` (15:41) al merge (15:48).

### 2026-10-01 — `869fagpyg` Pantalla de reserva y modificación (PR #115)

- `/reservar` (Figma `387:56629`, H-44 y H-45): servicio, calendario `BookingCalendar` (Reka UI,
  lunes primero, hoy en `primary`, días con hueco en `accent`, pasados y fuera de ventana
  deshabilitados), huecos por empleada (`EmployeeAvailability`, dos por fila), `CustomerPicker` y
  «Cita para: …» para el personal, diálogo «modificar o crear» y «Cita reservada» → Mis citas. Lógica
  en `useBooking`; `apiRequest` común en `lib/api`. La abren Mis citas («Reservar Cita» y «Modificar»)
  y «Citas» del Área de administración (fuera `/citas`).
- Hallazgos: el personal no tenía cómo llegar a la reserva («Citas» apuntaba al stub); tras recargar,
  la pantalla actúa como clienta hasta `869f6r6hc`.
- Revisión de 3.11, 3.13 y 3.15 (pedida por Guillermo): solo 3.13 cancelada (cubierta); 3.11 y 3.15
  siguen porque no hay vista de citas del personal. DP-07: FullCalendar se queda hasta el MVP.
- Evidencia: unit 134/134, E2E 141/141 con axe, 7 mutaciones cazadas, flujos de clienta y personal
  contra la API real (citas de prueba retiradas), capturas a 393 px.
- Ciclo: ≈ 17 min del `empieza` (15:16) al merge (15:33); estimada en 12 h.

### 2026-10-01 — `869fagpx9` API de reserva (PR #114)

- Backend de la pantalla de reserva (H-44: la clienta reserva y modifica la suya; H-45: una sola
  pantalla de citas, agenda 3.10 y wizard 3.12 cancelados). Ventana por organización (6/10 semanas,
  migración `AddOrganizationBookingWindows`, CHECK 1-52), `availability/by-service` y `/days`
  (`IServiceAvailabilityService`, tres consultas por empleado y `SlotGrid` compartido con
  `AvailabilityService`), reserva por la clienta (del token, una activa → 409 `APT_ACTIVE_EXISTS`,
  fuera de ventana → 400 `OutsideBookingWindow`, ajena → 404, sin notas), semilla de servicios,
  asignaciones y horarios (`DevSeeder` también en bases sembradas).
- Hallazgo: `DevSeeder` no sembraba horarios (solo `data/demo`): en una base creada por la API nadie
  tenía huecos.
- Evidencia: unit 568/568, integración 145/145 (11 de reserva), 6 de 7 mutaciones (la otra,
  equivalente), base desechable con los scripts y respuestas HTTP por rol; base del Mac migrada.
- Incidencia: un `git push` se quedó colgado en la red; repetido con `GIT_TERMINAL_PROMPT=0`.
- Ciclo: ≈ 22 min del `empieza` (14:49) al merge (15:11); estimada en 10 h.

### 2026-10-01 — `869d7fbxn` Listado de gestión: DataList + useDataList (PR #113)

- Paso 3.9. Diseño pasado por Guillermo: Figma «CRUD» `387:56720` (no era una tabla con columnas:
  `HeroBanner` + filas `ListItem`). `useDataList` (búsqueda con espera, página, filtros, descarte de
  respuestas atrasadas) y `DataList` (cabecera, filas, carga, vacío, error y paginación; la paginación y
  los estados no están en Figma). `ListItem` con nombre que parte en dos líneas y botones con nombre
  propio; buscador de `HeroBanner` con nombre accesible y márgenes de Figma.
- Decisión H-43: sin gestión de usuarios genéricos; «Usuarios» → «Clientes» (`/clientes`), fuera
  `/usuarios`, `869fabu4y` cancelada.
- Evidencia: unit 127/127 (15 nuevos), E2E 126/126, 5 mutaciones cazadas, axe y captura a 393 px en
  una página de muestra temporal en los tres navegadores.
- Ciclo: ≈ 15 min del `empieza` (13:55) al merge (14:10), sin contar la espera del diseño.

### 2026-10-01 — `869faedz3` Administrador de Google en desarrollo (PR #112)

- Encargo de Guillermo antes de la 3.9: `takervare@gmail.com` como Admin solo social (sin contraseña;
  la API vincula Google por email), en `DevSeeder` y `data/demo`. `DevSeeder` deja de ser «todo o
  nada»: siembra la organización si no hay ninguna y después asegura los admins de Google siempre.
- Hallazgo: en el Mac la cuenta ya existía como clienta (alta social del 30-sep). Decisión de
  Guillermo: pasa a Admin, conserva el vínculo y su ficha queda de baja lógica; aplicado y comprobado.
- Corregido de paso el comentario de `Customer.cs` (advertencia de la IA del 30-sep).
- Evidencia: unit backend 568/568, integración 134/134 (4 nuevos), 3 mutaciones cazadas, scripts de
  `data/` dos veces sobre base desechable y API contra ella. Incidencia: el primer arranque contra la
  base del Mac no aplicó el ascenso y el segundo sí; causa no confirmada (probable binario anterior a
  recompilar tras una mutación).
- Ciclo: ≈ 11 min del `empieza` (13:42) al merge (13:53).

### 2026-10-01 — `869d7fbuf` Componentes UI base sobre Reka UI (PR #111)

- Paso 3.8, con la altura de línea de `Text` integrada (decisión de Guillermo). Sin diseño de estos
  componentes en Figma (la búsqueda solo da librerías de otros clientes): por decisión de Guillermo,
  `styles-reference.html` + tokens. `Input`, `Select`, `Dialog`, `Tabs`, `Badge`, `Table` (piezas
  nativas) y `Toaster` (en `App.vue`, por fin muestra `uiStore.addToast`). `reka-ui` fijada a 2.9.7.
- Hallazgo: `Text` heredaba el 1,5 del preflight de Tailwind (Figma usa `normal`, ≈ 1,14 en Georgia);
  además tailwind-merge descarta `leading-*` si detrás llega un tamaño de letra, así que se añade tras
  combinar. Títulos de Contacto: 105 y 137 px, como en Figma.
- Excepciones de prueba documentadas: `aria-hidden-focus` de los focus proxies de `ToastViewport` con
  avisos visibles; foco atrapado no comprobable en WebKit (Tab de macOS).
- Evidencia: unit 112/112, E2E 126/126, 5 mutaciones cazadas, axe y teclado en una página de muestra
  temporal en los tres navegadores, `npm ci` limpio.
- Ciclo: ≈ 45 min del `empieza` (12:49) al merge (13:31); estimada en 10 h.

### 2026-10-01 — `869fabu5a` Mapa, ruta de Usuarios y Contacto por anchos (PR #110)

- Respuestas de Guillermo al PR #109 (H-42): mapa de Google con «Calle Bolonia, 4, Zaragoza (50008)»
  en `config/center.ts` (provisional hasta `869fabu4m`) y «Usuarios» a un stub `/usuarios` (pantalla en
  `869fabu4y`).
- Ampliada en el mismo PR a petición de Guillermo: Contacto según su diseño por anchos (Figma
  `387:57554`, 375-1440): mapa centrado con ancho y alto por corte, bloque alineado, 48 px sobre el
  segundo título, filas de 60 px y sangría del horario. Los cortes de Figma que no son de Tailwind (576,
  992, 1200) van con `min-[…]:` en esos componentes, sin redefinir los breakpoints del proyecto.
- Evidencia: unit 83/83, E2E 126/126 (18 nuevos de medidas), 4 mutaciones cazadas, medidas en el
  navegador en los 6 anchos y capturas comparadas con Figma. Los E2E simulan `www.google.com`.
- Pendiente fuera de alcance: `Text` usa la altura de línea del navegador y Figma el 100 %; los títulos
  salen algo más altos en todas las pantallas.
- Ciclo: ≈ 20 min del `empieza` (12:26) al merge (12:45), con la ampliación incluida.

### 2026-10-01 — `869faaunu` Pantallas Mis citas y Contacto (PR #109)

- Encargo de Guillermo fuera del orden del plan (entre 3.7 y 3.8). `/mis-citas` con la próxima cita
  (Figma `387:56617`) o el estado vacío (`387:56660`), leyendo `GET /api/v1/appointments` y eligiendo
  en la SPA la primera `pending`/`confirmed` no empezada; `/contacto` (`387:56672`) con los
  componentes que ya existían y los datos del centro en `src/config/center.ts` (la API no los da).
  Aterrizaje tras login, 2FA y OAuth, y la raíz `/`, en `/mis-citas`; fuera el stub del panel.
- Decisiones: H-42 (destinos de los CTA, mapa, «Usuarios», «Mi cuenta»). Tareas nuevas: `869fabu4m`
  (contacto del centro desde la API), `869fabu4y` (pantalla de Usuarios) y `869fabu5a` (dirección y
  ruta de Usuarios). Comentados `869d7fch0` y `869d7fcfy` con su uso desde Mis citas.
- Hallazgo: el personal también aterriza en Mis citas y la API le da la agenda de todo el centro, así
  que ve la siguiente cita del centro; Guillermo lo deja así hasta su propio inicio.
- Evidencia: unit frontend 83/83, E2E 108/108 con axe, 6 mutaciones cazadas; contra la API real,
  Carmen ve «6 Oct - 10:00h» y Sofía el estado vacío (citas y horario de prueba retirados después);
  capturas a 393 px comparadas con Figma.
- Ciclo: ≈ 15 min del `empieza` (11:57) al merge (12:11), con el PR revisado al momento;
  estimada en 5 h.

### 2026-10-01 — `869ep9p36` Reconciliación de layouts (PR #108)

- Fuera `DashboardLayout`, `Sidebar`, `Header` y el `AuthLayout` huérfano: las rutas privadas son
  pantallas planas bajo el BottomNav global. La pantalla de Usuario (`/cuenta`, Figma `387:56701`) es
  el acceso a la gestión: «Área de administración» (Admin, Manager y Employee) y «Área de usuario».
- Componente nuevo `ui/menu` y token `highlight` (cabeceras de sección, semántica propia aunque
  coincida con `primary-hover`); chevron único con `currentColor`. Primeros textos con claves i18n.
- Decisiones: «Cerrar sesión» como última opción del Área de usuario (no está en Figma; confirmada
  por Guillermo el 1-oct); el área de administración no se ve tras recargar hasta `869f6r6hc`.
  Abierta: «Usuarios» → `/clientes`.
- Evidencia: unit frontend 70/70, E2E 78/78 con axe, 4 mutaciones cazadas, captura a 393 px comparada
  con Figma. `dotnet build` en `develop` tras el merge: 0 errores.
- Ciclo: del `empieza` (30-sep 12:25) al merge (1-oct 10:18); estimada en 5 h.

### 2026-09-30 — `869f6r6dk` vue-i18n 11 (PR #107)

- vue-i18n 9.14.5 (sin soporte) → 11.4.12, con versión exacta; `src/i18n/index.ts` sin cambios (ya
  usaba `legacy: false`). Flags de compilación en `define` de `vite.config.ts`
  (`__VUE_I18N_LEGACY_API__: false`): bundle −13,7 KB (−5 %). Primer test de la integración (4).
- Evidencia: unit frontend 63/63, E2E 63/63, consola limpia en develop y en la rama, CI verde;
  mutaciones de `globalInjection` y `locale` cazadas; la de `legacy: true` es equivalente con el flag
  (la caza al activar también el flag).
- Hallazgo: ningún componente usa i18n (textos escritos a mano; 4 claves en `locales/es`). La regla
  de frontend lo recoge: lo nuevo con claves, lo existente al tocarlo. Migrar ya lo existente sería
  tarea aparte, sin crear.

### 2026-09-30 — `869eqxm8z` Tests unitarios de frontend con Vitest (PR #106)

- Vitest 5.0.2 + `@vue/test-utils` 2.5.1 + happy-dom 20.14.5, con versión exacta. `vitest.config.ts`
  hereda la config de Vite; `tsconfig.vitest.json` hace que `npm run build` tipe los tests.
  Convención: `__tests__/*.spec.ts` junto a cada módulo. Paso «Tests unitarios (Vitest)» en
  «Frontend CI / lint-build» (el nombre del check no cambia).
- 59 tests: interceptor de `client.ts` con el adaptador de Axios (14), política de contraseña del
  backend en los tres esquemas (29), `authStore` (6), formato (6) y `Button` (4).
- Evidencia: 8 mutaciones cazadas; un spec mal tipado rompe el build; lint sin avisos; E2E 63/63
  tras `npm ci` limpio; licencias revisadas (MIT, ISC, Apache-2.0, BlueOak-1.0.0).
- Incidencia: el npm local 11.6.2 (Node 24.11) borró del lockfile `@emnapi/core` y `@emnapi/runtime`
  (peer opcionales del binario WebAssembly de Rolldown) y el `npm ci` del CI falló. Regenerado desde
  el lockfile de `develop` con npm 11.20.0; lección en `frontend.md` («Dependencias y lockfile»).
- `frontend.md` corregida también en lo que dejó desfasado el PR #105.

### 2026-09-30 — `869f6r69b` Un solo mecanismo de URL de la API (PR #105)

- Primer paso de frontend de la Fase 3. La SPA llama a `/api/...` en su mismo origen: Axios sin
  `baseURL`, reto OAuth relativo y `returnUrl` desde `window.location.origin`. Proxy de Vite hacia
  `API_PROXY_TARGET` (sin prefijo `VITE_`; por defecto `http://localhost:5555`) con `changeOrigin`, así
  que el `redirect_uri` de OAuth no cambia. Fuera `VITE_API_BASE_URL` y `VITE_APP_URL`: esta última
  también se incrustaba en el bundle desde el `.env` local.
- Hallazgo: `page.route` resuelve el CORS de las respuestas simuladas, así que las cabeceras CORS de
  los mocks nunca hicieron falta y los E2E no podían detectar un cliente apuntando a otro origen.
  Nuevo `e2e/api-origin.spec.ts`, que comprueba la URL real de las peticiones.
- Evidencia: lint y build a 0; E2E 63/63; 3 mutaciones cazadas en los tres navegadores; por el
  proxy, login 200, 404 con envelope y reto de Google con el mismo `redirect_uri`; bundle sin
  localhost propio. Guillermo completó el login con Google y comentó las variables en el `.env` del Mac.
- Ciclo: ≈ 1 h 10 min del `empieza` al merge (estimada en 3 h).

### 2026-09-30 — Cierre del bloque «Sistema de Citas» (`869d7edau`)

- Entregado (16 al 30-sep): dominio y migración (`869d7f4f1`, `869d7f4j8`), repositorio
  (`869d7f4n4`), disponibilidad (`869d7f4rd`), máquina de estados (`869d7f4xf`), API de citas
  (`869d7f519`), tests de cancelación y aislamiento (`869d7f53r`), historial de la clienta
  (`869f2gn91`) y prueba de alergia (`869f9cu2x`). Salieron del bloque, canceladas y trasladadas en
  la limpieza: lista de espera, contador de no-shows, penalización y promoción de categoría.
- Decisiones: H-40 (alta de citas por el personal) y H-41 (prueba de alergia con aviso sin
  bloqueo; DELETE = baja lógica).
- Prompt de documentación: `prompts/2026-09-30-citas.md` (vol. 1 §3.1.5, §5.1, §5.2 y §5.2.2;
  vol. 2 §9.9; estrategia de testing; ADR-034 y ADR-035). Incluye los acumulados de las cuatro
  tareas de esta tanda.
- Métricas y previsión en `plan.md`: primer trabajo de producto medido, con un sesgo de estimación
  de unas 2-6 veces; MVP probable hacia el 11-ene-2027; avance del MVP ≈ 41 %.
- Sin demo: el bloque no deja nada visible para el centro. La demo va al cerrar la Fase 3, con la
  agenda.
- Prompt aplicado el mismo día (`5d9bf11`). Advertencias de la IA revisadas: el vol. 3 y el vol. 2
  §9.9 van a la auditoría de octubre; el comentario desfasado de `Customer.cs`, verificado, se corrige
  en el próximo PR de backend; `869f6ae9h` frente a `869f7axdq` no es un error del código (la
  primera es la subtarea original cancelada).
### 2026-09-30 — `869f9cu2x` Prueba de alergia previa (PR #104)

- Decisiones de Guillermo (H-41): fecha de la última prueba en la ficha de la clienta; aviso sin
  bloquear; no caduca.
- `Customer.LastAllergyTestAt` (timestamptz, UTC; migración `AddCustomerLastAllergyTest`).
  `PUT /customers/{id}/allergy-test` (personal; con zona; futura → 400 `InFuture`).
  `AppointmentDetailDto.warnings` (`AllergyTestMissing`, `AllergyTestTooLate`) en alta, edición y
  GET, calculados al leer y comparados en UTC con la hora de la cita pasada por la zona del negocio.
- Evidencia: 9 tests de integración (130/130), unit 568/568; 6 mutaciones cazadas (sin aviso de
  prueba ausente, `<=`, fecha futura aceptada, sin filtro `RequiresAllergyTest`, sin avisos en el
  GET y hora tratada como UTC); `create` y seed dos veces sobre `ra_alergia` y API arrancada (ausente
  → 47 h tarde → 48 h sin aviso); CI verde.
- Lección: al restaurar una mutación con `mv` del backup, MSBuild reutilizó el binario mutado (la
  fecha de modificación queda por detrás) y dio un fallo falso en un test y en el runtime. Restaurar
  con `touch` después, o con `cp`.

### 2026-09-30 — `869f2gn91` Historial de citas de la clienta (PR #103)

- `GET /api/v1/customers/{id}/history`: citas activas en cualquier estado, de la más reciente a la más
  antigua, paginadas y con líneas (`AppointmentDetailDto`); solo personal (Customer → 403); clienta
  inexistente o ajena → 404; una de baja conserva su historial. `IAppointmentRepository.
  GetCustomerHistoryAsync` y `IAppointmentBookingService.GetCustomerHistoryAsync`.
- Evidencia: 5 tests de integración (121/121), 3 mutaciones cazadas, CI verde.
- Al reponerse la cuota se leyeron las descripciones de `869d7f519`, `869d7f53r` y `869f2gn91`: las dos
  últimas coincidían con lo hecho; `869d7f519` pedía DELETE = cancelar y penalización en `/cancel`
  (se hizo baja lógica y sin penalización; anotado para confirmarlo con Guillermo).
- ClickUp puesto al día (ver `estado.md`); deuda `869f9cu2x` (prueba de alergia) creada bajo Citas.

### 2026-09-30 — `869d7f53r` Tests de cancelación y aislamiento de citas (PR #102)

- Sin cuota de ClickUp: alcance deducido del plan («sin penalización», que va en `869f7axdq`) y de lo
  que ya cubrían los unitarios de la máquina de estados. Sin cambios de producción.
- 19 tests por HTTP y contra PostgreSQL: cancelar o marcar no-show libera el hueco; los datos de la
  cancelación se guardan y devuelven tal cual (motivo recortado, fecha UTC con `Z`, autor, tipo); 409
  al cancelar dos veces o editar una cancelada; 400 en `reason`; 404 a una clienta sobre la cita de
  otra; las 8 rutas sobre una cita de otro centro dan 404 y la dejan intacta; sin reservas con
  clienta, empleada o servicio ajenos; disponibilidad de una empleada ajena → 404.
- El escenario de citas pasa a `Infrastructure/AppointmentScene.cs` (`CreateAppointmentSceneAsync`).
- Evidencia: integración 116/116, CI verde; mutaciones: repositorio sin tenant (9 fallos; hizo falta
  quitar también el filtro global: dos capas), canceladas ocupando hueco (2), motivo sin recortar (1).

### 2026-09-29/30 — `869d7f519` API de citas (PR #101)

- Primer paso de la Fase 3. La descripción de ClickUp no se pudo leer (cuota): alcance del vol. 1
  §3.1.5 y §5.1 y de `historial.md`, con cuatro decisiones de Guillermo (H-40): crea y edita solo el
  personal; cualquier fecha, también pasada; precio = base + variación (las empleadas no tienen
  nivel); `CreatedById` en la cita (resuelve H-16).
- `AppointmentsController` sobre dos servicios: `AppointmentBookingService` (nuevo: lista, ficha,
  alta, edición y baja) y `AppointmentService` (transiciones, sin tocar). Capacitación por
  `EmployeeServices` (400 `EmployeeNotQualified`), `CUST_BLOCKED`, hueco con `EnsureSlotAvailableAsync`
  (409), edición solo en `pending`/`confirmed`, fin a medianoche o después → 400. Migración
  `AddAppointmentCreatedBy` (escalar sin FK, como `CancelledById`).
- Evidencia: unit 568/568, integración 97/97 (16 nuevos), 0 avisos, CI verde; 4 mutaciones cazadas;
  `create` y seed dos veces sobre `ra_citas`; runtime con los datos demo (201, 409, agenda, fila con
  `CreatedById`).
- Fuera, a propósito: prueba de alergia previa (propuesta como deuda), tarifas por nivel,
  notificaciones y pago. Carrera conocida en altas simultáneas (restricción de exclusión pendiente).
- Lección: `dotnet format` parte los `with` largos de forma ilegible; mejor una variable intermedia.

### 2026-09-29 — `869f8hpfj` AWSSDK.Core corregida (PR #100)

- `AWS.Logger.SeriLog` 4.0.2 ya era la última y arrastraba `AWSSDK.Core` 4.0.0.32, afectada por
  GHSA-9cvc-h2w8-phrp (corregida en 4.0.3.3): se fija `AWSSDK.Core` 4.0.102.7 (Apache-2.0) en la API,
  con un comentario sobre cuándo quitarla. `AWSSDK.CloudWatchLogs` 4.0.8.4 admite `[4.0.0.32, 5.0.0)`.
- Evidencia: ningún paquete vulnerable en los 7 proyectos; build en Release con **0 avisos** (antes 4
  NU1901); 566/566 y 81/81; `deps.json` y la DLL en 4.0.102.7; sonda temporal (sin commitear) que
  carga el sink `AWSSeriLog` de la configuración de Production y escribe un evento sin excepciones.
- Hallazgo anotado para la Fase 6: `appsettings.Production.json` tiene `Serilog:Region` en
  `eu-west-1`; con D-29 es `eu-south-2`.
- Lección: antes de «subir el paquete padre», comprobar si existe una versión que lo arregle; si no,
  fijar la dependencia transitiva y verificar el rango que admite el paquete intermedio.

### 2026-09-29 — `869f8ewx5` Artefactos de Playwright fuera del repo (PR #99)

- El PR #98 (en `869f8pmpn`) corrigió las reglas del `.gitignore` de `reservarte-web` y sacó
  `playwright-report/`, pero `test-results/.last-run.json` seguía en el índice: `git rm --cached`.
- Evidencia: `git check-ignore -v --no-index` casa con `/test-results/` (línea 27); con el fichero
  reescrito a mano, `git status` vacío; 0 artefactos de Playwright versionados; CI verde.
- Al hacer pull, git borra el fichero del disco; Playwright lo recrea en la siguiente ejecución.
- ClickUp sin cuota: `done` y comentario, pendientes en `estado.md`.

### 2026-09-29 — Cierre del bloque «Migración a PostgreSQL» (`869f8pm99`)

- Entregado: fechas en UTC en la frontera de la API (`869f8pmnm`, PR #91), cambio del motor con
  emails normalizados, búsquedas sin distinguir mayúsculas y `data/` para psql (`869f8pmpa`, PR #92),
  y los dos equipos en PostgreSQL 18.6 (`869f8pmpn`, fix del `.gitignore` en PR #98). Con él, la
  Fase 2 queda terminada.
- Decisiones: D-28 (motor) y H-37 (A2, B1, PostgreSQL 18, Hangfire en la Fase 5). ADR-033 pedido en
  el prompt; ADR-031 (tests) y ADR-032 (plataforma) ya aplicados en `61ed752`.
- Definición de hecho: tareas cerradas (en ClickUp, `869f8pmpn` y la épica pendientes de la cuota);
  CI en verde en `develop` (`61ed752`); prompt entregado (`prompts/2026-09-29-postgresql.md`, que
  recoge también las advertencias del prompt de cimientos); previsión recalculada.
- Métricas: ≈ 20 h estimadas; reloj de commits 14, 29 y 30 min (el de `869f8pmpa` no incluye el
  trabajo anterior a su commit de inicio). Pendiente ≈ 276 h; MVP probable hacia el 18 de enero de
  2027. Avance sin cambios.
- El prompt deja sin tocar las notas históricas «Runtime (PR #nn): SQL Server…»: son registros de
  estado para la auditoría de octubre.
- Nada visible para el centro: sin demo.

### 2026-09-29 — `869f8pmpn` PostgreSQL en el equipo Windows (PR #98 para el fix colado)

- Cierre de la migración a PostgreSQL (épica `869f8pm99`, D-28) en el segundo equipo. Sin rama para la
  tarea en sí: solo entorno local, nada de código. El único cambio versionado salió de un hallazgo y
  fue por rama y PR.
- Requisitos instalados por Guillermo: **SDK .NET 10** (`10.0.401`, banda de `global.json`, runtimes
  10.0.12) junto al 8, y **`dotnet-ef` 10.0.12**. Sin el SDK 10, cualquier `dotnet` dentro del repo
  fallaba con «A compatible .NET SDK was not found».
- Contenedor `reservarte-pg` (`postgres:18`, **PostgreSQL 18.6**) en `127.0.0.1:5432`, volumen
  `reservarte_pgdata`, base `reservarte`. Contraseña y User Secrets escritos por Guillermo en su propia
  terminal, nunca en el chat ni con el prefijo `!` (que los habría dejado en el transcript).
- **SQL Server retirado del Windows:** contenedor `reservarte-sql` y volumen `reservarte_sqldata`
  borrados. No queda ninguna cadena de SQL Server en los User Secrets.
- Credenciales de Google puestas también en este equipo: `Authentication:Google:ClientId` y
  `:ClientSecret`, verificadas contra las claves que lee de verdad
  `ReservArte-API/Extensions/ExternalAuthExtensions.cs:24` y `:31` (el proveedor solo se registra si
  `ClientId` no está vacío).

**Hallazgo colado como fix (PR #98):** las tres reglas de Playwright de `reservarte-web/.gitignore`
(`test-results/`, `playwright-report/`, `playwright/.cache/`) llevaban el prefijo redundante
`/reservarte-web/`. Dentro de ese `.gitignore`, una barra inicial se resuelve contra el directorio que
lo contiene, así que apuntaban a `reservarte-web/reservarte-web/…` y no casaban con nada: por eso
`playwright-report/index.html` estaba versionado y cada ejecución de E2E ensuciaba el árbol. Quitado el
prefijo y sacado el informe del índice con `git rm --cached` (el fichero se queda en disco). Salió al
reejecutar los E2E de esta tarea; Guillermo pidió colarlo como fix en vez de abrirle tarea propia.

**Evidencia:**
- `20260929073713_InitialCreate` en `(Pending)` → aplicada y registrada en `__EFMigrationsHistory`.
- **24 tablas** en el esquema, coincidencia exacta con `data/schema/create_ReservArteDB.sql`. No hay
  tablas de roles de Identity, igual que en la referencia: el catálogo `Roles` es propio.
- API en `http://localhost:5555`, `/health` → 200. `POST /api/v1/auth/login` de `guille@svalero.com`
  → **200**, envelope correcto, rol `Admin`, `mfaRequired: false`.
- El 404 de una ruta inexistente (`/api/auth/login`, sin `v1`) llegó con envelope y
  `GEN_NOT_FOUND`, lo que confirma de paso el PR #97 en este equipo.
- Fix verificado por contraste: `git check-ignore -v` no casaba con ninguna de las tres rutas antes y
  casa con las tres después; tras 57/57 E2E el árbol ya no muestra el informe como modificado.
- CI del PR #98 en verde: `build-test-format` (1m 40s) y `lint-build` (18s). `npm run lint` sin avisos.

**Batería (equipo Windows, contra PostgreSQL 18.6):** unit **566/566** · integración **81/81**
(Testcontainers) · E2E **57/57**. Idéntica al Mac.

**Deuda anotada, no tocada:** `dotnet build` avisa de **NU1901** (`AWSSDK.Core` 4.0.0.32,
vulnerabilidad de gravedad baja, GHSA-9cvc-h2w8-phrp) en `ReservArte-API` y en los tests de
integración. Pendiente de llevar al backlog.

**Pendiente en ClickUp por cuota:** el conector agotó su límite diario (100/100) durante el arranque de
sesión, así que `869f8pmpn` no pasó por `in development` ni a `shipped`, y el PR #98 no tiene
comentario. Anotado para aplicarlo al reponerse.


### 2026-09-29 — `869f6r4ww` Plataforma de producción del piloto (DP-01 → D-29)

- Sesión de decisión, sin código ni rama. Análisis en `analisis-plataforma.md` con cuatro opciones:
  A (vol. 1: Fargate + ALB + CloudFront + RDS, ≈ 65-80 €/mes), B (EC2 + Docker Compose + Caddy + RDS,
  ≈ 35-45 €), C (Azure Container Apps + Flexible Server, ≈ 25-40 €) y D (VPS autoalojado, descartada);
  Scaleway sin PostgreSQL 18.
- Decisión de Guillermo: **B con RDS** en `eu-south-2`, con **A como vía de escalado**. Descartado
  PostgreSQL en contenedor con datos en S3 (S3 no es un disco de bloques); la base autoalojada solo
  para staging sin datos reales.
- Precios verificados con la lista oficial de AWS en `eu-south-2`: ≈ 40 $/mes (≈ 35 €), ≈ 32 € con la
  base reservada, frente a los ≈ 133 € del vol. 3. Paso 6.10 de ≈ 30 h a ≈ 20 h.
- ADR: la IA de documentación ya tenía ADR-013 (errores), ADR-016 (tests, «SQL Server») y ADR-021
  (plataforma, «decidir antes»). Se corrigió el prompt del 29-sep: sin ADR nuevo para errores (H-38
  implementa D-13), ADR nuevo que sustituye a ADR-016 (H-39) y ADR nuevo de plataforma (D-29, que
  desarrolla ADR-021). Numeración por el siguiente libre, sin reservar el 031.
- ClickUp: comentarios de ajuste en 10 tareas de Infra (región, sin ALB, EC2 en vez de Fargate,
  comodín DNS, copias de RDS probadas, AWSSDK.Core se sube en vez de quitarse). La reestructuración
  (sacar ALB + CloudFront de la Fase 6, renombrar) espera el OK de Guillermo.
- Lección: antes de pedir un ADR, mirar el índice de `Documentation/adr/`; los ADR aceptados no se
  reescriben, se sustituyen.

### 2026-09-29 — Cierre del bloque «Cimientos de la API» (`869f6r5r2`)

- Entregado: mapa único de errores y `ApiControllerBase` (`869f6r81n`, PR #95), manejador global de
  excepciones (`869f74u70`, PR #96) y envelope en model binding, 404 y 405 (`869f1k17q`, PR #97).
  Con la red de `869f6r5ng` (PR #93) y `869f2gh37` (PR #94), el contrato HTTP queda cubierto por
  81 tests de integración.
- Decisiones: H-38 (contrato de errores) y H-39 (tests de integración con PostgreSQL real); ADR-032
  y ADR-033 pedidos en el prompt (el 031 queda para PostgreSQL).
- Definición de hecho: subtareas en `shipped`; CI en verde en `develop` (`c80deff`); prompt
  entregado (`prompts/2026-09-29-cimientos-api.md`, que incluye también `869f6r5jf` y la depuración de
  la estrategia de testing §3.1); previsión recalculada en `plan.md`.
- Métricas: 8 tareas de la Fase 2 en el día; las cinco de esta tanda, estimadas en 25 h, en unas
  2 h 50 min de reloj (sesgo ≈ 9 veces, sin aplicar al plan). Pendiente ≈ 289 h; MVP probable hacia
  el 22 de enero de 2027. Avance sin cambios (MVP ≈ 39 %, proyecto ≈ 20 %).
- Nada visible para el centro: no hay demo que proponer.

### 2026-09-29 — `869f1k17q` Envelope en model binding, 404 de ruta y 405 (PR #97)

- Medido antes con una sonda: los 400 de model binding salían como ProblemDetails (inglés, detalles
  del parser, campos `$.password` y `request`); 404 de ruta y 405, vacíos.
- `InvalidModelStateResponse` (`InvalidModelStateResponseFactory`): 400 `GEN_VALIDATION_FAILED` con
  detalles `InvalidJson` (ruta JSON en camelCase), `MissingBody` (`field: "body"`, sin el `request` del
  framework) e `InvalidFormat` (ruta o consulta), con mensajes fijos en español.
- `ApiStatusCodePages` (`UseStatusCodePages`): 404 `GEN_NOT_FOUND` y 405 `GEN_METHOD_NOT_ALLOWED`
  (código nuevo del catálogo, con `Allow`), solo bajo `/api` y con la respuesta vacía.
- Evidencia: unit 566/566, integración 81/81 (11 nuevos), CI verde; mutaciones cazadas (6 y 3
  tests); runtime de auth 17/18; la SPA no lee ProblemDetails.
- Cierra el bloque `869f6r5r2` (cimientos de la API) con `869f6r81n` y `869f74u70`.

### 2026-09-29 — `869f74u70` Manejador global de excepciones (PR #96)

- `GlobalExceptionHandler` (`IExceptionHandler`) tras `UseSerilogRequestLogging`: 500
  `GEN_INTERNAL_ERROR` con envelope y `meta.requestId`, excepción al log con su RequestId; tipo y
  mensaje en `error.details` solo en Development, nunca la traza; 499 si el cliente corta; no toca una
  respuesta ya empezada.
- `ApiErrorWriter`: el middleware de tenant (400/403), el rate limiter (429) y los eventos de
  JwtBearer (401/403) escriben con el mapa único. Solo quedan a mano los dos 400 de MFA (`869en8a17`).
- Tests: `ApiFactory` fija la clave JWT por fixture para que las variantes de `WithWebHostBuilder`
  acepten los mismos tokens; 8 tests nuevos (500 con un servicio que lanza, 400 de tenant, 429 con
  `Retry-After` en una variante con su propio contador, y el manejador en Production/Staging, 499 y
  respuesta empezada).
- Evidencia: unit 565/565, integración 70/70, CI verde; sin `UseExceptionHandler` falla el test del
  500; runtime de auth 17/18 (el falso positivo de siempre), log sin errores.
- Lección: `/api/v1/legal/versions` está exenta de tenant; para probar la resolución del tenant hace
  falta una ruta que la exija.

### 2026-09-29 — `869f6r81n` Mapa único de errores y base común de controladores (PR #95)

- `ErrorStatusCodes` (`ReservArte-Shared/Api`): los 16 códigos del catálogo con su status; fuera del
  catálogo, 500. Las copias por controlador ya divergían (Auth mandaba a 400 lo desconocido; solo
  Disponibilidad conocía `APT_SLOT_UNAVAILABLE`). `PAY_REDSYS_DECLINED` → 402 (el catálogo admitía
  402/422).
- `ApiControllerBase` (`Meta`, `FromFailure`, `Failure`, `ValidateAsync` con camelCase por tramo) en
  los 10 controladores con envelope: −405/+105 líneas en `Controllers/`. Respuestas manuales a
  `Failure(...)` salvo dos 400 de MFA con `AUTH_INVALID_CREDENTIALS`, dejados a propósito
  (`869en8a17`).
- `AuthResult<T>` retirado (idéntico a `Result<T>`); `869f17y6k` cancelada con comentario.
- Evidencia: unit 565/565 (21 del mapa), integración 62/62 (5 de Auth), CI verde; los tests de Auth
  pasan igual sobre `develop` sin el cambio (worktree); runtime de auth 17/18 antes y después de tocar
  MFA/OAuth, log sin errores; mutación 404→400 cazada por 4 tests.
- Lecciones: (1) en macOS no existe `timeout`: un script que lo usa sale vacío sin avisar; (2) `dotnet
  run` no reenvía la señal a la API: pararla por su binario (`pkill -f bin/Debug/.../ReservArte-API`).

### 2026-09-29 — `869f2gh37` Contratos HTTP de Empleados y Clientes (PR #94)

- Sobre la infraestructura de `869f6r5ng` (PostgreSQL real, no SQLite como proponía la tarea). Sin
  cambios de producción.
- Infraestructura: `TokenForAsync` y `MfaTicketForAsync` emiten tokens con el `IJwtTokenService` de la
  API (no gastan el límite de login y el pipeline los valida de verdad); `ShouldBeEnvelope` comprueba
  el envelope completo; `TestSeed.CreateEmployeeAsync` acepta el rol.
- 23 tests: Clientes (11: 401 con `WWW-Authenticate`, ticket de 2FA y firma alterada, 403 de clienta,
  empleada solo lectura, ciclo completo de Manager y Admin, 400 camelCase, 404, 409) y Empleados
  (12: solo gerencia, Manager frente a Admin, límites sobre uno mismo, baja con lockout, 400, 404, 409).
- Evidencia: unit 544/544, integración 57/57, CI verde; tres mutaciones cazadas (sin
  `[Authorize(Roles)]` en el alta, 403 sin envelope, Manager que crea un Admin).
- Límite comprobado con una sonda (no commiteada): el token de una empleada dada de baja sigue dando
  200 hasta que caduca. Anotado en el PR; no se abre tarea.
- Lección: una mutación cuyo patrón no casa «pasa» sin probar nada; comprobar siempre que el fichero
  cambió antes de leer el resultado.

### 2026-09-29 — `869f6r5ng` Tests de integración con PostgreSQL real (PR #93)

- Adelantada a `869f8pmpn` (Windows) con el OK de Guillermo para seguir en el Mac. Antes, con su OK,
  se retiró del Mac `reservarte-sql` (contenedor, volumen `reservarte_sqldata` y el secreto
  `SqlServerLegacy`).
- Proyecto `tests/ReservArte.IntegrationTests`: `WebApplicationFactory<Program>` en Development
  contra `postgres:18` con Testcontainers.PostgreSql 4.15.0 y Mvc.Testing 10.0.12 (todo MIT).
  Fixture con el centro A (`DevSeeder`) y un centro B, configuración propia que se impone a los User
  Secrets, correos capturados, tokens reutilizados (login 10/h). 34 tests: montaje, aislamiento por
  HTTP, emails y búsquedas (CHECK incluido), repositorio de citas, solapes y zona horaria.
- Hallazgo, arreglado en el mismo PR con el OK de Guillermo: `AvailabilityService.DayExceptionsAsync`
  consultaba con `DateTime` sin `Kind` (500 con Npgsql desde el PR #92) y recortaba instantes UTC
  contra la medianoche local (ausencias desplazadas 1-2 h desde el PR #91). Ahora pasa por
  `Europe/Madrid`.
- `catch` de `Program.cs`: se traga el motivo de un fallo previo a `Build()`; no se toca (código de
  salida 1 de `869f6r5jf`), la fixture explica dónde mirar. CI en dos pasos con su `.trx` cada uno
  (un `LogFileName` fijo se sobrescribía). Deuda nueva: `869f8t7h0` (email con espacios en login).
- Evidencia: unit 544/544, integración 34/34 (también en el CI), format 0; mutaciones: sin anular
  Google falla el test de User Secrets, con solo el arreglo del `Kind` fallan 3 de zona horaria, con
  el código antiguo fallan 3 unitarios.
- Lecciones: (1) la verificación en runtime del PR #92 no pasó por la consulta de huecos: los tests
  de integración cubren endpoints que nadie prueba a mano; (2) `--no-build` tras restaurar un
  fichero de una mutación ejecuta binarios viejos: recompilar; (3) `dotnet sln add` añade plataformas
  x64/x86 a toda la solución: editar el `.sln` a mano.

### 2026-09-29 — `869f8pmpa` Cambio del motor a PostgreSQL (PR #92)

- Segunda tarea de la épica `869f8pm99` (D-28). Npgsql 10.0.3 sustituye a SqlServer (fuera
  `Hangfire.SqlServer` y el pin de `Protocols.OpenIdConnect`); SQL a mano del modelo con comillas
  dobles y booleanos `TRUE`/`FALSE`; las 12 migraciones de SQL Server se sustituyen por
  `20260929073713_InitialCreate` (23 tablas, 46 índices, 22 CHECK, 3 filtros).
- H-37: `EmailNormalizer` en altas, ediciones, registro, alta social y repositorios, con CHECK
  `CK_Customers_EmailLowercase` y `CK_Employees_EmailLowercase`; las 10 búsquedas `LIKE` pasan a
  `ToLower().Contains()` (sin distinguir mayúsculas; `%` y `_` como texto).
- `data/` para psql (`-v db=`, `\gexec`, `setval` en el seed). Reglas (`datos.md`, `backend.md`),
  `CLAUDE.md`, skill `cerrar-tarea`, plantilla de PR y `data/README.md` al día.
- Entorno Mac: contenedor `reservarte-pg` (postgres:18.6, solo `127.0.0.1:5432`, volumen
  `reservarte_pgdata`); cadena en User Secrets y la anterior guardada como `SqlServerLegacy`.
- Evidencia: 543/543 (10 nuevos), E2E 57/57, runtime 21/21 sobre una base creada con los scripts
  (aislamiento, emails, búsquedas, secuencias, `timestamptz`), auth 17/18 (el falso positivo
  conocido de `869en8a17`); esquema idéntico por los tres caminos (236 columnas, 70 índices, 45 FK,
  22 CHECK); scripts idempotentes; CI verde en el PR.
- Lecciones: (1) el recuento inicial de «40 filtros» sumaba las copias de las migraciones: contar en
  las configuraciones; (2) `= 1` sobre booleanos compila y solo falla al aplicar la migración;
  (3) el test de metadatos de un CHECK necesita el modelo de diseño (`IDesignTimeModel`);
  (4) en zsh, un heredoc con una línea `EOF` dentro rompe el comando: escribir con Write o Edit.

### 2026-09-29 — `869f8pmnm` Fechas en UTC en la frontera de la API (PR #91)

- Primera tarea de la épica de PostgreSQL (`869f8pm99`). Medido antes con la API real: el cuerpo JSON
  con desplazamiento pasaba a hora local del servidor (Kind = Local) y SQL Server lo guardaba
  desplazado (fallo existente); las fechas sin zona se aceptaban; las salidas de la base iban sin
  `Z`. La query ya convertía los desplazamientos a UTC (el enlazado usa AdjustToUniversal).
- `UtcDateTimeJsonConverter` en `ReservArte-Shared/Json` (lectura por `DateTimeOffset`, escritura
  siempre UTC con `Z`); sin zona → 400 `MissingTimeZone` en el validador de ausencias y en
  `GetAvailabilityAsync`. Regla en `contrato-api.md`.
- Evidencia: 533/533 (11 nuevos; mutación cazada por 5), E2E 57/57, seis casos HTTP, CI verde en
  `develop` (`5c224f4`).
- Lección: medir el comportamiento real antes de diseñar destapó un fallo que la tarea no preveía.

### 2026-09-29 — `869f6r5jf` Correcciones menores de la auditoría (PR #90)

- Empezada el 28-sep sin cuota de ClickUp, con un alcance provisional sacado de la auditoría y D-19;
  al leer la descripción el 29-sep se añadieron `Ses` en `Email:Provider`, Header y
  `DefaultOrganizationId` solo en Development y el borrado de los cuatro `Class1.cs`.
- Hecho: comentario de `EmployeeRepository`; roles en PascalCase en los datos de test; fuera
  `IpRateLimiting`; `Email:Provider` en lugar de `IsDevelopment()`; `MultiTenantOptions` validadas
  al arrancar; 400 de tenant genérico con el motivo en el log; `Class1.cs` borrados. Hallazgo
  aprobado por Guillermo: `Program.cs` salía con código 0 aunque el host fallara (plantilla de dos
  fases de Serilog sin código de salida) → `Environment.ExitCode = 1`.
- Evidencia: 522/522, E2E 57/57, CI verde (`57a6e33`); en runtime, configuraciones malas → no
  arranca con código 1, también en Staging (con un control válido que sí arranca); SIGINT/SIGTERM
  → 0; `dotnet ef` intacto.
- Lecciones: (1) `dotnet run --no-build` usa Debug y la batería compila en Release: recompilar en
  Debug antes de verificar en runtime (una pasada dio falsos resultados por binarios viejos);
  (2) en bash no interactivo un proceso en segundo plano ignora SIGINT: `set -m` para probar Ctrl+C;
  (3) si una prueba no enseña el motivo del resultado, no demuestra nada: leer el log de cada caso.

### 2026-09-28 — Documentación de la Fase 1 aplicada (`869f6r54r`, `869f6r58r`)

- La IA de documentación aplicó el prompt `prompts/2026-09-28-fase-1.md` (commit `b9ec48d`, solo
  `Documentation/`): ADR-001 a ADR-030, stack .NET 10 en vol. 1 §4.1, Mapperly y EF 10 en vol. 2,
  Kanban y ClickUp actual en vol. 3, cifras corregidas (215.586 € y MRR 1.873, 5.100 y 8.190 €,
  comprobadas), rutas y tarjetas enlazadas, `as const` en el script de instalación y la base legal de
  accesibilidad revisada.
- Advertencias contrastadas: D-13 (épica frente a subtareas, no era un error) y D-17 (guards por
  rol) corregidas en `decisiones.md`, que ahora enlaza cada decisión con su ADR; React Native en el
  presupuesto del vol. 3 y el bloque histórico de testing, acumulados; el análisis legal (Ley
  11/2023, RD 193/2023) pasa como nota a `869f6r7e7` para validarlo con un profesional.

### 2026-09-28 — Cierre de la Fase 1 del plan (red de seguridad y plataforma)

- Entregado: CI de backend y frontend (`869d7ex56`, `869d7ex8r`) con checks obligatorios en `main`
  (`869f6r4t8`, H-34); .NET 10 LTS (`869f6r5ca`); bloque de dependencias `869f6r5eu` cerrado
  (MediatR fuera, Mapperly H-36, AwesomeAssertions H-35 que resuelve DP-03). El proyecto queda sin
  dependencias de pago. La deuda de AWSSDK.Core pasó a la decisión de plataforma (`869f8hpfj`).
- Definición de hecho: tareas de código en `shipped`/`done`; CI en verde en `develop`; prompt de
  documentación entregado (`prompts/2026-09-28-fase-1.md`, con los ADR 001-030 y las incoherencias
  de la auditoría); previsión recalculada. `869d7ecqz` (épica de CI/CD) sigue abierta: tiene los
  pipelines de despliegue, que son de la Fase 6.
- Métricas: 12 tareas del 25 al 28-sep; las 7 de código de la Fase 1 (29 h estimadas) en unas 3 h
  de reloj. Sesgo de estimación ×9 en trabajo mecánico; no se extrapola hasta medir producto.
  Previsión probable del MVP piloto: finales de enero de 2027 (antes, mediados de febrero).
- Lecciones del bloque: medir antes de decidir (DP-03); tests de caracterización antes de cambiar
  una librería (Mapperly); ejecutar el script `create` entero sobre una base desechable (cazó el
  fallo de EF 10); una prueba en rojo por cada guarda de CI.

### 2026-09-28 — `869f6r7yh` FluentAssertions 8 → AwesomeAssertions (PR #89)

- DP-03 medida: FluentAssertions 7.2.2 (Apache-2.0) daba 0 errores y 522/522; AwesomeAssertions
  9.6.0 (Apache-2.0), 30 errores de `using` y, tras el cambio mecánico, 0 y 522/522. Guillermo elige
  AwesomeAssertions (H-35): conserva la API de la 8 y se puede actualizar. Cambio: csproj y 30
  `using`, sin tocar ninguna aserción. Resto de librerías de test ya fijadas y permisivas.
- Evidencia: mutación en `EmployeeMapper` → 3 fallos con mensajes de AwesomeAssertions; 522/522;
  format con código 0; CI verde en `develop` (`cfc961b`).
- Lección: `\b` no funciona en el `sed` de macOS (BSD); para sustituciones con límites de palabra,
  `perl -pi -e`.
- Cierra el bloque de dependencias y licencias (`869f6r5eu`): MediatR, AutoMapper y FluentAssertions
  fuera; el proyecto queda sin dependencias de pago. En la épica queda la deuda `869f8fzha`
  (AWSSDK.Core), que depende de DP-01.

### 2026-09-28 — `869f6r7vw` AutoMapper → Mapperly (PR #88)

- Cuatro mappers estáticos de Mapperly 4.3.1 (Apache-2.0) en `Application/Mapping/` con los mismos
  15 mapeos; servicios sin `IMapper` (35 llamadas) y sin `AddAutoMapper`. RMG012/RMG020 como errores
  de compilación en `ReservArte.Application.csproj`; lo no expuesto se ignora con
  `[MapperIgnoreSource]`. Matiz: `[MapPropertyFromSource]` (FullName) apaga RMG020 en su método.
- Método: primero `MappingCharacterizationTests` (26 casos, entidad completa y DTO esperado escrito
  entero) en verde contra AutoMapper, con mutación que los rompe; después, el cambio, en el que solo
  cambia el punto de acceso del test (sin tocar aserciones). Se retiran los tres tests de perfil.
- Evidencia: 26/26 con los dos mapeadores; guardas RMG012 y RMG020 comprobadas por mutación; 14
  respuestas HTTP idénticas entre `develop` y la rama sobre la base de desarrollo (sin escrituras);
  522/522; CI verde en `develop` (`c5f67f9`). Sin dependencias de producción con licencia comercial.
- Tropiezo: el primer commit de tests no pasaba `dotnet format` (inicializadores en una línea); se
  enmendó antes de subir. Comprobar el formato antes del commit, no después.

### 2026-09-28 — `869f6r7rj` Retirar MediatR (PR #87)

- MediatR 14.1.0, con licencia dual comercial, estaba en `ReservArte.Application.csproj` sin ningún
  uso (ni `IMediator`, ni `IRequest`, ni `INotification`, ni `IPipelineBehavior`, ni `AddMediatR`).
  Paquete fuera; `CLAUDE.md` y `backend.md` lo dan por retirado.
- Evidencia: build estricto sin errores, 506/506, format con código 0, MediatR fuera del grafo
  (`dotnet list package --include-transitive`), API arrancada (health, login 200) y CI verde.

### 2026-09-28 — `869f6r5ca` Migración a .NET 10 LTS (PR #86)

- `global.json` (10.0.100, `latestFeature`); `net10.0` en los seis proyectos; paquetes de Microsoft
  8.0.0 → 10.0.12; Apple OAuth 10.0.0, Serilog.AspNetCore 10.0.0, Swashbuckle 10.2.3, Hangfire
  1.8.25; `Microsoft.IdentityModel.*` en una sola versión, 8.19.2 (convivían 7.7.1 por SqlClient,
  8.14.0 por la referencia directa y 8.19.2 por JwtBearer; `Protocols.OpenIdConnect` fijada en
  Infrastructure). CI con el SDK de `global.json`; `dotnet-ef` 10.0.12.
- Fallos cazados: (1) el `create` de EF 10 se paraba en la migración 7/12 porque EF 10 genera un
  lote por migración y el `UPDATE` a mano de `ScopeEmailAndExternalLoginsToOrganization` usaba una
  columna del mismo lote → envuelto en `EXEC` (regla en `datos.md`); (2) `GetQueryFilter()` obsoleto
  en el test de metadatos → `GetDeclaredQueryFilters()`, con mutación que confirma que sigue cazando.
- Evidencia: 506/506 sobre `net10.0` (local y CI); esquema idéntico por tres caminos (create EF 8,
  create EF 10 dos veces, `database update`): 236 columnas, 70 índices, 45 FK, 20 CHECK y 7 defaults;
  seed sin errores; E2E 57/57; runtime (login, claims, 401/403 con envelope, refresh con rotación,
  2FA TOTP completo, Google de ida y vuelta con cuenta real). CI verde en `develop` (`692c4a9`).
- Hallazgos: el Mac tenía marcadores de posición en las credenciales de Google (Guillermo configuró
  las reales y un secreto nuevo); NU1901 de `AWSSDK.Core` (vulnerabilidad baja, ya existente, el SDK
  10 audita transitivos) → deuda `869f8fzha`; el test de TOTP incorrecto esperaba `AUTH_MFA_INVALID`,
  pero sigue pendiente en `869en8a17` (falso positivo de la prueba).
- Plan: .NET 10 en `develop` el 28-sep, 11 días antes del objetivo (9-oct).

### 2026-09-28 — `869f6r4t8` Checks de CI obligatorios en `main` (sin PR)

- Protección de `main` por la API de GitHub: `build-test-format` y `lint-build` obligatorios
  (`app_id` 15368, GitHub Actions), `strict=false` y `enforce_admins=true` (decisión H-34, elegida
  por Guillermo). Se conservan el PR obligatorio con 0 aprobaciones, sin force push y sin borrado.
  `develop` sigue sin protección (H-32).
- Evidencia: GET de la protección; PR de prueba #84 a `main` con un aviso de lint → `lint-build`
  en rojo y `mergeable_state=blocked`; PR #85 igual que `develop` → verde y `clean`. Cerrados sin
  mergear y ramas borradas. No se intentó mergear el bloqueado: `blocked` es la prueba.
- A tener en cuenta: `main` sigue en «Initial commit» (no ha habido ninguna release). Una rama
  `hotfix/*` sacada de `main` no tiene los workflows hasta la primera release, así que su PR se
  quedaría esperando los checks. Tras la primera release deja de pasar.
- Lección: `gh pr checks` devuelve un código distinto de 0 si hay un check en rojo; en scripts con
  `set -e`, añadirle `|| true`.
- Cierra el bloque de CI de la Fase 1 (`869d7ex56`, `869d7ex8r`, `869f6r4t8`).

### 2026-09-28 — `869d7ex8r` CI de frontend (PR #82)

- `.github/workflows/frontend-ci.yml`, job `lint-build` en `reservarte-web`: Node 24 LTS con caché
  de npm, `npm ci`, `npm run lint -- --max-warnings 0` (línea base 0, Prettier incluido) y
  `npm run build` (`vue-tsc` + `vite`). Mismos disparadores y criterios que el Backend CI;
  `actions/setup-node` v7.0.0 fijada por SHA (MIT).
- Evidencia: los mismos comandos sobre una copia limpia (`git archive`) con código 0; run verde en
  el PR (28 s); pruebas en rojo en el PR desechable #83 (`any` → Lint, `TS2322` → Build, lockfile
  desincronizado → `npm ci`); los dos workflows en verde por push en `develop` (`fa724b0`).
- El lint del CI es más estricto que `npm run lint` en local, donde los avisos no hacen fallar el
  comando.
- Deuda detectada: artefactos de Playwright versionados → subtarea `869f8ewx5` (bajo `869eqxm7w`).

### 2026-09-28 — `869d7ex56` CI de backend (PR #80)

- `.github/workflows/backend-ci.yml`, job `build-test-format` en `ubuntu-latest` con .NET 8.0.x:
  restore, build en Release con avisos como errores (salvo la auditoría NuGet NU1901-NU1904),
  `dotnet test` con artefacto TRX y `dotnet format --verify-no-changes`. En PR a `develop`/`main`,
  push a `develop` y a mano; sin filtro de rutas para poder exigirlo en `869f6r4t8`. Actions
  fijadas por SHA: checkout v7.0.1, setup-dotnet v6.0.0 y upload-artifact v7.0.1 (MIT).
- Evidencia: los mismos comandos en local antes de escribirlo (0 avisos, 506/506, format 0); run
  verde en el PR (1 min 27 s); pruebas en rojo en el PR desechable #81 (CS0168 en Build, test roto
  en Tests, WHITESPACE en Formato); run verde por push en `develop` tras el merge (`7e6ad79`).
- Pendiente conocido: en PR a `main` solo se ejecutará cuando el workflow llegue a `main`; sin
  `global.json` hasta .NET 10.

### 2026-09-28 — `869f6r52d` Nuevo régimen de documentación (PR #79 y commit `147dca9`)

- La IA de documentación trabaja en Cursor: sus instrucciones se cargan como regla de proyecto
  `.cursor/rules/ia-documentacion.mdc` (`alwaysApply`), versionada y válida en los dos equipos; la
  plantilla y la regla llevan el mismo texto. La IA tampoco toca `.cursor/`.
- Cursor le carga también `CLAUDE.md`. Guillermo añadió a la regla la sección «Instrucciones de
  otras herramientas» (solo contexto; manda su regla), commiteada directamente en `develop` con los
  ADR (`147dca9`); Claude Code la sincronizó en la plantilla.
- La IA creó `Documentation/adr/README.md` (numeración, estados, índice vacío) y `plantilla.md`,
  tras pasar la auditoría de coherencia. Sin ADR todavía (`869f6r54r`).
- Lecciones: en modo Ask, Cursor no puede crear ficheros; hay que usar el modo Agent. Y revisar
  `git status` antes de commitear en Cursor, porque se coló el `.mdc` en el commit de documentación.
- Cierra la **Fase 0** del plan.

### 2026-09-28 — `869f6r4hm` Plantilla de PR para un solo desarrollador (PR #78)

- DoD: revisión propia con evidencia + revisión de Claude Code en lugar de reviewer obligatorio;
  casillas nuevas de CI (N/A hasta el pipeline), dependencias fijadas con licencia revisada y
  `estado.md` de la rama. Staging como N/A; la cobertura se sustituye por batería y evidencia.
- Tarjetas Redsys: la tabla copiada tenía un PAN distinto al de la guía (`…0004` frente a
  `…0003`); ahora enlaza a `redsys-development-guide.md` §2 con URL absoluta (las relativas no
  resuelven en el cuerpo de un PR). `npm run test` (inexistente) → `npm run test:e2e`.
- Mismo PR, commit aparte: `.claude/rules/backend.md` apunta la promoción a `869f7axh9`.
- Evidencia: URL de la guía con 200; scripts `lint` y `test:e2e` en `package.json`; 0 apariciones de
  `869f2g02q` en reglas y `CLAUDE.md`; `dotnet build` en `develop` tras el merge con 0 errores.
- Cierra la Fase 0 por la parte de desarrollo; queda `869f6r52d`, de Guillermo.

### 2026-09-27/28 — `869f6r4ec` Re-planificación con la capacidad real (sin PR)

- Línea base con git (ClickUp no sirve: `shipped` no rellena `date_closed` y la ClickApp de tiempo
  en estado está desactivada): 57 PRs en 6 semanas, 41 features, unas 7 por semana y muy irregular.
  El tiempo de ciclo se medirá con los commits `empieza`/`cierra` (`gestion.md` §6).
- Guillermo mantiene el orden de `plan.md`: se descartó adelantar la agenda (2.3 y 3.9 a la Fase 4,
  2.7 a la Fase 6), que ganaba unos 10 días y una demo intermedia.
- Previsión registrada: MVP piloto probable a mediados de febrero de 2027 (optimista mediados de
  enero, pesimista finales de marzo); .NET 10 con objetivo el 9-oct.
- Oleada: estimación y fecha (viernes) en 26 tareas de ClickUp hasta el 6-nov; `869f6r5ca` conserva
  el 6-nov como fecha tope.

### 2026-09-25/26 — `869f74uca` Limpieza y reorganización de ClickUp (sin PR)

- Listas «Active Sprint» renombradas a «Backend» y «Frontend»; Guillermo renombró el espacio Mobile
  y archivó ocho listas vacías (cinco «List», «Bugs», «Architecture Decisions», «Backlog» de
  Frontend).
- Traslados con el patrón H-23: dashboard `869d7f4b4` → `869f7axcv`; penalización `869f6ae9h` →
  `869f7axdq` (bajo Redsys, con los tests de penalización de `869d7f53r`); no-shows `869f2gtyv` →
  `869f7axeg` (bajo `869f6r5y8`); lista de espera `869f2yh9b` → `869f7axfq`; promoción `869f2g02q`
  → `869f7axh9`. Bloque **CRUD Servicios cerrado** (5/5); Citas queda en 5/8. React Native
  `869d7ee7c` cancelada en favor de la PWA (D-20).
- Seis títulos ajustados al alcance del piloto, dos comentarios aclaratorios, cinco tareas de Docs a
  `publish`, `869d7ecpg` a `done` y fechas del plan de mayo retiradas de 16 tareas abiertas.
- Evidencia: filtro de ClickUp de tareas con fecha → la única abierta es `869f6r5ca` (6-nov);
  subtareas de `869d7ed7v` comprobadas (5 `shipped` + 1 `cancelled`); comentario de resultado en
  `869f74uca`.
- Lección: la cuota de 100 llamadas al día del conector es compartida con las sesiones de claude.ai.
  Se agotó a mitad de tarea porque no conté las llamadas que ya había hecho esa mañana la sesión que
  creó 45 tareas. Lo pendiente quedó en `estado.md` y se aplicó al día siguiente. Una limpieza de
  este tamaño gasta unas 75 llamadas.

### 2026-09-25 — `869f6r4ba` Estructura de contexto de Claude Code (PR #77)

- Sustituye el `CLAUDE.md` monolítico (577 líneas) por `CLAUDE.md` corto + `.claude/rules/` con
  ámbito de rutas + `.claude/contexto/` + cinco skills (`estado`, `siguiente`, `cerrar-tarea`,
  `cerrar-bloque`, `traspaso`). Decisiones D-02 y D-27.
- Evidencia (sesión nueva en el Mac): `CLAUDE.md` y `estado.md` cargados al arrancar; `/estado`
  cruza git, `estado.md` y ClickUp; leer `ReservArte-API/Program.cs` carga `backend.md` y
  `contrato-api.md`; `dotnet build` en `develop` con 0 avisos y 0 errores.
- Lección de proceso: el PR se mergeó sin pasar la tarea por `in progress` ni anotar «PR abierto» en
  `estado.md`; el cierre se hizo en la sesión siguiente. La primera tarea del modelo nuevo ya mostró
  que el flujo debe seguir siendo ligero.
- Batería sin cambios (no toca código): unit 506/506; E2E 57/57.

### 2026-09-24/25 — Auditoría y reestructuración del contexto (claude.ai)

- Auditoría completa del proyecto (`auditoria-2026-09-23.md`): metodología 6/10, documentación
  6/10, backend 8/10 y frontend 6/10; MVP ≈ 39 % y proyecto completo ≈ 20 %.
- Guillermo aprobó todas las recomendaciones (D-01 a D-27 en `decisiones.md`) y el modelo de
  trabajo: Claude Code como desarrollador y coordinador, 25 h/semana sin fechas comprometidas,
  Gabriel fuera de la documentación, More Than Brows como piloto con las decisiones de producto
  delegadas en Guillermo, 5555 como convención de puerto y documentación por bloque.
- ClickUp: 45 tareas y subtareas nuevas y 21 dependencias `waiting_on` (orden en `plan.md`). De lo
  existente solo se añadieron dependencias; la reorganización queda descrita en `869f74uca`.
- `CLAUDE.md` reestructurado (tarea `869f6r4ba`): reglas con ámbito de rutas en `.claude/rules/`,
  contexto bajo demanda en `.claude/contexto/`, skills de coordinación en `.claude/skills/` y
  `estado.md` como traspaso entre equipos. Nada del fichero anterior se ha perdido: lo vigente está
  en `CLAUDE.md` y en las reglas, y lo reescrito se conserva abajo con su texto original.
- Errores internos del `CLAUDE.md` anterior, corregidos (los 1, 2, 5 y 7, marcados también en su
  sitio más abajo):
  1. `CustomerPaymentMethod` sigue en `Ignore` hasta `869f2gnbm`, no hasta `869d7f3fw`.
  2. `ServicePhoto` está fuera por alcance de módulo, no porque «necesite `Appointment`».
  3. «Ya existe en frontend: … router con 7 rutas …» estaba desfasado; el estado real está en
     `.claude/rules/contrato-api.md`.
  4. Los estados de ClickUp no incluían `in review`, que el propio flujo usaba; ahora constan los
     de todas las listas.
  5. `draft` es el estado inicial de la lista Docs, no «suciedad».
  6. La sección «Estado actual (2026-09-17)» llegaba en realidad hasta el 2026-09-23.
  7. `OrganizationSettings` ya no llega con `869f2gtyv`: tiene tarea propia (`869f74u7y`) y los
     no-shows esperan a ella.
  8. «No proponer siguientes pasos fuera de turno» se sustituye por las reglas de intervención.
  9. «Moq / FluentAssertions sin fijar versión» metió FluentAssertions 8, de licencia comercial:
     ahora toda versión se fija (D-10).

---

## Registro anterior (verbatim del `CLAUDE.md` hasta el 2026-09-23)

### Estado a 2026-09-23 (sección «Estado actual», iniciada el 2026-09-17)

- ✅ Setup backend y frontend completos.
- ✅ Módulo de Auth backend completo (9/9) + reset de contraseña + consentimiento RGPD.
- ✅ Bloque de UI `869d7edpt` **completo (7/7)**: layouts, páginas de auth (login local, OAuth
  callback, 2FA, registro, forgot/reset) y tests E2E Playwright + axe (24/24).
- ✅ Backend **CRUD Empleados** (`869d7ed2j`) **completo (10/10)**. Hecho: entidades y
  navegaciones, repositorio + migración (`EmployeeAvailabilities`/`EmployeeExceptions` con
  `OrganizationId` y query filters), servicio + validadores + AutoMapper, baja que bloquea la
  cuenta, catálogo canónico de roles (`869f18116`, PascalCase: Admin/Manager/Employee/Customer),
  endpoints CRUD con reglas de rol (`869d7ezz4`) + envelope de los 401/403 (`869f1anz3`),
  disponibilidad y ausencias (`869d7f01b`), invitación por email al dar de alta con reenvío y
  página `/set-password` (`869f17y68`), atomicidad de ficha + cuenta con `IUnitOfWork`
  (`869f1811u`), batería de tests (unit 182/182, E2E 51/51).
- ✅ Query filters globales por tenant en todas las entidades multi-tenant mapeadas (`869f17vet`):
  cierra el canje de un refresh token de una organización en el contexto de otra (verificado en
  runtime antes/después). Batería actual: unit 195/195, E2E 51/51.
- ✅ Scripts SQL de `data/` alineados con las migraciones (`869f17mzg`): `schema/` (creación, generado
  desde EF) y `demo/` (datos demo de desarrollo). Verificado: esquema idéntico al de EF (140 elementos)
  y la API arranca contra una base creada por script sin migrar ni sembrar.
- ✅ Backend **CRUD Clientes** (`869d7ed68`) **completo (6/6)**, cerrado 2026-09-15 (`869d7f3q4` y
  `869d7f3ka` canceladas). Hecho: notas internas (`869d7f3fw`, PR #62), endpoints `/api/v1/customers`
  (`869d7f3bt`, PR #61), `CustomerService` + validadores (`869d7f369`, PR #60); reglas de cuenta mixta en
  «Arquitectura clave»; categoría `new` por defecto. Batería: unit 293/293, E2E 57/57.
  **Trasladado a otros bloques** (dependen de módulos que no existen): `/history` → `869f2gn91` (Citas),
  tarjetas + mapeo de `CustomerPaymentMethod` → `869f2gnbm` (Redsys), no-shows → `869f2gtyv` (Citas).
  Decisiones ya tomadas para no-shows: umbral en tabla `OrganizationSettings` (diseño vol. 1 §5.2,
  `OrganizationId` Guid; `Configuration`/`CancellationPolicy` antiguas se retiran con el módulo de
  Configuración), desbloqueo manual con motivo pone el contador a 0, sin `AuditLog` genérico (`869f2gtz8`).
  Hecho antes: dominio (`869d7f2z5`), esquema + repositorio (`869d7f32r`: query filters, CHECK de
  catálogos con `CatalogCheck`, email único `(OrganizationId, Email)`, un consentimiento vigente por
  finalidad) y alta pública con ficha (`869f1xc2n`: registro y alta social crean la ficha en la
  transacción de la cuenta; `BackfillCustomerProfiles`). `CustomerPaymentMethod` sigue en `Ignore` hasta
  `869f2gnbm` *(corregido 2026-09-24: decía `869d7f3fw`; el mapeo de tarjetas se trasladó a `869f2gnbm`)*; el historial de citas llega con Citas. Demo: `carmen.lopez@example.com` y
  `sofia.ruiz@example.com` (`Cliente123!`) en `DevSeeder` y `seed_demo`.
- ✅ Email único por organización (`869f1xc0u`): índices por organización en `AspNetUsers` y
  `Employees`, clave de `AspNetUserLogins` con `OrganizationId`, sin validador global. Verificado en
  runtime sobre base creada por script (mismo email en dos centros: registro, login y alta de empleada
  OK; duplicado dentro del centro 409). Batería: unit 219/219, E2E 51/51.
- 🚧 Backend **CRUD Servicios** (`869d7ed7v`) **en curso (5/6)**, abierto 2026-09-16. Hecho:
  entidades del catálogo en Domain (`869d7f3wa`, PR #64), persistencia y servicio de aplicación
  (`869d7f3z0`, PR #65: migración `AddServiceCatalog`, las 7 entidades **salen de `Ignore`**,
  `IServiceRepository` + `ServiceCatalogService`), endpoints de servicios (`869d7f42u`, PR #66) y
  escrituras de categorías, variaciones y tarifas (`869f2wtrk`) y **paquetes** (`869d7f45n`:
  `IServicePackageRepository` / `IServicePackageService` propios, porque son un recurso HTTP
  distinto). El catálogo queda completo.
  **Se adelantó al bloque de Citas** (`869d7edau`) porque Citas depende de él:
  `AppointmentServiceItem` y `WaitingList` tienen FK a `Services`, y la duración y el importe de una
  cita salen de `Service.DurationMinutes`/`BasePrice`.
  Alcance: **7 entidades** (`Service`, `ServiceCategory`, `ServiceVariation`, `ServicePricing`,
  `ServicePackage`, `ServicePackageItem`, `EmployeeServiceAssignment`), todas con `OrganizationId`
  **`Guid`** y las hijas con tenant propio + navegación `Organization` (RA-869f17myx). Catálogo
  `EmployeeLevels` (`junior`/`senior`/`expert`) para `ServicePricing.EmployeeLevel`.
  Fuera de alcance: `ServiceProduct` (necesita `Product`), `ServicePhoto` (fuera por alcance de módulo *(corregido 2026-09-24: decía «necesita `Appointment`»; la documentación ya lo había corregido)*),
  `ServicePromotion` (sin subtarea). Batería: unit 344/344, E2E 57/57 (no reejecutados).
  **Decisiones tomadas:** (a) las dos escalas de «nivel» se mantienen **independientes** —
  `ProficiencyLevel` (1-5) es *quién puede* prestar el servicio y `EmployeeLevel` *cuánto cuesta*—,
  sin regla que las ligue; (b) el catálogo es el **primer módulo cuya lectura permite el rol
  `Customer`** (las escrituras siguen siendo Admin|Manager), porque el cliente lo necesita para
  elegir servicio al reservar; revertirlo es una línea (`[Authorize]` → `[Authorize(Roles = …)]`).
  **Decisiones del catálogo** (`869f2wtrk`): dar de baja una categoría **se permite aunque tenga
  servicios** —la baja es lógica, ninguno queda sin clasificar y la categoría retirada sigue saliendo
  en `GET /categories` sin filtro—; y las tarifas se exponen como **upsert por nivel**
  (`PUT …/pricings/{level}`), porque el nivel es su clave natural y el índice único solo admite una
  vigente, así que repetir la llamada actualiza en vez de chocar.
  Pendiente del bloque: solo `869d7f4b4` (dashboard), que **necesita datos de citas** para ser útil,
  así que el bloque queda **parado** hasta que Citas dé de qué medir.
- 🚧 Backend **Sistema de Citas** (`869d7edau`) **en curso (5/12)**, abierto 2026-09-16. Es el núcleo
  del producto y lo desbloqueó el catálogo. Hecho: entidades en Domain (`869d7f4f1`): `Appointment`,
  `AppointmentServiceItem` y `WaitingList` con `OrganizationId` **`Guid`**, la línea de cita y la
  lista de espera con tenant propio + navegación `Organization` (RA-869f17myx). **Siguen en `Ignore`**
  hasta la migración de `869d7f4j8`. Retiradas de `Appointment` las navegaciones a módulos que no
  existen (`PaymentMethod` y `PaymentMethodId`, `Payments`, `Photos`, `ReminderLogs`,
  `ConfirmationTokens`); se conservan `RedsysOrderNumber` y `RedsysPreAuthToken`, que son escalares y
  llevarán índice único en `869d7f4j8`.
  **Decisión de estados (del usuario):** `AppointmentStatuses` tiene **8 valores**, fiel al CHECK de
  diseño de vol. 1 §5.2.2 — la cancelación se desdobla en `cancelled`, `cancelled_by_customer` y
  `cancelled_by_business` — **y se mantiene `CancelledByType`**. El mismo dato vive en dos columnas:
  **`Status` es la fuente de verdad** y la coherencia la debe imponer el servicio al cancelar
  (`869d7f4xf`). Para no repetir los tres literales hay `AppointmentStatuses.Cancellations`, y
  `Terminal` recoge los estados de los que no se sale.
  **Subtarea nueva `869f2yh9b`** (lista de espera: repositorio, servicio y endpoints): se creó al
  alinear `WaitingList`, porque ninguna de las 10 subtareas le daba capa de datos y habría repetido lo
  de los paquetes. El bloque pasó de 10 a **11** subtareas, y a **12** con `869f6ae9h` (ver más abajo).
  Hecho también: **migración `AddAppointments`** (`869d7f4j8`), que mapea las **tres** entidades
  —`WaitingList` **entra en esta migración** (decisión del usuario; la propia descripción de ClickUp
  ya pedía su índice), así que `869f2yh9b` no necesitará migración propia—. `Appointments`:
  `idx_appointments_org_date`, `idx_appointments_redsys_order` **único y filtrado**
  (`WHERE [RedsysOrderNumber] IS NOT NULL`: en SQL Server un único sin filtro solo admite UN nulo, y
  la mayoría de citas no pasan por Redsys), CHECK de los 8 estados y de `CancelledByType` vía
  `CatalogCheck`, más `EndTime > StartTime` e importes ≥ 0. **FK a `Customers` y a `Employees` en
  `Restrict` las dos** (histórico de negocio + los dos caminos en cascada desde `AspNetUsers`);
  `AppointmentServiceItems` cuelga en `Cascade` de su cita y en `Restrict` de `Services`.
  `WaitingList` con `idx_waiting_lists_org_service_priority`, `Cascade` desde `Customers` y
  `Restrict` en el resto. Su tabla nació **en singular** (como el ERD de diseño) y se renombró a
  **`WaitingLists`** a petición del usuario al revisar el PR #70, ya mergeado: el renombrado va en su
  propia migración (`RenameWaitingListToWaitingLists`, PR #71), que arrastra PK, FK, los cuatro
  índices y el CHECK. **Ninguna tabla del esquema va en singular.**
  Hecho también: **repositorio de citas** (`869d7f4n4`, PR #74): `IAppointmentRepository` +
  `AppointmentFilter` en `Domain/Interfaces` y `AppointmentRepository` en
  `Persistence/Repositories` (agenda paginada, detalle con líneas, rango de fechas para la agenda,
  búsqueda por pedido de Redsys). **Ningún método acepta la organización por parámetro** y sin tenant
  resuelto no devuelve nada.
  Hecho también: **disponibilidad** (`869d7f4rd`, PR #75): `IAvailabilityService` en
  `Application/Interfaces` + `AvailabilityService` en `Infrastructure/Services` (la descripción de
  ClickUp pedía `Application/Services/Appointments/`, que el repo no usa en ningún módulo), y
  `GET /api/v1/appointments/availability` en un **`AvailabilityController` propio**, con lectura para
  cualquier rol autenticado (Customer incluido). `GetAvailableSlotsAsync` resta al horario del día las
  ausencias y las citas vivas; `EnsureSlotAvailableAsync` devuelve **409 `APT_SLOT_UNAVAILABLE`** si el
  tramo se sale del horario, pisa una ausencia o pisa una cita, y su `excludeAppointmentId` es lo que
  permitirá reagendar sin chocar consigo misma. Nace `AppointmentStatuses.Blocking`
  (`pending`/`confirmed`/`in_progress`): cancelada, no presentada y completada **liberan** el hueco.
  **Decisiones del usuario:** rejilla de **15 minutos** anclada al inicio de cada tramo del horario (no
  a la hora actual, para que los huecos no se desplacen según cuándo se consulte); **sí** se descartan
  los huecos ya pasados cuando la fecha es hoy, asumiendo **`Europe/Madrid`** —zona fija en el código y
  **deuda conocida** hasta que exista `OrganizationSettings` (`869f2gtyv`; *desde el 2026-09-25, tarea propia `869f74u7y`*); si la máquina no resuelve
  la zona, avisa por log y no filtra—; y controlador propio en vez de adelantar el
  `AppointmentsController` de `869d7f519`. Detalles que no hay que volver a decidir: los intervalos son
  **semiabiertos** `[inicio, fin)` (dos citas contiguas no solapan), todo el cálculo va **en minutos
  desde medianoche** porque `TimeOnly.AddMinutes` da la vuelta al pasar de las 23:59, empleado de baja
  → 404, y `EnsureSlotAvailableAsync` **no mira el reloj** a propósito (registrar una cita que acaba de
  ocurrir lo deciden `869d7f4xf` y `869d7f519`). `TimeProvider.System` queda registrado en DI.
  Hecho también: **máquina de estados** (`869d7f4xf`, PR #76): `IAppointmentService` +
  `AppointmentService` con `ConfirmAsync`, `StartAsync`, `CompleteAsync`, `CancelAsync` y
  `MarkNoShowAsync`, fieles al diagrama de vol. 1 §5.2.2. **Sin endpoints** (son de `869d7f519`).
  Desde un estado terminal no se vuelve atrás → **409 `APT_INVALID_STATE`**; confirmar dos veces
  **no** es idempotente; `Start` exige pasar por `confirmed`. **La coherencia `Status` ↔
  `CancelledByType` se impone por construcción:** el estado de cancelación lo decide quién cancela y
  el tipo se rellena a juego. **Decisiones del usuario:** cancelan el personal **y la clienta dueña**
  de la cita (una clienta sobre una cita ajena recibe **404**, no 403, para no confirmarle que
  existe); y el genérico **`cancelled` no lo escribe nadie** —se sigue aceptando al leer—. Roles:
  Admin/Manager/Employee confirman, empiezan, cierran y cancelan; el **no-show solo Admin o
  Manager**. En las cuatro transiciones fijas el rol se comprueba **antes** de cargar la cita (al
  revés que en `EmployeeService`, donde el permiso depende del dato), para que la diferencia entre
  403 y 404 no sirva para sondear qué citas hay; **`CancelAsync` es la excepción** y carga primero,
  porque el permiso sí depende del dato: hay que saber si la clienta es la dueña. Lo señaló la IA de
  documentación al auditar. `UpdatedAt` lo sella **el repositorio** en `Update()` y `CancelledAt` **el
  servicio** con `TimeProvider`: el servicio sellaba los dos y lo destapó el test de integración.
  **Alcance recortado (decisión del usuario):** la penalización económica al cancelar necesita
  `OrganizationSettings` (`869f2gtyv`) y Redsys (`869d7eden`), así que sale a la **subtarea nueva
  `869f6ae9h`** y el bloque pasa de 11 a **12** subtareas; anotado también en las dos tareas dueñas.
  Batería: unit **506/506**, E2E 57/57 (no reejecutados; la SPA no se toca).
- 📋 Backlog no bloqueante: `869en8a17` (rate limiting + `AUTH_MFA_INVALID`), `869f151x1`
  (2FA en OAuth), `869f1812p` (EmailConfirmed), `869f17y6k` (unificar Result/AuthResult),
  `869f1k17q` (400 de model binding sin envelope), `869f1mqah` (resultados de Identity ignorados en auth), `869f2gh37` (tests de integración HTTP con
  `WebApplicationFactory`), `869f2gtz8` (`AuditLog` transversal).

**`dotnet format` ya es puerta de calidad de verdad** (`869f2pjf8`, cerrada 2026-09-16, PR #72 y
#73): `dotnet format --verify-no-changes` sale **0 avisos y código 0** sobre `develop`. Se eligió el
camino de **alinear el espaciado** (los 113 avisos eran todos `WHITESPACE`, 15 ficheros) y después
se añadió **`.editorconfig`** en la raíz (PR #73), que fija por escrito el estilo real: 4 espacios en
C# y 2 en el frontend, namespaces de ámbito de fichero, llaves Allman, `using` de System primero,
salto de línea final y `_camelCase` en campos privados. Reglas de nombres en `suggestion` a
propósito, para que `format` no falle por un nombre. **`end_of_line` NO se fija para el código**:
con `core.autocrlf=true` el índice guarda LF y el árbol de Windows tiene CRLF, así que fijarlo
rompería el formateo en uno de los dos equipos; de eso se encarga git. Las migraciones quedan
excluidas con `generated_code = true`. A partir de ahora, la casilla del DoD
«el linter no reporta errores nuevos» se marca de verdad, no «sin errores nuevos»: **cualquier
aviso que aparezca lo ha introducido el PR**. Al medirlo, NO encadenar con `| tail`: se leería el
código de salida de `tail` (0) y parecería que pasa.

### Dónde continuar (2026-09-23)

**Bloque Sistema de Citas (`869d7edau`) abierto, 5/12.** Es el núcleo del producto. El catálogo de
Servicios quedó **completo** (5/6) y **parado**: solo le falta el dashboard (`869d7f4b4`), que pide
«citas de hoy por estado», «ingresos del mes» y «próximas citas» y hoy no tendría nada que medir.
Se retomará cuando Citas dé datos.

**`869d7f4j8` cerrada y mergeada (PR #70 + PR #71**, el segundo solo con el renombrado de
`WaitingList` a `WaitingLists` que pidió el usuario al revisar el primero). **Documentación aplicada
y auditada, sin advertencias pendientes** (commits `38071a9` y `ff6d749`): vol. 1 (v9 del esquema,
ERD, `CREATE` reales de las tres tablas), vol. 2 **§9.9**, vol. 3 y estrategia de testing. La segunda
ronda corrigió tres contradicciones que detectó la propia IA de documentación: un texto roto en
vol. 3, la nota de `CustomerPaymentMethod.Appointments` (atribuía el `Ignore` a `Appointment`, que ya
está mapeada) y el motivo de `ServicePhoto` (sigue fuera **por alcance de módulo**, no porque le
falte tabla padre).

**Las dos decisiones que quedaban abiertas, ya resueltas (2026-09-16):**
1. El sketch de `appointments` (vol. 1 §5.2) conserva `redsys_auth_code`,
   `redsys_transaction_type` y `created_by`, que **no existen en la tabla**. Decisión del usuario:
   los dos de Redsys los decide **`869d7eden`** (su dueño natural) y `created_by` lo decide
   **`869d7f519`** al hacer los endpoints, que sabrá si hace falta registrar quién creó la cita; si
   no hacen falta, se **retiran del sketch**. Anotado como comentario en ambas tareas.
   (`payment_method_id` ya tenía dueño: `869f2gnbm`.)
2. ~~`dotnet format`: la línea base de `develop` pasa de 101 a 113 avisos.~~ **Resuelta**: el
   usuario pidió reducirlos y se alineó el espaciado entero en `869f2pjf8` (PR #72). Línea base
   **0**.

**`869d7f4n4` hecha (PR #74):** `IAppointmentRepository` (en **`Domain/Interfaces`**, no en
`Application/Interfaces` como decía ClickUp: manda el precedente del repo) y `AppointmentRepository`
en `Persistence/Repositories`, con `AppointmentFilter`. **Ningún método recibe la organización por
parámetro** —la descripción pedía `GetByDateRangeAsync(orgId, …)`—: el tenant sale de
`ICurrentOrganizationService`, como en el resto de repositorios, y pasarlo por argumento permitiría
leer la agenda de otro centro. `GetByIdAsync` y `GetByRedsysOrderAsync` van **con seguimiento**
(son lecturas para escribir); `GetPagedAsync` y `GetDetailAsync`, `AsNoTracking`.
`GetByDateRangeAsync` **no filtra por estado** a propósito: si una cancelada ocupa hueco lo decide
quien detecte solapes (`869d7f4rd`). **Documentación aplicada y auditada** (`6b58683`): vol. 2 §9.9
con sus **6** decisiones (las 7 son las del mapeo, `869d7f4j8`; lo detectó la IA de documentación al
auditar el prompt de `869d7f4rd`), vol. 1 §3.1.5 y el contrato de `/history`, vol. 3 (3/11) y estrategia de
testing. Corrigió además **dos contradicciones** que detecté al auditar: el árbol de
`Análisis de pantallas y estructura.md` ponía las implementaciones en `Infrastructure/Repositories`
(lo real es `Persistence/Repositories`) y vol. 2 §9.7 seguía diciendo que el historial de citas
«necesita `Appointment`, que no está mapeado».

**Advertencias abiertas que dejó la documentación** (ninguna bloquea; no volver a decidirlas):
- **La descripción de ClickUp de los repositorios pide rutas que el código no usa**
  (`Application/Interfaces`, `Infrastructure/Repositories`). La fuente de verdad es
  **`Domain/Interfaces` + `Persistence/Repositories`**. Copiar la descripción al pie de la letra haría
  nacer fuera de sitio el repositorio de la **lista de espera** (`869f2yh9b`).
- **Ningún repositorio acepta la organización por parámetro.** Es aislamiento por construcción, no un
  detalle de Citas.
- `AppointmentFilter.Status` es **un** valor: listar las tres cancelaciones exige tres consultas o
  ampliarlo a colección cuando el servicio lo pida.
- La puerta de `dotnet format` es **local**: no hay job de CI que la ejecute (se cruza con
  `869eqxm7w`). Igual que los scripts de `data/`.
- Los cuatro `ReservArte-*/Class1.cs` de `dotnet new classlib` siguen ahí (solo se les quitó el BOM).
  Borrarlos es limpieza razonable y **no tiene tarea**.
- El árbol de `Análisis de pantallas y estructura.md` sigue mezclando estructura actual y objetivo
  (`869f2g60e`, lista Docs, en `draft`): solo se alineó el recorte de repositorios.

**`869d7f4rd` cerrada y mergeada (PR #75):** disponibilidad de la agenda, detalle y decisiones en
«Estado actual». Pendiente de que el usuario aplique la documentación.

**`869d7f4xf` cerrada y mergeada (PR #76):** máquina de estados, detalle y decisiones en «Estado
actual». Pendiente de que el usuario aplique la documentación.

**Siguiente en orden: `869d7f519`** (6/12) — endpoints de citas. Después: `869d7f53r` (tests),
`869f2yh9b` (lista de espera), `869f2g02q` (promoción de categoría), `869f2gn91` (`/history`),
`869f2gtyv` (no-shows, que trae `OrganizationSettings`) y `869f6ae9h` (penalización al cancelar,
bloqueada por las dos anteriores).
**Una tarea a la vez, en orden. No adelantar tareas ni proponer siguientes pasos fuera de turno.**
*(Sustituido el 2026-09-24: el orden vigente está en `plan.md`, y las reglas de intervención, que
permiten proponer en momentos acordados, en `CLAUDE.md`.)*

**Criterio del módulo, para retomarlo en otra sesión:** lectura para cualquier rol autenticado
(Customer incluido) y escrituras Admin|Manager; baja lógica idempotente; y las verificaciones con
migración se hacen levantando la API contra una base **desechable** creada con los scripts de
`data/`, nunca sobre `ReservArteDB`. **Cuidado con `regenerate-create.sh`:** usa `--no-build`, así que
hay que compilar antes o genera un `create` sin la migración nueva y **aun así informa de éxito**.
En Windows fallaba entero (`DirectoryNotFoundException` de `dotnet ef`) porque usaba una variable
`TMP`, que ahí **ya es variable de entorno**: se la pasaba a `dotnet ef` como directorio temporal.
Renombrada a `SCRIPT_TMP` en `869d7f4j8`; misma precaución con `TEMP` en cualquier script nuevo.

### Traspaso Windows → Mac (2026-09-17)

**Estado al cambiar de equipo.** `develop` en `6b58683`, **sincronizado con `origin`**, árbol limpio,
`dotnet build` 0/0, `dotnet format --verify-no-changes` **código 0** y batería **432/432**. No hay
ninguna rama de trabajo abierta, ningún PR sin mergear ni base de datos de prueba colgando (solo
`ReservArteDB`). Documentación de todo lo hecho **aplicada y auditada**. Nada a medias.

**Al llegar al Mac:** `git checkout develop && git pull && dotnet build`, y esperar a elegir tarea.
Allí hay que usar `npm run test:e2e` en vez de `npx playwright test`, y **no** hace falta
`MSYS_NO_PATHCONV=1` para `sqlcmd` (eso es solo de Git Bash en Windows). **El shell del Mac es zsh**,
así que los comandos de `data/README.md` del tipo `SQLCMD="docker exec …"` + `$SQLCMD < fichero.sql`
**fallan** (zsh no parte la variable en palabras) y `${PIPESTATUS[0]}` no existe (es `${pipestatus[1]}`,
y leerlo mal da un éxito falso): esos bloques van en un `.sh` con `#!/usr/bin/env bash` y
`set -euo pipefail`, ejecutado con `bash`.

~~**OJO CON LA BASE DE DATOS DEL MAC: se quedó dos migraciones por detrás.**~~ **Resuelto el
2026-09-23**, y de paso una corrección: eran **seis** migraciones, no dos (la base estaba en
`NormalizeRolesToPascalCase`, del 13-sep). Se aplicaron y después, por decisión del usuario, se
**recreó la base entera con los scripts de `data/`** (drop → create → demo) para tener datos demo de
Clientes y del catálogo, que esa base nunca llegó a ver. Quedó con las 12 migraciones, 24 tablas, 2
empleadas con horario, 2 clientas, 2 categorías y 3 servicios; citas y lista de espera vacías, que es
lo correcto porque nadie las siembra. **Efectos secundarios:** desaparecieron las cuentas de prueba
manual (`prueba@test.com`, `rgpd@test.com`, `guillermo.algarate@flat101.es`) y el **2FA** que tenía
`guille@svalero.com`, que ahora entra sin MFA. Comprobación en cualquier equipo:
`dotnet ef migrations list` (marca las `(Pending)`) o `SELECT MigrationId FROM __EFMigrationsHistory`
frente a `ReservArte-Infrastructure/Persistence/Migrations/`.

**Recorrido de esta sesión en Windows.** Bloque de **Citas** (`869d7edau`) de 1/11 a **3/11**:
migración de las tres tablas (`869d7f4j8`, PRs #70 y #71) y repositorio de citas (`869d7f4n4`,
PR #74). Por el camino se cerró la deuda de **`dotnet format`** (`869f2pjf8`, PRs #72 y #73): línea
base de 113 avisos a **0** y **`.editorconfig` nuevo** en la raíz, que fija el estilo del repo. Suite
de 388 a 432. También se arregló `data/schema/regenerate-create.sh`, que **fallaba entero en
Windows**, y se corrigió `data/README.md`.

**Decisiones del usuario tomadas en esta sesión** (no volver a preguntarlas): `WaitingList` entra en
la migración de citas; su tabla se llama **`WaitingLists`** (la entidad sigue siendo `WaitingList`);
los campos `redsys_auth_code` / `redsys_transaction_type` del sketch los decide `869d7eden` y
`created_by` lo decide `869d7f519`; y la línea base de `dotnet format` se alinea en lugar de retirar
la casilla del DoD.

**Suciedad conocida de ClickUp** (limpiar al arrancar el bloque que toque, no antes): `869d7edt7`
sigue en `backlog` con fechas 2026-05-24 → 2026-06-05, ya pasadas; y `869f2g60e` (árbol mezclado de
`Análisis de pantallas y estructura.md`) está en **`draft`**, no en `backlog`. *(Corregido 2026-09-24: `draft` es el estado inicial de la
lista Docs; no es suciedad.)*

**Limpieza pendiente de los repos locales:** en **Windows** quedan **31 ramas locales** ya mergeadas
(las 5 de esta sesión incluidas) y en el **Mac**, **25**. No afectan al remoto; se pueden borrar
cuando apetezca con `git branch -d`.

### Secciones reescritas del `CLAUDE.md` anterior (texto original)

Lo que la estructura nueva reescribió o corrigió, tal como estaba. El resto (arquitectura, contrato
de API, theming y base de datos) pasó literal a `.claude/rules/`.

~~~markdown
# ReservArte — Guía de proyecto para Claude Code

> Este archivo es la memoria permanente del proyecto. Léelo al inicio de cada sesión.
> La documentación exhaustiva vive en `/Documentation`; aquí está el destilado operativo.

## Qué es ReservArte

SaaS **multi-tenant** de gestión de citas para centros de belleza/estética en España.
Monorepo. Backend .NET 8 (Clean Architecture) + frontend Vue 3. Aislamiento por
`OrganizationId`. El software se redistribuirá: cada organización es un tenant con su
propia identidad de marca.

## Estructura del repositorio

- `ReservArte-API/` — capa web/API (controllers, middleware, extensiones, Program.cs)
- `ReservArte-Application/` — DTOs, interfaces, validadores (FluentValidation)
- `ReservArte-Domain/` — entidades, interfaces de dominio
- `ReservArte-Infrastructure/` — EF Core, servicios, persistencia, seeders
- `ReservArte-Shared/` — envelope de API, códigos de error
- `reservarte-web/` — frontend Vue 3 + Vite + TypeScript
- `tests/ReservArte.UnitTests/` — tests unitarios (xUnit + Moq + FluentAssertions)
- `Documentation/` — documentación completa del proyecto (ver más abajo)
- `Documentation/Desing/styles-reference.html` — **hoja de estilos de referencia** (fuente de tokens de diseño)

## Documentación (fuente de verdad — consúltala)

Toda en `/Documentation`. Tres volúmenes principales:
- **Volumen 1 — Análisis** (`reservarte-memoria-1-analisis.md`): dominio, esquema BD, flujos, §4.4 auth, §5.1 contratos de API/config, §12.2 checklist de arranque.
- **Volumen 2 — Implementación** (`reservarte-memoria-2-implementacion-y-desarrollo.md`): §9 detalles técnicos (auth, rate limiting, etc.).
- **Volumen 3 — Planificación**: roadmap y seguimiento de sprints.
- Estrategia de testing, guía de user-secrets y scripts de instalación, también en `/Documentation`.

Los volúmenes los mantiene una **IA de documentación** separada. No los edites directamente:
los cambios de documentación se hacen mediante prompts a esa IA (ver flujo de trabajo).

## Stack y versiones (¡lecciones de pin importantes!)

**Backend:** .NET 8, EF Core 8.0.0, ASP.NET Core Identity, SQL Server en Docker.
- Paquetes de **ASP.NET Core** (JwtBearer, Google/Facebook/Apple auth, EF Core, Identity)
  → versión **8.0.x**, atada al target .NET 8. Pedirlos sin `--version` instala 9.x incompatible.
- Familia **`Microsoft.IdentityModel.*`** (.Tokens, System.IdentityModel.Tokens.Jwt)
  → versión **8.14.0**, numeración independiente de .NET.
- Moq / FluentAssertions → sin fijar versión (no atados a .NET 8).
- Al instalar EF Core: `--version 8.0.0` explícito siempre.

**Frontend:** Vue 3 + Vite + TypeScript, **Tailwind 3.4.17** (NO v4), Pinia, Vue Router,
vue-i18n v9 (locale `es`), VeeValidate + Zod, shadcn-vue / **Reka UI**, FullCalendar,
recharts. ESLint flat config. TS con `paths` (sin baseUrl). `erasableSyntaxOnly` prohíbe enums.

[…]

- Base URL dev: `http://localhost:5555` (puerto real de `launchSettings.json`; NUNCA 5000 — colisiona con AirPlay en macOS). SPA en `http://localhost:3000`, proxy Vite `/api` → 5555.

[…]

- **Ya existe en frontend:** `authStore` (hidrata `localStorage['authToken']`), `uiStore`,
  router con 7 rutas y guards `requiresAuth`/`requiresMfa`, `client.ts` (Axios + Bearer + 401→login).
  Las páginas son **stubs** pendientes de implementar (este bloque de trabajo).

[…]

## Flujo de trabajo por tarea (ESTRICTO)

1. Rama `feature/{clickup-id}-{descripcion-corta}` desde `develop`.
2. Mover la tarea de ClickUp a "in development".
3. Implementación por fases, con **verificación por evidencia** antes de cerrar (no dar por
   hecho lo que no se ha probado; en este proyecto las verificaciones "seguras" han cazado
   varios fallos silenciosos).
4. Rellenar plantilla de PR (`.github/PULL_REQUEST_TEMPLATE.md`), abrir el PR, **mover la tarea a
   "in review"** y **PARAR**: el usuario lo aprueba y mergea, y avisa.
5. Marcar la tarea **"shipped" tras el merge**. Manda el DoD de la plantilla de PR, que pide
   `In Review` al pedir revisión (decisión del usuario, 2026-09-23: antes este flujo decía
   «shipped tras verificar», y las dos fuentes se contradecían).
6. Tras su aviso: `git checkout develop && git pull && dotnet build` (antes del checkout,
   comprobar `git status` por si hay cambios de la IA de documentación sin commitear).
7. Entregar entonces el **prompt para la IA de documentación**: con auditoría de coherencia
   previa obligatoria (verificar que prompts anteriores están aplicados; reportar
   contradicciones sin corregir) y pidiéndole expresamente que **señale advertencias** donde
   lo encuentre oportuno.
8. El usuario aplica la documentación; cuando queda sin advertencias, avisa y se empieza la
   siguiente tarea.

**Una tarea a la vez, en orden. No adelantar tareas ni proponer siguientes pasos fuera de turno.**

## ClickUp

Listas: Backend `901217806120`, Frontend `901217806129`, Infra `901217806144`, Docs `901217806148`.
Estados: `backlog` → `in development` → `shipped`. **La lista de Infra usa otros**:
`backlog` → `in progress` → `blocked` → `done` → `cancelled` (está en otro space, `90127424786`);
mandarle `in development` da «Status does not exist». Subtareas: `clickup_create_task` con `list_id`
(debe coincidir con la lista del padre) + `parent`. Último bloque cerrado: **CRUD Clientes**
(`869d7ed68`, backend, 6/6). **Bloques en curso:** CRUD Servicios (`869d7ed7v`, backend, 5/6; parado
a la espera de Citas) y **Sistema de Citas** (`869d7edau`, backend, 5/12).
Para trasladar una subtarea a otro bloque (no se puede cambiar el padre):
crear la nueva bajo el padre destino y cancelar la original con comentario que la enlace.

[…]

## Preferencias de trabajo

- **Idioma: español** en todo (comunicación, comentarios, mensajes de commit en inglés convencional).
- Al dar código: **archivos completos** o fragmentos con ruta exacta e indicación precisa de dónde va.
- Verificación con evidencia antes de cerrar cualquier tarea.
- Conventional Commits + Git Flow.
- No hardcodear credenciales; secretos en User Secrets (dev) — ver guía en `/Documentation`.
~~~
