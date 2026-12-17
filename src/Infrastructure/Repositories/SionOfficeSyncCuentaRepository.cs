using System.Data;
using Dapper;
using ApiGuardian.Application.Interfaces;
using ApiGuardian.Domain.DTO;
using ApiGuardian.Infrastructure.Persistence;

namespace ApiGuardian.Infrastructure.Repositories;

// Sincronización automática de cuentas Sion Office -> Guardian (job cada 3 horas).
// Mismas reglas que src/query/actualizar_cuentas_contacto_desde_sionoffice.sql. No toca dtfecharegistro.
public class SionOfficeSyncCuentaRepository : ISionOfficeSyncCuentaRepository
{
    private readonly DapperContext _context;
    private readonly ILogService _log;
    private const string NOMBREARCHIVO = "SionOfficeSyncCuentaRepository.cs";

    // Bloqueo de MySQL: evita corridas simultáneas aunque haya varias instancias de la API.
    private const string NombreLock = "guardian_sionoffice_sync_cuenta";

    public SionOfficeSyncCuentaRepository(DapperContext context, ILogService log)
    {
        _context = context;
        _log = log;
    }

    // Cuenta activa de Sion Office cruzada por CI con un contacto activo.
    private const string JoinCuentas = @"
            FROM administracioncontacto c
            INNER JOIN sionofficecuenta s
                    ON s.lusuarioidso = c.scedulaidentidad
                   AND s.estado = 1
            WHERE c.cbaja = '0'
              AND c.lcontacto_id > 0";

    // Algún dato distinto (comparación igual al script manual).
    private const string CondicionDifiere = @"
              AND NOT (
                    IFNULL(c.ctienecuenta, '') = CAST(s.ltipocuenta_id AS CHAR)
                AND IFNULL(c.lbanco_id, -1) = s.lbanco_id
                AND IFNULL(c.lcuentabanco, '') = s.snrocuenta
              )";

    private const string QueryContadores = @"
            SELECT
                COUNT(*) AS Leidas,
                IFNULL(SUM(c.lcontacto_id IS NULL), 0) AS SinContacto,
                IFNULL(SUM(c.lcontacto_id IS NOT NULL AND c.cbaja <> '0'), 0) AS Baja,
                IFNULL(SUM(c.lcontacto_id IS NOT NULL AND c.cbaja = '0'
                    AND IFNULL(c.ctienecuenta, '') = CAST(s.ltipocuenta_id AS CHAR)
                    AND IFNULL(c.lbanco_id, -1) = s.lbanco_id
                    AND IFNULL(c.lcuentabanco, '') = s.snrocuenta), 0) AS Coinciden
            FROM sionofficecuenta s
            LEFT JOIN administracioncontacto c ON c.scedulaidentidad = s.lusuarioidso
            WHERE s.estado = 1;";

    // Historial: un registro por contacto que cambia. Usuario = quien registró/modificó la cuenta en Sion Office.
    // Los campos que la sincronización no toca se guardan iguales en _ant y _nue.
    private const string QueryInsertHistorial = @"
            INSERT INTO historialcuentacontacto
                (lcontacto_id, sorigen, susuario, dtfecha, lsync_id, lcuentaso_id,
                 ctienecuenta_ant, ctienecuenta_nue, lbanco_id_ant, lbanco_id_nue,
                 lcuentabanco_ant, lcuentabanco_nue, lcodigobanco_ant, lcodigobanco_nue,
                 snombrecompleto_ant, snombrecompleto_nue, scedulaidentidad_ant, scedulaidentidad_nue,
                 lnit_ant, lnit_nue, cbaja_ant, cbaja_nue, sotro_ant, sotro_nue)
            SELECT c.lcontacto_id, @Origen,
                   COALESCE(NULLIF(s.usuariomod, ''), NULLIF(s.usuarioadd, ''), @Usuario),
                   NOW(), @SyncId, s.lcuenta_id,
                   c.ctienecuenta, CAST(s.ltipocuenta_id AS CHAR), c.lbanco_id, s.lbanco_id,
                   CAST(c.lcuentabanco AS CHAR), s.snrocuenta,
                   CAST(c.lcodigobanco AS CHAR), CAST(c.lcodigobanco AS CHAR),
                   c.snombrecompleto, c.snombrecompleto, c.scedulaidentidad, c.scedulaidentidad,
                   CAST(c.lnit AS CHAR), CAST(c.lnit AS CHAR), c.cbaja, c.cbaja, c.sotro, c.sotro"
            + JoinCuentas + CondicionDifiere + ";";

