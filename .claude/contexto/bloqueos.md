# Bloqueos: lo que necesita a Guillermo

> Lo mantiene Claude Code (H-69, F5c `1an3cktgvdg`). Cada bloqueo dice qué tareas frena y qué hace
> falta. Si tiene tarea en ClickUp, lleva la etiqueta `humano` y la fábrica no la coge. Al
> resolverse, pasa a «Resueltos» con su fecha. El resumen va en `estado.md` → «Espera a Guillermo».
> Se completa a medida que avanza la re-atomización de F5c, bloque a bloque.

**Última actualización:** 2026-12-17 (B-01: AWS concede la salida del sandbox de SES).

## Frenan tareas

| # | Bloqueo | Qué hace falta de Guillermo | Frena | Tipo |
|---|---|---|---|---|
| B-01 | Salida del sandbox de SES (`869d7exqg`): **concedida** (comprobado el 17-dic: caso 179733501000292 `GRANTED`; 50.000 correos/24 h, 14/s; identidad, DKIM y MAIL FROM correctos) | Solo queda abrir el email de prueba que envíe Claude y confirmar que llega a la bandeja de entrada | Envío real del email de recordatorio (5.7, `5x6`), en sesión | Trámite externo |
| B-02 | App de desarrollador en Meta con número de pruebas | Crear la app y el número de pruebas, y pasar las credenciales a User Secrets (Claude guía el paso a paso) | Prueba real de WhatsApp con la Cloud API (`5xm`, `5xt`), en sesión | Trámite externo y credenciales |
| B-03 | WAHA: vincular un número real con el QR | Escanear el QR con un móvil de pruebas cuando Claude lo pida | Prueba real de WAHA (`5xu`, `5xr`), en sesión | Prueba real |
| B-04 | Textos legales (`869f6r7e7`), RGPD y EIPD (`869f6r7b3`) | Revisar o encargar los textos; Claude puede preparar borradores | Puesta en producción con clientas reales | Legal |
| B-05 | Fecha de la demo a More Than Brows | Fijar la fecha; Claude prepara el guion | Validación del piloto y DP-05 (alcance final) | Producto |

## No frenan tareas, pero están pendientes

| # | Asunto | Qué hace falta |
|---|---|---|
| P-01 | Login con Google de `takervare@gmail.com` | Entrar y comprobar que ve el Área de administración en «Mi cuenta» |
| P-02 | Token de ClickUp en el Windows | `setx CLICKUP_TOKEN "pk_..."` o `~/.config/reservarte/clickup-token`; regenerarlo si no se hizo tras el 1-dic |
| P-03 | Dominio `masquecitas.es` | Decidir si se registra |
| P-04 | Secreto antiguo de Google | Borrarlo de la consola si sigue existiendo |
| P-05 | Fusión de los PR de la fábrica que no se fusionan solos | Revisar y fusionar (Claude los trae corregidos y con su CI) |

## Decisiones pendientes que saltarán (de `decisiones.md`)

| ID | Decisión | Cuándo |
|---|---|---|
| DP-02 | Librería de gráficas (recomendada vue-chartjs) | Al llegar al dashboard |
| DP-05 | Alcance final del piloto: dashboard y no-shows | Al cerrar la Fase 5 |
| DP-07 | FullCalendar: retirarlo o recuperarlo | Tras lanzar el MVP |

## Resueltos

| # | Bloqueo | Resuelto |
|---|---|---|
| — | Dominio `masquecitas.com` y `morethanbrows.es`; identidad de SES (`869d7exmk`) | 15-dic |
| — | Decisiones de producto `1an3cktg5x4` (contenido del email) y `1an3cktg5xv` (registro del riesgo de WAHA) | Antes del 15-dic |
