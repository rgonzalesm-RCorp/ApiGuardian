# Plan: Monte Sion — la primera venta no debe limitar el rango a Emprendedor

## Problema

En el ciclo 150, 4 contactos de nivel 0 quedaron guardados como **Emprendedor**, aunque su producción de red ya alcanzaba LEADER, SENIOR, SAPPHIRE y RUBY. Faltaron 2,100 Bs de bono: 1,400 a CARRASCO (RUBY) y 700 a POMA YAPUR (SAPPHIRE). La corrección de datos de ese ciclo está aparte, en `../corregir_monte_sion_primera_venta_ciclo_150.sql`.

**Causa.** El error está en `MonteSionService.CalcularRango` (`src/Api/Services/MonteSionService.cs`):

```csharp
if (nivelActualId < rangoEmprendedor.NivelId)
{
    if (primeraVentaDesdeMayo2026)
    {
        // devuelve Emprendedor y TERMINA: no evalúa LEADER, SENIOR, SAPPHIRE, ...
    }
    ...
}
```

Cuando un contacto de nivel 0 tiene su primera venta desde mayo de 2026, el código devuelve Emprendedor sin evaluar los rangos superiores.

**Por qué no se notó:**
- Después de guardar, `lnivel_id` pasa a 1. Si el ciclo se vuelve a calcular, la regla ya no aplica y la vista previa muestra el rango correcto (SAPPHIRE en el caso de POMA YAPUR).
- El guardado no se puede repetir: `GuardarRangosAsync` rechaza un ciclo que ya tiene datos. El error queda fijo.
- No hay ningún control que compare el rango guardado con el rango que da la producción.

**Alcance histórico** (solo informativo; este plan solo corrige el ciclo 150). Hay casos parecidos en los ciclos 147 (3) y 149 (4), que eran SUS. Se pueden revisar después con los umbrales vigentes en ese momento.

La misma lógica está **copiada a mano** en la simulación (`src/Api/Services/Simulacion/SimulacionService.MonteSion.cs`, `CalcularRango…`, línea ~147). La corrida diaria del cron también calcula mal estos casos.

## Regla correcta (a confirmar en la Fase 0)

Para un contacto con nivel actual menor a Emprendedor:

| Situación | Hoy | Propuesto |
|---|---|---|
| Primera venta ≥ 2026-05-01 y la producción **alcanza** LEADER o más | Emprendedor | **El rango más alto que califica** (con VME, igual que cualquier otro contacto) |
| Primera venta ≥ 2026-05-01 y la producción **no alcanza** LEADER | Emprendedor | Emprendedor (sin cambio) |
| Tiene venta anterior a mayo de 2026 | Evalúa desde LEADER | Sin cambio |
| No tiene ninguna de las dos | Sin calificación | Sin cambio |

El beneficio se sigue calculando con `CalcularBeneficio` (ascenso desde el nivel actual). Si el rango tiene incentivo en la moneda del ciclo, se paga el incentivo; si no, el bono. Por ejemplo, de nivel 0 a RUBY en BS corresponde un bono de 1,400 Bs.

## Fases

| # | Fase | Estado |
|---|---|---|
| 0 | Confirmar la regla de negocio | Hecha (2026-12-10): se toma la regla propuesta |
| 1 | Corregir el cálculo real (`MonteSionService`) | Desarrollada (2026-12-10), sin pruebas |
| 2 | Aplicar la misma corrección en la simulación | Desarrollada (2026-12-10), sin pruebas |
| 3 | Control de consistencia antes de guardar | Desarrollada (2026-12-10), sin pruebas; solo avisa, no bloquea |

### Fase 0 — Confirmar la regla
- Confirmar con negocio la tabla de arriba. En particular, que quien entra con su primera venta puede pasar directo de nivel 0 a cualquier rango, incluso EMERALD o superior, con corte VME.
- Confirmar que el ascenso directo paga el bono o incentivo del rango alcanzado, no el de Emprendedor.

