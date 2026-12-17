namespace ApiGuardian.Application.Interfaces.SionOffice;

// Sección "SionOfficeSyncCuenta" de appsettings.json: sincronización de cuentas Sion Office -> Guardian.
public class ConfiguracionSionOfficeSyncCuenta
{
    // false: no se registra el disparador de Quartz (el job no corre).
    public bool Habilitado { get; set; } = true;

    // Cada 3 horas en punto: 00:00, 03:00 ... 21:00 (hora de ZonaHoraria).
    public string Cron { get; set; } = "0 0 0/3 * * ?";
    public string ZonaHoraria { get; set; } = "America/La_Paz";

    // Se guarda en administracioncontacto.susuariomod y en el registro de la corrida.
    public string Usuario { get; set; } = "SionOfficeSync";

    // Disparo manual por HTTP (POST api/SionOffice/sync-cuentas/ejecutar). La API no tiene autenticación.
    public bool HabilitarEndpointManual { get; set; } = false;
}
