using ApiGuardian.Application.Interfaces;
using System.Text.RegularExpressions;
using ApiGuardian.Domain.DTO;

namespace CleanDapperApi.Api.Services;

public sealed class SionOfficeService : ISionOfficeService
{
    // Mismos valores que el select "Tipo de Cuenta" del formulario Ingreso Cuenta (FrontGuardian)
    // y que se guardan en cTieneCuenta.
    private static readonly IReadOnlyList<SionOfficeTipoCuentaDto> TiposCuenta = new[]
    {
        new SionOfficeTipoCuentaDto { LTipoCuentaId = 0, SNombre = "No Tiene Cuenta" },
        new SionOfficeTipoCuentaDto { LTipoCuentaId = 1, SNombre = "Cuenta de Banco SUS" },
        new SionOfficeTipoCuentaDto { LTipoCuentaId = 2, SNombre = "Cuenta de Banco BS" },
        new SionOfficeTipoCuentaDto { LTipoCuentaId = 3, SNombre = "Sion Pay" },
        new SionOfficeTipoCuentaDto { LTipoCuentaId = 4, SNombre = "Pagos a Terceros" },
    };

    // Sion Pay no tiene registro en administracionbanco: igual que FrontGuardian (components/Banco.js,
    // SION_PAY_LBANCO_ID) se maneja como banco virtual con lBancoId = 0.
    private const int SionPayBancoId = 0;
    private const string SionPayNombre = "SION PAY";

    private readonly ISionOfficeRepository _repository;

    public SionOfficeService(ISionOfficeRepository repository) => _repository = repository;

    public async Task<(bool Success, string Mensaje, SionOfficeCatalogosDto? Data)> ObtenerCatalogosAsync(string logTransaccionId)
    {
        try
        {
            var bancos = await _repository.GetBancos(logTransaccionId);
            var listaBanco = bancos.Data.ToList();
            if (!listaBanco.Any(b => NombreSionPay.IsMatch(b.SNombre ?? "")))
                listaBanco.Add(new SionOfficeBancoDto { LBancoId = SionPayBancoId, SNombre = SionPayNombre, SCodigo = "" });

            var data = new SionOfficeCatalogosDto
            {
                ListaTipoCuenta = TiposCuenta,
                ListaBanco = listaBanco,
            };
            return (bancos.Success, bancos.Mensaje, data);
        }
        catch (Exception ex)
        {
            return (false, ex.Message, null);
        }
    }

