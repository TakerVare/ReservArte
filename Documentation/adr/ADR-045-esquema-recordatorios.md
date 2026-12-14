# ADR-045: Esquema de recordatorios

**Fecha:** 2026-10-05

**Estado:** aceptada

## Contexto

Los recordatorios necesitan plantillas configurables, una programación por organización, un registro de envíos y tokens para confirmar o cancelar citas desde enlaces enviados a la clienta. El diseño debía evitar envíos duplicados aunque un job se repitiera.

## Decisión

El esquema de recordatorios usa cuatro tablas (H-49): `MessageTemplates`, `ReminderConfigurations`, `ReminderLogs` y `ConfirmationTokens`.

Las claves son `int` en `MessageTemplates`, `ReminderConfigurations` y `ReminderLogs`; la clave primaria de `ConfirmationTokens` es el propio token. El canal `both` solo existe en la configuración: al ejecutarse genera un `ReminderLog` por canal. El índice único por organización, cita, configuración de recordatorio y canal hace idempotente el envío. `SentAt` queda nulo hasta que el envío ocurre.

El orden y el nombre de plantilla son únicos solo entre registros vigentes. Los envíos y tokens se borran en cascada con la cita; las plantillas y configuraciones usadas se protegen con `Restrict`.

## Alternativas descartadas

- Guardar un solo registro por recordatorio con canal `both`: impide registrar el resultado independiente de email y WhatsApp.
- Claves `uuid`: no aportan nada en estas tablas internas y rompen la convención del proyecto.
- Borrar o reutilizar registros históricos: impediría auditar qué se envió y complicaría la idempotencia.

## Consecuencias

Cada canal tiene su propio estado, fecha de envío, identificador externo y error. La repetición de un job no duplica un envío ya registrado. El esquema separa configuración vigente del historial y permite mantener plantillas retiradas sin perder la trazabilidad.

## Tareas relacionadas

H-49. Tarea `869d7f5wx`.
