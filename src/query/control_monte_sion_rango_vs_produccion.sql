-- Control Monte Sion (solo lectura): contactos guardados en un ciclo con un rango menor al que
-- indica su producción de red (Venta_Grupo) según el plan de carrera de la moneda del ciclo.
-- Ejecutar después de guardar Monte Sion. Debe devolver 0 filas.
--
-- Nota: compara contra la producción total de red, sin corte VME. Desde EMERALD hay corte VME, así
-- que un resultado en esos rangos se debe confirmar con el detalle del cálculo (vista previa).

SET @ciclo = 150;

SELECT t.lciclo_id,
       ci.moneda,
       t.lcontacto_id,
       t.scodigo,
       t.Nombre,
       t.Venta_Grupo,
       t.Nivel                         AS nivel_antes,
       t.Nivel_Conseguido              AS nivel_guardado,
       guardado.snombre                AS rango_guardado,
       porProduccion.lnivel_id         AS nivel_por_produccion,
       porProduccion.snombre           AS rango_por_produccion
FROM t_plan_montesion t
INNER JOIN administracionciclo ci ON ci.lciclo_id = t.lciclo_id
LEFT JOIN administracionnivel guardado ON guardado.lnivel_id = t.Nivel_Conseguido
INNER JOIN (
    SELECT p.moneda, p.lnivel_id, n.snombre, p.dproducciondesde
    FROM administracionnivelplancarrera p
    INNER JOIN administracionnivel n ON n.lnivel_id = p.lnivel_id
    WHERE p.estado = 1
      AND p.lnivel_id >= 2
) porProduccion
        ON porProduccion.moneda = ci.moneda
       AND t.Venta_Grupo >= porProduccion.dproducciondesde
       AND porProduccion.lnivel_id = (
            SELECT MAX(p2.lnivel_id)
            FROM administracionnivelplancarrera p2
            WHERE p2.moneda = ci.moneda
              AND p2.estado = 1
              AND p2.lnivel_id >= 2
              AND t.Venta_Grupo >= p2.dproducciondesde
       )
WHERE t.lciclo_id = @ciclo
  AND porProduccion.lnivel_id > t.Nivel_Conseguido
ORDER BY t.Venta_Grupo DESC;
