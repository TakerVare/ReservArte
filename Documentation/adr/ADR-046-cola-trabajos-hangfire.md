# ADR-046: Cola de trabajos con Hangfire

**Fecha:** 2026-10-05

**Estado:** aceptada

## Contexto

Los recordatorios y otros trabajos en segundo plano necesitan una cola persistente que sobreviva a reinicios. [ADR-033](ADR-033-motor-base-de-datos-postgresql.md) retiró `Hangfire.SqlServer` al cambiar a PostgreSQL y dejó el almacenamiento de Hangfire pendiente para la Fase 5.

## Decisión

Usar Hangfire con sus jobs en PostgreSQL mediante `Hangfire.PostgreSql` 1.21.1, en el esquema `hangfire` de la base de la aplicación (H-50). Hangfire crea y mantiene ese esquema fuera de las migraciones de EF Core.

`Hangfire.Core` 1.8.25 y `Hangfire.PostgreSql` 1.21.1 son LGPL-3.0 y se usan sin modificar. Los recordatorios se programan al confirmar o editar la cita; cuando el job se dispara, vuelve a comprobar la cita antes de enviar. No se cancelan jobs ya programados.

## Alternativas descartadas

- **Un proceso propio:** obligaría a implementar persistencia, reintentos, planificación y supervisión.
- **`Hangfire.InMemory`:** pierde los trabajos al reiniciar y no sirve para recordatorios reales.

## Consecuencias

La cola es persistente y comparte la base de PostgreSQL del sistema. El esquema `hangfire` no forma parte del script generado desde las migraciones. La licencia LGPL-3.0 queda controlada como excepción en la comprobación de dependencias ([ADR-043](ADR-043-comprobacion-licencias-dependencias.md)).

## Tareas relacionadas

H-50. Tarea `869d7f5zq`. Cierra la parte de almacenamiento de trabajos dejada abierta por [ADR-033](ADR-033-motor-base-de-datos-postgresql.md).
