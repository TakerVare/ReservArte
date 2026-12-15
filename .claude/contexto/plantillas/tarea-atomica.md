# Plantilla de tarea atómica (fábrica local, H-56)

> La usan Claude y el atomizador al crear tareas para la fábrica. Formato acordado en
> `fabrica-local.md` §7.1. Una tarea solo lleva `agente-listo` si cumple **todo** lo de abajo.

## Reglas
- **Tamaño:** de 30 min a 2 h de trabajo humano; un único motivo para cambiar; ≤ 5 ficheros de
  producción.
- **Decisiones fuera:** si exige decidir algo, la decisión es otra tarea (`decision-tecnica` o
  `decision-producto`) y esta espera a ella con `depend`.
- **Nombre:** verbo + objeto + dónde («Añadir `X` a `Y`»), con «(SPA)» si es del frontend.
- **Etiquetas:** una de ejecutor (`ejecutor-local` si el patrón ya existe en el código y la DoD lo
  cubre; `ejecutor-claude` si hay diseño, seguridad, migraciones o varias capas; `humano` para
  consolas, cuentas y trámites) y `fusion-manual` si toca algo excluido de la fusión automática.
- **Estimación** en minutos (`--estimate`) y dependencias con `depend`.
- **Tests de aceptación (H-69):** los escribe Claude, enteros, en la descripción. Antes de
  publicarlos los valida en un worktree desechable: una implementación de referencia los pone en
  verde y unas mutaciones deliberadas los ponen en rojo. Cada fichero va como `### \`ruta\`` seguido
  de su bloque de código; el orquestador los extrae byte a byte, así que dentro del bloque no puede
  haber una línea que sea solo ```` ``` ````. Con la red simulada, la SPA usa el adaptador de Axios,
  no mocks de módulo.

## Descripción (en este orden, siempre)

```markdown
**Ejecutor:** local | claude | humano · **Estimación:** N min · Atómica de <padre> · **Espera a** <ids>

## Objetivo
Una o dos frases: qué cambia para quien usa el producto o para el código.

## Leer antes
- `ruta/exacta.cs`: qué mirar ahí (líneas si ayuda).

## Cambios
1. `ruta/fichero`: qué se añade o cambia.

## Fuera de alcance
- Lo que parece relacionado pero no se toca.

## Tests de aceptación (no se modifican)

Créalos **tal cual**. Si un test no pasa, el fallo está en la implementación, no en el test.

### `tests/ReservArte.UnitTests/NombreTests.cs`

(bloque de código con el fichero entero: `csharp` o `ts`)

## Rutas permitidas
- `ruta/exacta` o `carpeta/**` (lo que comprueba `scripts/scope-check.sh`); incluye los tests de
  arriba

## Definición de hecho
- [ ] Test nuevo `NombreExacto_DelTest` en `ruta/del/test`, en verde.
- [ ] Cada comprobación, verificable por máquina (comando con código 0, respuesta HTTP o SQL con
      su resultado esperado).

## Verificación
```bash
scripts/verify.sh backend    # o frontend, all, e2e
```
```

Ejemplos reales: las subtareas de la 5.6 (`869d7f61y`), p. ej. `1an3cktfxwh` y `1an3cktfxzk`.
