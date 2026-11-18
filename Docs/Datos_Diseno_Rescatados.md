# Datos de diseño rescatados de `CFG_ProgresoGeneral.asset`

**Fecha del rescate:** 2026-07-29
**Origen:** `Assets/Cliker/Scripts/Data/CFG_ProgresoGeneral.asset`

## Por qué existe este archivo

El asset `CFG_ProgresoGeneral` conservaba cuatro campos serializados que **ya no existen**
en la clase `ConfiguracionProgreso.cs`:

- `metasPecado`
- `costosPecado`
- `metasInfraestructura`
- `costosInfraestructura`

Unity mantiene datos huérfanos en el YAML hasta que reserializa el asset (al tocar
cualquier campo en el Inspector, al reimportar o al hacer un cambio de dominio).
En ese momento los borra **sin aviso y sin error**.

Estos 69 valores son decisiones de balance ya tomadas, así que se copian aquí antes
de perderlos. Cuando se implementen los sistemas de Infraestructura y de Aspectos,
estos números son el punto de partida.

---

## 1. `metasPecado` (15 valores, `int[]`)

Cantidad de edificios necesaria para desbloquear cada nivel de la antigua rama de pecado.

> **Nota de diseño:** el diseño objetivo actual dice que los edificios **ya no pertenecen
> permanentemente a un pecado capital**. Esta tabla queda como referencia de ritmo para
> los **aspectos equipables** del gachapón, no como rama fija por edificio.

| Nivel | Meta |
|---|---|
| 1 | 20 |
| 2 | 50 |
| 3 | 100 |
| 4 | 200 |
| 5 | 300 |
| 6 | 400 |
| 7 | 500 |
| 8 | 600 |
| 9 | 750 |
| 10 | 900 |
| 11 | 1050 |
| 12 | 1200 |
| 13 | 1400 |
| 14 | 1600 |
| 15 | 1800 |

Valores en línea: `20, 50, 100, 200, 300, 400, 500, 600, 750, 900, 1050, 1200, 1400, 1600, 1800`

---

## 2. `costosPecado` (14 valores, `double[]`)

Progresión ×10 limpia, de 1e2 a 1e15.

| Nivel | Costo |
|---|---|
| 1 | 100 |
| 2 | 1 000 |
| 3 | 10 000 |
| 4 | 100 000 |
| 5 | 1 000 000 |
| 6 | 10 000 000 |
| 7 | 100 000 000 |
| 8 | 1 000 000 000 |
| 9 | 10 000 000 000 |
| 10 | 100 000 000 000 |
| 11 | 1 000 000 000 000 |
| 12 | 10 000 000 000 000 |
| 13 | 100 000 000 000 000 |
| 14 | 1 000 000 000 000 000 |

> **Inconsistencia detectada:** `metasPecado` tiene 15 entradas y `costosPecado` solo 14.
> Falta un costo para el nivel 15 (siguiendo la progresión sería `1e16`).

---

## 3. `metasInfraestructura` (20 valores, `double[]`)

Umbral de Agonía (o de progreso) para desbloquear cada nivel de infraestructura.

| Nivel | Meta |
|---|---|
| 1 | 1e2 |
| 2 | 1e3 |
| 3 | 1e4 |
| 4 | 1e5 |
| 5 | 1e6 |
| 6 | 1e7 |
| 7 | 1e8 |
| 8 | 1e9 |
| 9 | 1e10 |
| 10 | 1e11 |
| 11 | 1e12 |
| 12 | 1e13 |
| 13 | **1e15** |
| 14 | 1e16 |
| 15 | 1e17 |
| 16 | 1e18 |
| 17 | 1e19 |
| 18 | 1e20 |
| 19 | 1e21 |
| 20 | 1e22 |

> **Inconsistencia detectada:** la progresión es ×10 salvo entre el nivel 12 (1e13) y el
> nivel 13 (1e15), donde salta ×100. Falta `1e14`. Muy probablemente un error de tecleo.

---

## 4. `costosInfraestructura` (20 valores, `double[]`)

Progresión ×10, siempre 5× la meta del mismo nivel (5e3 → 5e22).

| Nivel | Costo |
|---|---|
| 1 | 5e3 |
| 2 | 5e4 |
| 3 | 5e5 |
| 4 | 5e6 |
| 5 | 5e7 |
| 6 | 5e8 |
| 7 | 5e9 |
| 8 | 5e10 |
| 9 | 5e11 |
| 10 | 5e12 |
| 11 | 5e13 |
| 12 | 5e14 |
| 13 | 5e15 |
| 14 | 5e16 |
| 15 | 5e17 |
| 16 | 5e18 |
| 17 | 5e19 |
| 18 | 5e20 |
| 19 | 5e21 |
| 20 | 5e22 |

Nota: esta tabla sí es una progresión ×10 perfecta y completa, a diferencia de
`metasInfraestructura`. Al implementar el sistema conviene corregir la meta del nivel 13
a `1e14` para que meta y costo vuelvan a guardar la relación 1:5000.

---

## 5. Tablas que SIGUEN vivas en la clase (no requieren rescate)

Se documentan aquí solo como referencia completa del asset.

### `metasLocales` (15 valores, `int[]`) — mejoras locales de producción

`10, 25, 50, 100, 150, 200, 250, 300, 350, 400, 450, 500, 550, 600, 650`

Coincide **exactamente** con el diseño objetivo.

### `multiplicadoresCostoLocal` (15 valores, `double[]`)

Valores actualmente en el asset:

`12, 60, 300, 1500, 7500, 37500, 187500, 937500, 4687500, 234375000, 117187500, 585937500, 2929687500, 14648437500, 73242187500`

> **ERROR DE BALANCE:** el índice 9 (nivel 10) vale `234375000`. La progresión es ×5 y el
> valor correcto sería `23437500` (hay un cero de más). Con el valor actual el nivel 10
> cuesta **el doble que el nivel 11**, lo que rompe la monotonía de la curva.
>
> Serie correcta:
> `12, 60, 300, 1500, 7500, 37500, 187500, 937500, 4687500, 23437500, 117187500, 585937500, 2929687500, 14648437500, 73242187500`