    // Tipos que solo admiten el banco SION PAY: 0 "No Tiene Cuenta" (se paga por Sion Pay) y 3 "Sion Pay".
    private static readonly HashSet<int> TiposCuentaSoloSionPay = new() { 0, 3 };
    private static readonly Regex NombreSionPay = new(@"sion\s*pay", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public async Task<(bool Success, string Mensaje, SionOfficeCuentaListaDto? Data)> ObtenerCuentaPorUsuarioAsync(string? lUsuarioIdSO, string logTransaccionId)
    {
        try
        {
            var usuarioIdSO = lUsuarioIdSO?.Trim();
            if (string.IsNullOrEmpty(usuarioIdSO))
                return (false, "El usuarioIdSO es obligatorio.", null);

            var r = await _repository.GetCuentaActivaPorUsuario(logTransaccionId, usuarioIdSO);
            return (r.Success, r.Mensaje, CompletarTipoCuenta(r.Data));
        }
        catch (Exception ex)
        {
            return (false, ex.Message, null);
        }
    }

    public async Task<(bool Success, string Mensaje, SionOfficeCuentaListaDto? Data)> ObtenerCuentaPorIdAsync(int lCuentaId, string logTransaccionId)
    {
        try
        {
            if (lCuentaId <= 0)
                return (false, "El lCuentaId es obligatorio.", null);

            var r = await _repository.GetCuentaPorId(logTransaccionId, lCuentaId);
            return (r.Success, r.Mensaje, CompletarTipoCuenta(r.Data));
        }
        catch (Exception ex)
        {
            return (false, ex.Message, null);
        }
    }

    public async Task<(bool Success, string Mensaje, int LCuentaId)> InsertarCuentaAsync(SionOfficeCuentaDto data, string? usuario, string logTransaccionId)
    {
        try
        {
            if (data == null)
                return (false, "Los datos de la cuenta son obligatorios.", 0);

            Normalizar(data);
            if (string.IsNullOrEmpty(data.LUsuarioIdSO))
                return (false, "El lUsuarioIdSO es obligatorio.", 0);
            if (data.LUsuarioIdSO.Length > 100)
                return (false, "El lUsuarioIdSO no puede superar 100 caracteres.", 0);

            var error = await ValidarCuentaAsync(data, logTransaccionId);
            if (error != null)
                return (false, error, 0);

            var r = await _repository.InsertCuenta(logTransaccionId, data, UsuarioAuditoria(usuario, data.LUsuarioIdSO));
            return (r.Success, r.Mensaje, r.LCuentaId);
        }
        catch (Exception ex)
        {
            return (false, ex.Message, 0);
        }
    }

    public async Task<(bool Success, string Mensaje)> ActualizarCuentaAsync(SionOfficeCuentaDto data, string? usuario, string logTransaccionId)
    {
        try
        {
            if (data == null || data.LCuentaId <= 0)
                return (false, "El lCuentaId es obligatorio.");

            var actual = await _repository.GetCuentaPorId(logTransaccionId, data.LCuentaId);
            if (actual.Data == null)
                return (false, actual.Success ? "No se encontró el registro." : actual.Mensaje);

            Normalizar(data);
            // El dueño de la cuenta no cambia: se toma el usuario registrado, no el del body.
            if (!string.IsNullOrEmpty(data.LUsuarioIdSO) && data.LUsuarioIdSO != actual.Data.LUsuarioIdSO)
                return (false, "No se puede cambiar el lUsuarioIdSO de una cuenta. Elimínela y registre una nueva.");
            data.LUsuarioIdSO = actual.Data.LUsuarioIdSO;

            var error = await ValidarCuentaAsync(data, logTransaccionId);
            if (error != null)
                return (false, error);

            return await _repository.UpdateCuenta(logTransaccionId, data, UsuarioAuditoria(usuario, data.LUsuarioIdSO));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool Success, string Mensaje)> EliminarCuentaAsync(int lCuentaId, string? usuario, string logTransaccionId)
    {
        try
        {
            if (lCuentaId <= 0)
                return (false, "El lCuentaId es obligatorio.");

            return await _repository.DeleteCuenta(logTransaccionId, lCuentaId, UsuarioAuditoria(usuario, null));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static void Normalizar(SionOfficeCuentaDto data)
    {
        data.LUsuarioIdSO = data.LUsuarioIdSO?.Trim();
        data.SNroCuenta = data.SNroCuenta?.Trim();
        data.SNombre = data.SNombre?.Trim().ToUpperInvariant();
        data.SCarnet = data.SCarnet?.Trim().ToUpperInvariant();
    }

    // Devuelve el mensaje de error o null si la cuenta es válida.
    private async Task<string?> ValidarCuentaAsync(SionOfficeCuentaDto data, string logTransaccionId)
    {
        if (TiposCuenta.All(t => t.LTipoCuentaId != data.LTipoCuentaId))
            return "El lTipoCuentaId no es válido.";
        if (data.Estado is not (0 or 1))
            return "El estado debe ser 0 o 1.";
        if (string.IsNullOrEmpty(data.SNroCuenta))
            return "El sNroCuenta es obligatorio.";
        if (data.SNroCuenta.Length > 50)
            return "El sNroCuenta no puede superar 50 caracteres.";
        if (string.IsNullOrEmpty(data.SNombre))
            return "El sNombre es obligatorio.";
        if (data.SNombre.Length > 150)
            return "El sNombre no puede superar 150 caracteres.";
        if (string.IsNullOrEmpty(data.SCarnet))
            return "El sCarnet es obligatorio.";
        if (data.SCarnet.Length > 30)
            return "El sCarnet no puede superar 30 caracteres.";

        var banco = data.LBancoId == SionPayBancoId
            ? SionPayNombre
            : await _repository.GetNombreBancoActivo(logTransaccionId, data.LBancoId);
        if (banco == null)
            return "El banco no existe o no está activo.";
        // Sion Pay (3) solo con el banco SION PAY, igual que FrontGuardian (IngresoCuenta.js);
        // en Sion Office "No Tiene Cuenta" (0) también se paga por Sion Pay.
        if (TiposCuentaSoloSionPay.Contains(data.LTipoCuentaId) && !NombreSionPay.IsMatch(banco))
            return "Para el tipo de cuenta seleccionado el banco debe ser SION PAY.";

        return null;
    }

    private static string UsuarioAuditoria(string? usuario, string? lUsuarioIdSO)
    {
        var u = !string.IsNullOrWhiteSpace(usuario) ? usuario.Trim()
              : !string.IsNullOrWhiteSpace(lUsuarioIdSO) ? lUsuarioIdSO
              : "SionOffice";
        return u.Length > 100 ? u[..100] : u;
    }

    private static SionOfficeCuentaListaDto? CompletarTipoCuenta(SionOfficeCuentaListaDto? cuenta)
    {
        if (cuenta != null)
        {
            cuenta.TipoCuenta = TiposCuenta.FirstOrDefault(t => t.LTipoCuentaId == cuenta.LTipoCuentaId)?.SNombre ?? "";
            if (cuenta.LBancoId == SionPayBancoId)
                cuenta.Banco = SionPayNombre;
        }
        return cuenta;
    }
}
