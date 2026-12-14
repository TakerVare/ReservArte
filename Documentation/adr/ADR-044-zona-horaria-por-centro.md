# ADR-044: Zona horaria por centro

**Fecha:** 2026-10-05

**Estado:** aceptada

## Contexto

La agenda, las ausencias, las pruebas de alergia y los recordatorios dependen de la hora local del centro. La zona horaria fija `Europe/Madrid` era una deuda del backend y no servía para un SaaS multi-tenant con organizaciones en zonas distintas.

## Decisión

La zona horaria sale de `OrganizationSettings`, una fila por organización (H-48). Si no hay fila, se usan los valores por defecto: `Europe/Madrid`, umbral de cancelación de 24 horas y bloqueo tras 3 no presentaciones.

En el backend, la hora del centro se obtiene siempre a través de `IBusinessClock`. En la SPA, sale de `organizationStore.timeZone`, cargada con `GET /api/v1/organization/settings`. La lectura de la configuración la puede hacer cualquier rol autenticado; la escritura es solo para Admin y Manager.

Esta decisión implementa el punto «zona horaria por organización» de [ADR-019](ADR-019-endurecimiento-produccion.md). ADR-019 sigue aceptada y vigente en el resto de sus medidas de endurecimiento.

## Alternativas descartadas

- Mantener `Europe/Madrid` fija en código: bloquea el uso fuera de esa zona y ya era una deuda registrada.
- Resolver la zona en cada consumo desde la base: dispersa la regla y facilita inconsistencias entre backend y SPA.
- Usar la zona del navegador de cada usuaria: la agenda del centro debe interpretarse en la hora del centro, no en la del dispositivo.

## Consecuencias

No queda zona horaria fija ni en el backend ni en la SPA. Los valores por defecto permiten trabajar antes de guardar la configuración. Las zonas tienen que ser identificadores IANA reconocidos por el servidor, y cualquier lógica de negocio que compare horas debe pasar por `IBusinessClock` o por el valor servido a la SPA.

## Tareas relacionadas

H-48. Tareas `869f74u7y` y `869f6r71x`. Implementa una parte de D-19.
