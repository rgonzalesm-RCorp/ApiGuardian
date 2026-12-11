/*
  Banco de pago de la empresa (2026-12-11)
  - Agrega la marca bpagoempresa a administracionbanco.
  - Solo un banco puede estar marcado; la API lo garantiza (al marcar uno desmarca los demás).
  - Lo usa el reporte "Consolidado comisiones" (Pagar Comisión) para calcular
    Forma de pago (1 = mismo banco, 3 = otro banco) y Moneda destino (0 = mismo banco, 1 = otro banco).
*/
ALTER TABLE administracionbanco ADD bpagoempresa TINYINT(1) NOT NULL DEFAULT 0;

-- Verificación
SELECT lbanco_id, snombre, scodigo, estado, bpagoempresa FROM administracionbanco;
