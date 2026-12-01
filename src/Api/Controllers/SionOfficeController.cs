using Microsoft.AspNetCore.Mvc;
using ApiGuardian.Application.Interfaces;
using ApiGuardian.Domain.DTO;

namespace CleanDapperApi.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SionOfficeController : ControllerBase
{
    private readonly ISionOfficeService _service;

    public SionOfficeController(ISionOfficeService service) => _service = service;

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
}
