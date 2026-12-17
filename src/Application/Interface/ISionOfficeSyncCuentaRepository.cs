using ApiGuardian.Domain.DTO;

namespace ApiGuardian.Application.Interfaces;

public interface ISionOfficeSyncCuentaRepository
{
    /// <summary>
    /// Actualiza la cuenta de cobro de administracioncontacto con las cuentas activas de sionofficecuenta
    /// y registra la corrida. Si otra corrida está en curso (en cualquier instancia) no hace nada.
    /// </summary>
    Task<(SionOfficeSyncCuentaDto? Data, bool Success, string Mensaje)> Sincronizar(string LogTransaccionId, string origen, string usuario);

    Task<(IEnumerable<SionOfficeSyncCuentaDto> Data, bool Success, string Mensaje)> GetCorridas(string LogTransaccionId, DateTime? desde, DateTime? hasta, int limite);
    Task<(IEnumerable<HistorialCuentaContactoDto> Data, bool Success, string Mensaje)> GetDetalle(string LogTransaccionId, int lSyncId);
}
