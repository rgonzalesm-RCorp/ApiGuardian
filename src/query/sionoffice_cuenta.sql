-- Cuenta de cobro de usuarios de Sion Office (ApiGuardian /api/SionOffice/cuenta).
-- Compatible con MySQL 5.5. Ejecutar manualmente.
-- Regla: un usuario solo puede tener una cuenta activa (estado = 1); se valida en la API
-- porque la eliminación es lógica y un UNIQUE bloquearía recrear la cuenta.
CREATE TABLE sionofficecuenta (
    lcuenta_id      INT AUTO_INCREMENT PRIMARY KEY,
    lusuarioidso    VARCHAR(100) NOT NULL,
    lbanco_id       INT          NOT NULL,
    ltipocuenta_id  TINYINT      NOT NULL,
    snrocuenta      VARCHAR(50)  NOT NULL,
    snombre         VARCHAR(150) NOT NULL,
    scarnet         VARCHAR(30)  NOT NULL,
    estado          TINYINT      NOT NULL DEFAULT 1,
    fechaadd        DATETIME,
    usuarioadd      VARCHAR(100),
    fechamod        DATETIME,
    usuariomod      VARCHAR(100),
    KEY idx_sionofficecuenta_usuario (lusuarioidso, estado),
    KEY idx_sionofficecuenta_banco (lbanco_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;
