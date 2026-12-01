namespace ApiGuardian.Domain.DTO;

public sealed class SionOfficeTipoCuentaDto
{
    public int LTipoCuentaId { get; set; }
    public string SNombre { get; set; } = string.Empty;
}

public sealed class SionOfficeBancoDto
{
    public int LBancoId { get; set; }
    public string? SNombre { get; set; }
    public string? SCodigo { get; set; }
}

public sealed class SionOfficeCatalogosDto
{
    public IEnumerable<SionOfficeTipoCuentaDto> ListaTipoCuenta { get; set; } = Enumerable.Empty<SionOfficeTipoCuentaDto>();
    public IEnumerable<SionOfficeBancoDto> ListaBanco { get; set; } = Enumerable.Empty<SionOfficeBancoDto>();
}

// Body de insert/update de la cuenta de un usuario de Sion Office.
public sealed class SionOfficeCuentaDto
{
    public int LCuentaId { get; set; }
    public string? LUsuarioIdSO { get; set; }
    public int LBancoId { get; set; }
    public int LTipoCuentaId { get; set; }
    public string? SNroCuenta { get; set; }
    public string? SNombre { get; set; }
    public string? SCarnet { get; set; }
    public int Estado { get; set; } = 1;
}

// Resultado de consulta de cuenta (incluye nombres de banco, moneda y tipo de cuenta).
public sealed class SionOfficeCuentaListaDto
{
    public int LCuentaId { get; set; }
    public string LUsuarioIdSO { get; set; } = string.Empty;
    public int LBancoId { get; set; }
    public string Banco { get; set; } = string.Empty;
    public string Moneda { get; set; } = string.Empty;
    public int LTipoCuentaId { get; set; }
    public string TipoCuenta { get; set; } = string.Empty;
    public string SNroCuenta { get; set; } = string.Empty;
    public string SNombre { get; set; } = string.Empty;
    public string SCarnet { get; set; } = string.Empty;
    public int Estado { get; set; }
    public DateTime? FechaAdd { get; set; }
    public string? UsuarioAdd { get; set; }
    public DateTime? FechaMod { get; set; }
    public string? UsuarioMod { get; set; }
}
