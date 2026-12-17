using ApiGuardian.Application.Interfaces;
using ApiGuardian.Application.Interfaces.SionOffice;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quartz;

namespace ApiGuardian.Api.Jobs.SionOffice;

// Cada 3 horas: copia las cuentas activas de Sion Office a administracioncontacto y registra la corrida.
// Ver PLAN_SIONOFFICE_SYNC_CUENTAS.md.
[DisallowConcurrentExecution]
public sealed class SionOfficeSyncCuentaJob : IJob
{
    private readonly ISionOfficeSyncCuentaRepository _repositorio;
    private readonly ConfiguracionSionOfficeSyncCuenta _config;
    private readonly ILogger<SionOfficeSyncCuentaJob> _logger;

    public SionOfficeSyncCuentaJob(ISionOfficeSyncCuentaRepository repositorio,
        IOptions<ConfiguracionSionOfficeSyncCuenta> config, ILogger<SionOfficeSyncCuentaJob> logger)
    {
        _repositorio = repositorio;
        _config = config.Value;
        _logger = logger;
    }

    public async Task Execute(IJobExecutionContext context)
    {
        string logId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
        var (_, exito, mensaje) = await _repositorio.Sincronizar(logId, "cron", _config.Usuario);
        if (exito)
            _logger.LogInformation("SionOfficeSyncCuentaJob: {Mensaje}", mensaje);
        else
            _logger.LogWarning("SionOfficeSyncCuentaJob sin éxito: {Mensaje}", mensaje);
    }
}
