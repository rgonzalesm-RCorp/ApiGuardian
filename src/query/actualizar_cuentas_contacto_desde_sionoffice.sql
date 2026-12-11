/*
  Actualizar la cuenta de cobro de administracioncontacto (Guardian) con las cuentas
  registradas por los usuarios en sionofficecuenta (Sion Office). MySQL 5.5. Ejecutar manualmente.

  Cruce: sionofficecuenta.lusuarioidso = administracioncontacto.scedulaidentidad
         (CI; scedulaidentidad tiene índice único, así que es uno a uno).

  Campos que se actualizan (los mismos que guarda la pantalla Ingreso Cuenta de Guardian):
    ctienecuenta = ltipocuenta_id   (mismos códigos 0..4)
    lbanco_id    = lbanco_id        (Sion Pay = 0)
    lcuentabanco = snrocuenta
    susuariomod  = @Usuario, dtfechamod = NOW()
  No se tocan nombre, CI, lcodigobanco, sotro ni cbaja del contacto.

  Solo se toman:
    - cuentas activas de Sion Office (estado = 1),
    - contactos activos (cbaja = 0),
    - y solo si algún dato es distinto (las que ya coinciden no se tocan).

  Situación al 2026-12-08 (15 cuentas activas en Sion Office):
    - 3 se actualizan: contactos 115396 (5422396), 115416 (13248317), 115272 (5860298);
      hoy tienen ctienecuenta 0, lbanco_id 0, lcuentabanco '0'.
    - 10 ya coinciden con Guardian.
    - 1 sin contacto en Guardian (9852664) y 1 con contacto dado de baja (3885737 / 12746).

  Para revertir esas 3 filas, si hiciera falta:
    UPDATE administracioncontacto SET ctienecuenta = '0', lbanco_id = 0, lcuentabanco = '0'
    WHERE lcontacto_id IN (115396, 115416, 115272);

  Uso: correr todo en UNA pestaña, revisar los SELECT y hacer COMMIT o ROLLBACK de inmediato.
  Si se corre dos veces no cambia nada más (solo actualiza las que difieren).
*/

SET @Usuario = 'SionOfficeCuenta';

/* 1. ANTES: cuentas activas de Sion Office comparadas con Guardian */
SELECT
    s.lcuenta_id,
    s.lusuarioidso AS ci,
    c.lcontacto_id,
    c.snombrecompleto,
    CASE
        WHEN c.lcontacto_id IS NULL THEN 'sin contacto en Guardian'
        WHEN c.cbaja <> '0' THEN 'contacto dado de baja'
        WHEN c.ctienecuenta = CAST(s.ltipocuenta_id AS CHAR)
         AND IFNULL(c.lbanco_id, -1) = s.lbanco_id
         AND IFNULL(c.lcuentabanco, '') = s.snrocuenta THEN 'ya coincide'
        ELSE 'SE ACTUALIZA'
    END AS accion,
    c.ctienecuenta AS tipo_guardian, s.ltipocuenta_id AS tipo_so,
    c.lbanco_id    AS banco_guardian, s.lbanco_id   AS banco_so,
    c.lcuentabanco AS nro_guardian,   s.snrocuenta  AS nro_so
FROM sionofficecuenta s
LEFT JOIN administracioncontacto c ON c.scedulaidentidad = s.lusuarioidso
WHERE s.estado = 1
ORDER BY accion, s.lcuenta_id;

START TRANSACTION;

/* 2. Actualización */
UPDATE administracioncontacto c
INNER JOIN sionofficecuenta s
        ON s.lusuarioidso = c.scedulaidentidad
       AND s.estado = 1
SET c.ctienecuenta = CAST(s.ltipocuenta_id AS CHAR),
    c.lbanco_id    = s.lbanco_id,
    c.lcuentabanco = s.snrocuenta,
    c.susuariomod  = @Usuario,
    c.dtfechamod   = NOW()
WHERE c.cbaja = '0'
  AND c.lcontacto_id > 0
  AND NOT (
        c.ctienecuenta = CAST(s.ltipocuenta_id AS CHAR)
    AND IFNULL(c.lbanco_id, -1) = s.lbanco_id
    AND IFNULL(c.lcuentabanco, '') = s.snrocuenta
  );

SELECT ROW_COUNT() AS contactos_actualizados;   -- esperado hoy: 3

/* 3. DESPUÉS: las cuentas de contactos activos deben quedar todas en 'ya coincide' */
SELECT
    s.lusuarioidso AS ci, c.lcontacto_id, c.snombrecompleto,
    c.ctienecuenta, c.lbanco_id, IFNULL(b.snombre, 'SION PAY') AS banco, c.lcuentabanco,
    c.susuariomod, c.dtfechamod
FROM sionofficecuenta s
INNER JOIN administracioncontacto c ON c.scedulaidentidad = s.lusuarioidso
LEFT JOIN administracionbanco b ON b.lbanco_id = c.lbanco_id
WHERE s.estado = 1
  AND c.cbaja = '0'
ORDER BY c.susuariomod = @Usuario DESC, s.lcuenta_id;

-- COMMIT;
-- ROLLBACK;
