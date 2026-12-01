using ApiGuardian.Domain.DTO;

namespace ApiGuardian.Application.Interfaces;

public interface ISionOfficeRepository
{
    Task<(IEnumerable<SionOfficeBancoDto> Data, bool Success, string Mensaje)> GetBancos(string LogTransaccionId);

    Task<(SionOfficeCuentaListaDto? Data, bool Success, string Mensaje)> GetCuentaActivaPorUsuario(string LogTransaccionId, string lUsuarioIdSO);
    Task<(SionOfficeCuentaListaDto? Data, bool Success, string Mensaje)> GetCuentaPorId(string LogTransaccionId, int lCuentaId);
    // Insert y Update validan "una sola cuenta activa por usuario" dentro de un bloqueo por usuario (GET_LOCK).
    Task<(int LCuentaId, bool Success, string Mensaje)> InsertCuenta(string LogTransaccionId, SionOfficeCuentaDto data, string usuario);
    Task<(bool Success, string Mensaje)> UpdateCuenta(string LogTransaccionId, SionOfficeCuentaDto data, string usuario);
    Task<(bool Success, string Mensaje)> DeleteCuenta(string LogTransaccionId, int lCuentaId, string usuario);

    /// <summary>Nombre del banco si existe y está activo; null en caso contrario.</summary>
    Task<string?> GetNombreBancoActivo(string LogTransaccionId, int lBancoId);
}
