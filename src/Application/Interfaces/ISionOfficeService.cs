using ApiGuardian.Domain.DTO;

namespace ApiGuardian.Application.Interfaces;

public interface ISionOfficeService
{
    Task<(bool Success, string Mensaje, SionOfficeCatalogosDto? Data)> ObtenerCatalogosAsync(string logTransaccionId);

    Task<(bool Success, string Mensaje, SionOfficeCuentaListaDto? Data)> ObtenerCuentaPorUsuarioAsync(string? lUsuarioIdSO, string logTransaccionId);
    Task<(bool Success, string Mensaje, SionOfficeCuentaListaDto? Data)> ObtenerCuentaPorIdAsync(int lCuentaId, string logTransaccionId);
    Task<(bool Success, string Mensaje, int LCuentaId)> InsertarCuentaAsync(SionOfficeCuentaDto data, string? usuario, string logTransaccionId);
    Task<(bool Success, string Mensaje)> ActualizarCuentaAsync(SionOfficeCuentaDto data, string? usuario, string logTransaccionId);
    Task<(bool Success, string Mensaje)> EliminarCuentaAsync(int lCuentaId, string? usuario, string logTransaccionId);
}