### Fase 1 — Corregir el cálculo real
Archivo: `src/Api/Services/MonteSionService.cs`, método `CalcularRango`.

- En la rama `primeraVentaDesdeMayo2026`, antes de devolver Emprendedor:
  1. Evaluar los rangos superiores a Emprendedor con `EvaluarRangosRecursivamente(rangos > Emprendedor, …)`.
  2. Si alguno califica, seguir por la ruta normal: rango final, `NivelAlcanzadoId`, `CalcularBeneficio(rangoFinal, nivelActualId, …)` y las evaluaciones.
  3. Si ninguno califica, devolver Emprendedor como hoy.
- Para no duplicar código, mover la parte común (evaluar, elegir el final y armar el resultado) a un método privado que usen ambas ramas.
- `GuardarRangosAsync` no cambia: ya calcula `subioNivel` y `niveles_escalados` con `NivelAlcanzadoId − NivelActualId`, y hace el `UPDATE lnivel_id` con la guarda `lnivel_id < @NivelAlcanzado`.

### Fase 2 — Misma corrección en la simulación
Archivo: `src/Api/Services/Simulacion/SimulacionService.MonteSion.cs`.

- Aplicar el mismo cambio de la Fase 1. Es una copia mantenida a mano; así se decidió en la fase 5 de `PLAN_SIMULACION_MONTE_SION.md`.
- Agregar en ambos archivos un comentario que indique que la regla está duplicada, para que la próxima modificación se haga en los dos lugares.

### Fase 3 — Control de consistencia antes de guardar
Objetivo: si una regla especial vuelve a dejar a alguien por debajo de lo que indica su producción, que se vea antes de que quede fijo.

- En `CalcularRangosAsync`, agregar a cada resultado `RangoPorProduccion`: el rango más alto que califica solo por producción válida, sin reglas especiales.
- Si `NivelAlcanzadoId < nivel de RangoPorProduccion`, registrar un `WARN` en el log con el contacto, el rango guardado, el rango por producción y la producción.
- En la respuesta de `GuardarRangosAsync` (y opcionalmente en la vista previa y el XLSX), incluir la lista de esas diferencias, para que quien cierra el ciclo la vea.
- **A decidir:** si el guardado solo **avisa** (recomendado, porque puede haber reglas válidas que bajen el rango) o si **bloquea**.
- Dejar una consulta SQL de control para después del cierre, que liste los ascensos a Emprendedor con producción ≥ umbral de LEADER. Es la misma que se usó para encontrar estos casos.

## Implementación (2026-12-10)

- `MonteSionService.CalcularRango` ahora calcula los equipos y delega en `CalcularRangoSegunReglas`. En la rama de primera venta solo devuelve Emprendedor si `AlcanzaRangoSuperiorAEmprendedor` da falso; si no, sigue la ruta normal (rangos mayores a Emprendedor, con VME).
- La rama "sin calificación" ahora exige `!primeraVentaDesdeMayo2026 && !tieneVentaAntesDeMayo2026`.
- Control: `MonteSionResultadoRango.NivelPorProduccionId` / `RangoPorProduccion`. `MonteSionService.ObtenerDiferencias` lista los casos con rango final menor y los registra como `WARN` en el log. `GuardarRangosAsync` los devuelve en `MonteSionGuardadoResultado.Diferencias` y agrega un aviso al mensaje. El guardado no se bloquea.
- Simulación (`SimulacionService.MonteSion.cs`): el mismo cambio (`CalcularRangoSegunReglasMonteSion`, `AlcanzaRangoSuperiorAEmprendedorMonteSion`) y el mismo aviso en el log, sin depender de `MonteSionService`.
- Consulta de control posterior al cierre: `src/query/control_monte_sion_rango_vs_produccion.sql`.
- `MonteSionService` recibe ahora `ILogService` (ya registrado como singleton en `Program.cs`).

## Fuera de alcance
- Ciclos 147 y 149: corrección de datos y posible pago retroactivo.
- Cambiar la validación "el ciclo ya fue registrado" o permitir volver a guardar un ciclo.
