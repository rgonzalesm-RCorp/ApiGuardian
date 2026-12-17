using Microsoft.AspNetCore.Mvc;
using ApiGuardian.Application.Interfaces;
using ApiGuardian.Domain.DTO;
using ApiGuardian.Application.Interfaces.SionOffice;
using Microsoft.Extensions.Options;

namespace CleanDapperApi.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SionOfficeController : ControllerBase
{
    private readonly ISionOfficeService _service;
    private readonly ISionOfficeSyncCuentaRepository _syncCuenta;
    private readonly ConfiguracionSionOfficeSyncCuenta _configSync;

    public SionOfficeController(ISionOfficeService service, ISionOfficeSyncCuentaRepository syncCuenta,
        IOptions<ConfiguracionSionOfficeSyncCuenta> configSync)
    {
        _service = service;
        _syncCuenta = syncCuenta;
        _configSync = configSync.Value;
    }

    private static string NuevoLogId() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();

    [HttpGet("catalogos")]
    public async Task<IActionResult> GetCatalogos()
    {
        var r = await _service.ObtenerCatalogosAsync(DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
        return Ok(new { status = r.Success, mensaje = r.Mensaje, data = r.Data });
    }

    [HttpGet("cuenta")]
    public async Task<IActionResult> GetCuentaPorUsuario([FromHeader(Name = "usuarioIdSO")] string? usuarioIdSO)
    {
        var r = await _service.ObtenerCuentaPorUsuarioAsync(usuarioIdSO, NuevoLogId());
        return Ok(new { status = r.Success, mensaje = r.Mensaje, data = r.Data });
    }

    [HttpGet("cuenta/id")]
    public async Task<IActionResult> GetCuentaPorId([FromHeader(Name = "lCuentaId")] int lCuentaId)
    {
        var r = await _service.ObtenerCuentaPorIdAsync(lCuentaId, NuevoLogId());
        return Ok(new { status = r.Success, mensaje = r.Mensaje, data = r.Data });
    }

    [HttpPost("cuenta/insert")]
    public async Task<IActionResult> InsertCuenta(SionOfficeCuentaDto data, [FromHeader(Name = "usuario")] string? usuario)
    {
        var r = await _service.InsertarCuentaAsync(data, usuario, NuevoLogId());
        return Ok(new { status = r.Success, mensaje = r.Mensaje, data = new { lCuentaId = r.LCuentaId } });
    }

    [HttpPut("cuenta/update")]
    public async Task<IActionResult> UpdateCuenta(SionOfficeCuentaDto data, [FromHeader(Name = "usuario")] string? usuario)
    {
        var r = await _service.ActualizarCuentaAsync(data, usuario, NuevoLogId());
        return Ok(new { status = r.Success, mensaje = r.Mensaje, data = "" });
    }

    [HttpDelete("cuenta/delete")]
    public async Task<IActionResult> DeleteCuenta([FromHeader(Name = "lCuentaId")] int lCuentaId, [FromHeader(Name = "usuario")] string? usuario)
    {
        var r = await _service.EliminarCuentaAsync(lCuentaId, usuario, NuevoLogId());
        return Ok(new { status = r.Success, mensaje = r.Mensaje, data = "" });
    }

    // ---- Sincronización de cuentas Sion Office -> Guardian (job cada 3 horas) ----

    [HttpGet("sync-cuentas")]
    public async Task<IActionResult> GetCorridasSync([FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, [FromQuery] int limite = 50)
    {
        var r = await _syncCuenta.GetCorridas(NuevoLogId(), desde, hasta, Math.Clamp(limite, 1, 500));
        return Ok(new { status = r.Success, mensaje = r.Mensaje, data = r.Data });
    }

    [HttpGet("sync-cuentas/{lSyncId:int}")]
    public async Task<IActionResult> GetDetalleSync(int lSyncId)
    {
        var r = await _syncCuenta.GetDetalle(NuevoLogId(), lSyncId);
        return Ok(new { status = r.Success, mensaje = r.Mensaje, data = r.Data });
    }

    [HttpPost("sync-cuentas/ejecutar")]
    public async Task<IActionResult> EjecutarSync([FromHeader(Name = "usuario")] string? usuario)
    {
        if (!_configSync.HabilitarEndpointManual)
            return Ok(new { status = false, mensaje = "La ejecución manual está deshabilitada (SionOfficeSyncCuenta:HabilitarEndpointManual).", data = "" });

        string usuarioCorrida = string.IsNullOrWhiteSpace(usuario) ? _configSync.Usuario : usuario.Trim();
        var r = await _syncCuenta.Sincronizar(NuevoLogId(), "manual", usuarioCorrida);
        return Ok(new { status = r.Success, mensaje = r.Mensaje, data = r.Data });
    }
}
