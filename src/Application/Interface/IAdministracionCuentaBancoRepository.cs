using ApiGuardian.Domain.Entities;
using ApiGuardian.Domain.DTO;

namespace ApiGuardian.Application.Interfaces;

public interface IAdministracionCuentaBancoRepository
{
    Task<(CuentaBanco Data, bool Success, string Mensaje)> GetCuentaBanco(string LogTransaccionId, int lContactoId);
    Task<(IEnumerable<CuentaBanco> Data, bool Success, string Mensaje, int Total)> GetAllCuentaBanco(string LogTransaccionId, int page, int pageSize, string? search);
    // Guarda también el historial (valores anteriores y nuevos, usuario y fecha) en historialcuentacontacto.
    Task<( bool Success, string Mensaje)> UpdateCuentaBanco(string LogTransaccionId, DataCuentaBanco data);
    Task<(IEnumerable<HistorialCuentaContactoDto> Data, bool Success, string Mensaje)> GetHistorialCuenta(string LogTransaccionId, int lContactoId);

}
