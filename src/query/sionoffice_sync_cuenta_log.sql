-- Registro de la sincronización automática de cuentas Sion Office -> Guardian
-- (job SionOfficeSyncCuentaJob, cada 3 horas). Ver PLAN_SIONOFFICE_SYNC_CUENTAS.md.
-- Compatible con MySQL 5.5. Ejecutar manualmente ANTES de publicar la API con el job.

-- Una fila por corrida (aunque no cambie nada).
CREATE TABLE sionofficesynccuenta (
    lsync_id         INT AUTO_INCREMENT PRIMARY KEY,
    dtinicio         DATETIME     NOT NULL,
    dtfin            DATETIME,
    sorigen          VARCHAR(20)  NOT NULL,          -- 'cron' | 'manual'
    susuario         VARCHAR(100) NOT NULL,
    sestado          VARCHAR(20)  NOT NULL,          -- 'EN_CURSO' | 'OK' | 'ERROR'
    lcuentas_leidas  INT NOT NULL DEFAULT 0,         -- cuentas activas en Sion Office
    lactualizados    INT NOT NULL DEFAULT 0,
    lya_coinciden    INT NOT NULL DEFAULT 0,
    lsin_contacto    INT NOT NULL DEFAULT 0,
    lcontacto_baja   INT NOT NULL DEFAULT 0,
    smensaje         VARCHAR(1000),
    KEY idx_sionofficesynccuenta_inicio (dtinicio)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;

-- Historial de la cuenta de cobro del contacto: una fila por cada cambio, con los valores
-- anteriores (_ant) y los nuevos (_nue), quién lo hizo y cuándo.
-- Orígenes:
--   'INGRESO_CUENTA'  PUT api/AdministracionCuentaBanco/update (pantalla Ingreso Cuenta); susuario = usuario del frontend.
--   'SIONOFFICE'      job de sincronización; susuario = usuario de Sion Office que registró/modificó la cuenta
--                     (sionofficecuenta.usuariomod, o usuarioadd), lsync_id = corrida.
-- Solo se registra si algún dato cambió.
-- Revertir la corrida de sincronización X:
--   UPDATE administracioncontacto c
--   INNER JOIN historialcuentacontacto h ON h.lcontacto_id = c.lcontacto_id AND h.lsync_id = X
--   SET c.ctienecuenta = h.ctienecuenta_ant, c.lbanco_id = h.lbanco_id_ant, c.lcuentabanco = h.lcuentabanco_ant;
CREATE TABLE historialcuentacontacto (
    lhistorial_id         INT AUTO_INCREMENT PRIMARY KEY,
    lcontacto_id          INT          NOT NULL,
    sorigen               VARCHAR(20)  NOT NULL,     -- 'INGRESO_CUENTA' | 'SIONOFFICE'
    susuario              VARCHAR(100) NOT NULL,
    dtfecha               DATETIME     NOT NULL,
    lsync_id              INT,                       -- solo SIONOFFICE
    lcuentaso_id          INT,                       -- solo SIONOFFICE: sionofficecuenta.lcuenta_id
    ctienecuenta_ant      VARCHAR(5),
    ctienecuenta_nue      VARCHAR(5),
    lbanco_id_ant         INT,
    lbanco_id_nue         INT,
    lcuentabanco_ant      VARCHAR(50),
    lcuentabanco_nue      VARCHAR(50),
    lcodigobanco_ant      VARCHAR(50),
    lcodigobanco_nue      VARCHAR(50),
    snombrecompleto_ant   VARCHAR(255),
    snombrecompleto_nue   VARCHAR(255),
    scedulaidentidad_ant  VARCHAR(50),
    scedulaidentidad_nue  VARCHAR(50),
    lnit_ant              VARCHAR(50),
    lnit_nue              VARCHAR(50),
    cbaja_ant             VARCHAR(5),
    cbaja_nue             VARCHAR(5),
    sotro_ant             TEXT,
    sotro_nue             TEXT,
    KEY idx_historialcuenta_contacto (lcontacto_id, dtfecha),
    KEY idx_historialcuenta_sync (lsync_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;