    private const string QueryUpdate = @"
            UPDATE administracioncontacto c
            INNER JOIN sionofficecuenta s
                    ON s.lusuarioidso = c.scedulaidentidad
                   AND s.estado = 1
            SET c.ctienecuenta = CAST(s.ltipocuenta_id AS CHAR),
                c.lbanco_id    = s.lbanco_id,
                c.lcuentabanco = s.snrocuenta,
                c.susuariomod  = @Usuario,
                c.dtfechamod   = NOW()
            WHERE c.cbaja = '0'
              AND c.lcontacto_id > 0" + CondicionDifiere + ";";

    private const string SelectCorrida = @"
            SELECT lsync_id AS LSyncId, dtinicio AS DtInicio, dtfin AS DtFin, sorigen AS SOrigen,
                   susuario AS SUsuario, sestado AS SEstado, lcuentas_leidas AS LCuentasLeidas,
                   lactualizados AS LActualizados, lya_coinciden AS LYaCoinciden,
                   lsin_contacto AS LSinContacto, lcontacto_baja AS LContactoBaja, smensaje AS SMensaje
            FROM sionofficesynccuenta";

    private sealed class Contadores
    {
        public int Leidas { get; set; }
        public int SinContacto { get; set; }
        public int Baja { get; set; }
        public int Coinciden { get; set; }
    }

