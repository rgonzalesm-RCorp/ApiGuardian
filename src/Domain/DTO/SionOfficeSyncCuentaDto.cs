namespace ApiGuardian.Domain.DTO;

// Cabecera de una corrida de sincronización (tabla sionofficesynccuenta).
public class SionOfficeSyncCuentaDto
{
    public int LSyncId { get; set; }
    public DateTime DtInicio { get; set; }
    public DateTime? DtFin { get; set; }
    public string SOrigen { get; set; } = "";
    public string SUsuario { get; set; } = "";
    public string SEstado { get; set; } = "";
    public int LCuentasLeidas { get; set; }
    public int LActualizados { get; set; }
    public int LYaCoinciden { get; set; }
    public int LSinContacto { get; set; }
    public int LContactoBaja { get; set; }
    public string? SMensaje { get; set; }
}

// Un cambio de la cuenta de cobro de un contacto (tabla historialcuentacontacto).
// Origen 'INGRESO_CUENTA' (pantalla Ingreso Cuenta) o 'SIONOFFICE' (job de sincronización).
public class HistorialCuentaContactoDto
{
    public int LHistorialId { get; set; }
    public int LContactoId { get; set; }
    public string SNombreCompletoActual { get; set; } = "";
    public string SOrigen { get; set; } = "";
    public string SUsuario { get; set; } = "";
    public DateTime DtFecha { get; set; }
    public int? LSyncId { get; set; }
    public int? LCuentaSoId { get; set; }
    public string? CTieneCuentaAnt { get; set; }
    public string? CTieneCuentaNue { get; set; }
    public int? LBancoIdAnt { get; set; }
    public string? BancoAnt { get; set; }
    public int? LBancoIdNue { get; set; }
    public string? BancoNue { get; set; }
    public string? LCuentaBancoAnt { get; set; }
    public string? LCuentaBancoNue { get; set; }
    public string? LCodigoBancoAnt { get; set; }
    public string? LCodigoBancoNue { get; set; }
    public string? SNombreCompletoAnt { get; set; }
    public string? SNombreCompletoNue { get; set; }
    public string? SCedulaIdentidadAnt { get; set; }
    public string? SCedulaIdentidadNue { get; set; }
    public string? LNitAnt { get; set; }
    public string? LNitNue { get; set; }
    public string? CBajaAnt { get; set; }
    public string? CBajaNue { get; set; }
    public string? SOtroAnt { get; set; }
    public string? SOtroNue { get; set; }
}

public static class HistorialCuentaContactoSql
{
    public const string OrigenIngresoCuenta = "INGRESO_CUENTA";
    public const string OrigenSionOffice = "SIONOFFICE";

    // SELECT común; agregar WHERE / ORDER BY.
    public const string Select = @"
            SELECT h.lhistorial_id AS LHistorialId, h.lcontacto_id AS LContactoId,
                   IFNULL(c.snombrecompleto, '') AS SNombreCompletoActual,
                   h.sorigen AS SOrigen, h.susuario AS SUsuario, h.dtfecha AS DtFecha,
                   h.lsync_id AS LSyncId, h.lcuentaso_id AS LCuentaSoId,
                   h.ctienecuenta_ant AS CTieneCuentaAnt, h.ctienecuenta_nue AS CTieneCuentaNue,
                   h.lbanco_id_ant AS LBancoIdAnt,
                   CASE WHEN h.lbanco_id_ant = 0 THEN 'SION PAY' ELSE ba.snombre END AS BancoAnt,
                   h.lbanco_id_nue AS LBancoIdNue,
                   CASE WHEN h.lbanco_id_nue = 0 THEN 'SION PAY' ELSE bn.snombre END AS BancoNue,
                   h.lcuentabanco_ant AS LCuentaBancoAnt, h.lcuentabanco_nue AS LCuentaBancoNue,
                   h.lcodigobanco_ant AS LCodigoBancoAnt, h.lcodigobanco_nue AS LCodigoBancoNue,
                   h.snombrecompleto_ant AS SNombreCompletoAnt, h.snombrecompleto_nue AS SNombreCompletoNue,
                   h.scedulaidentidad_ant AS SCedulaIdentidadAnt, h.scedulaidentidad_nue AS SCedulaIdentidadNue,
                   h.lnit_ant AS LNitAnt, h.lnit_nue AS LNitNue,
                   h.cbaja_ant AS CBajaAnt, h.cbaja_nue AS CBajaNue,
                   h.sotro_ant AS SOtroAnt, h.sotro_nue AS SOtroNue
            FROM historialcuentacontacto h
            LEFT JOIN administracioncontacto c ON c.lcontacto_id = h.lcontacto_id
            LEFT JOIN administracionbanco ba ON ba.lbanco_id = h.lbanco_id_ant
            LEFT JOIN administracionbanco bn ON bn.lbanco_id = h.lbanco_id_nue";
}