    public async Task<(SionOfficeSyncCuentaDto? Data, bool Success, string Mensaje)> Sincronizar(string LogTransaccionId, string origen, string usuario)
    {
        const string nombreMetodo = "Sincronizar()";
        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [origen: {origen}, usuario: {usuario}]");

        using var connection = _context.CreateConnection();
        int syncId = 0;
        bool lockTomado = false;

        try
        {
            connection.Open();

            // Espera 0 s: si otra corrida tiene el bloqueo, esta se omite.
            lockTomado = await connection.ExecuteScalarAsync<int?>(
                "SELECT GET_LOCK(@Nombre, 0);", new { Nombre = NombreLock }) == 1;
            if (!lockTomado)
            {
                const string enCurso = "Otra sincronización de cuentas está en curso; esta corrida se omite.";
                _log.Warning(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, enCurso);
                return (null, false, enCurso);
            }

            // Cabecera fuera de la transacción: queda registrada aunque la corrida falle.
            syncId = await connection.ExecuteScalarAsync<int>(@"
                INSERT INTO sionofficesynccuenta (dtinicio, sorigen, susuario, sestado)
                VALUES (NOW(), @Origen, @Usuario, 'EN_CURSO');
                SELECT LAST_INSERT_ID();", new { Origen = origen, Usuario = usuario });

            var contadores = await connection.QuerySingleAsync<Contadores>(QueryContadores);

            int actualizados;
            using (var tx = connection.BeginTransaction())
            {
                int detalle = await connection.ExecuteAsync(QueryInsertHistorial,
                    new { SyncId = syncId, Usuario = usuario, Origen = HistorialCuentaContactoSql.OrigenSionOffice }, tx);
                actualizados = await connection.ExecuteAsync(QueryUpdate, new { Usuario = usuario }, tx);

                if (actualizados != detalle)
                {
                    tx.Rollback();
                    throw new InvalidOperationException(
                        $"Contactos actualizados ({actualizados}) distinto al historial registrado ({detalle}); se revirtió la corrida.");
                }
                tx.Commit();
            }

            string mensaje = $"Sincronización correcta: {actualizados} actualizado(s).";
            await connection.ExecuteAsync(@"
                UPDATE sionofficesynccuenta
                SET dtfin = NOW(), sestado = 'OK', lcuentas_leidas = @Leidas, lactualizados = @Actualizados,
                    lya_coinciden = @Coinciden, lsin_contacto = @SinContacto, lcontacto_baja = @Baja, smensaje = @Mensaje
                WHERE lsync_id = @SyncId;",
                new
                {
                    contadores.Leidas, Actualizados = actualizados, contadores.Coinciden,
                    contadores.SinContacto, contadores.Baja, Mensaje = mensaje, SyncId = syncId
                });

            var data = await connection.QuerySingleAsync<SionOfficeSyncCuentaDto>(
                SelectCorrida + " WHERE lsync_id = @SyncId;", new { SyncId = syncId });

            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo,
                $"Fin de metodo [sync: {syncId}, leidas: {contadores.Leidas}, actualizados: {actualizados}, coinciden: {contadores.Coinciden}, sinContacto: {contadores.SinContacto}, baja: {contadores.Baja}]");
            return (data, true, mensaje);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [sync: {syncId}]", ex);
            if (syncId > 0)
            {
                try
                {
                    await connection.ExecuteAsync(@"
                        UPDATE sionofficesynccuenta SET dtfin = NOW(), sestado = 'ERROR', smensaje = @Mensaje
                        WHERE lsync_id = @SyncId;",
                        new { Mensaje = Recortar(ex.Message, 1000), SyncId = syncId });
                }
                catch (Exception exCierre)
                {
                    _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "No se pudo cerrar la corrida como ERROR", exCierre);
                }
            }
            return (null, false, $"Error en la sincronización de cuentas: {ex.Message}");
        }
        finally
        {
            if (lockTomado)
            {
                try { await connection.ExecuteAsync("SELECT RELEASE_LOCK(@Nombre);", new { Nombre = NombreLock }); }
                catch (Exception ex) { _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "No se pudo liberar el bloqueo", ex); }
            }
        }
    }

    public async Task<(IEnumerable<SionOfficeSyncCuentaDto> Data, bool Success, string Mensaje)> GetCorridas(string LogTransaccionId, DateTime? desde, DateTime? hasta, int limite)
    {
        const string nombreMetodo = "GetCorridas()";
        string query = SelectCorrida + @"
            WHERE (@Desde IS NULL OR dtinicio >= @Desde)
              AND (@Hasta IS NULL OR dtinicio < DATE_ADD(@Hasta, INTERVAL 1 DAY))
            ORDER BY lsync_id DESC
            LIMIT @Limite;";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [desde: {desde}, hasta: {hasta}, limite: {limite}]");
        try
        {
            using var connection = _context.CreateConnection();
            var data = (await connection.QueryAsync<SionOfficeSyncCuentaDto>(query,
                new { Desde = desde?.Date, Hasta = hasta?.Date, Limite = limite })).ToList();
            string mensaje = data.Count > 0 ? "Datos obtenidos correctamente." : "No se encontraron registros.";
            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [total: {data.Count}]");
            return (data, data.Count > 0, mensaje);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<SionOfficeSyncCuentaDto>(), false, $"Error al obtener corridas: {ex.Message}");
        }
    }

    public async Task<(IEnumerable<HistorialCuentaContactoDto> Data, bool Success, string Mensaje)> GetDetalle(string LogTransaccionId, int lSyncId)
    {
        const string nombreMetodo = "GetDetalle()";
        const string query = HistorialCuentaContactoSql.Select + @"
            WHERE h.lsync_id = @SyncId
            ORDER BY h.lhistorial_id;";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [sync: {lSyncId}]");
        try
        {
            using var connection = _context.CreateConnection();
            var data = (await connection.QueryAsync<HistorialCuentaContactoDto>(query, new { SyncId = lSyncId })).ToList();
            string mensaje = data.Count > 0 ? "Datos obtenidos correctamente." : "La corrida no modificó contactos.";
            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [total: {data.Count}]");
            return (data, data.Count > 0, mensaje);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<HistorialCuentaContactoDto>(), false, $"Error al obtener detalle: {ex.Message}");
        }
    }

    private static string Recortar(string texto, int max) => texto.Length <= max ? texto : texto[..max];
}
