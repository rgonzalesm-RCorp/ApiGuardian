using Dapper;
using ApiGuardian.Domain.Entities;
using ApiGuardian.Domain.DTO;
using ApiGuardian.Application.Interfaces;
using ApiGuardian.Infrastructure.Persistence;
using Newtonsoft.Json;

namespace ApiGuardian.Infrastructure.Repositories;

public class AdministracionCuentaBancoRepository : IAdministracionCuentaBancoRepository
{
    private readonly DapperContext _context;
    private readonly ILogService _log;
    private string NOMBREARCHIVO = "AdministracionCuentaBancoRepository.CS";
    public AdministracionCuentaBancoRepository(DapperContext context, ILogService log)
    {
        _context = context;
        _log = log;
    }
    public async Task<(CuentaBanco Data, bool Success, string Mensaje)> GetCuentaBanco(string LogTransaccionId, int lContactoId)
    {
        string nombreMetodo = "GetCuentaBanco()";

        const string query = @"
            SELECT 
                lcontacto_id AS LContactoId, 
                ctienecuenta AS CTieneCuenta, 
                lcuentabanco AS LCuentaBanco, 
                lcodigobanco AS LCodigoBanco, 
                cbaja AS CBaja, 
                snombrecompleto AS SNombreCompleto, 
                dtfecharegistro AS FechaRegistro, 
                scedulaidentidad AS SCedulaIdentidad, 
                lnit AS LNit 
            FROM administracioncontacto 
            WHERE lcontacto_id = @LContactoId;
        ";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [script: {query}]");

        try
        {
            using var connection = _context.CreateConnection();

            var data = await connection.QueryFirstOrDefaultAsync<CuentaBanco>(query, new { LContactoId = lContactoId });

            bool success = data != null;
            string mensaje = success ? "Datos obtenidos correctamente." : "No se encontró el contacto solicitado.";

            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo,
                $"Fin de metodo [mensaje: {mensaje}, data:{JsonConvert.SerializeObject(data, Formatting.Indented)}]");

            return (data ?? new CuentaBanco(), success, mensaje);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (new CuentaBanco(), false, $"Error al obtener cuenta bancaria: {ex.Message}");
        }
    }
    public async Task<(IEnumerable<CuentaBanco> Data, bool Success, string Mensaje, int Total)> GetAllCuentaBanco(string LogTransaccionId, int page, int pageSize, string? search)
    {
        string nombreMetodo = "GetAllCuentaBanco()";

        search ??= "";

        const string queryData = @"
            SELECT 
                AC.lcontacto_id AS LContactoId, 
                AC.ctienecuenta AS CTieneCuenta, 
                AC.lcuentabanco AS LCuentaBanco, 
                AC.lcodigobanco AS LCodigoBanco, 
                AC.cbaja AS CBaja, 
                AC.snombrecompleto AS SNombreCompleto, 
                AC.dtfecharegistro AS FechaRegistro, 
                AC.scedulaidentidad AS SCedulaIdentidad, 
                AC.lnit AS LNit,
                IFNULL(AB.lbanco_id, 0) AS LBancoId,
                IFNULL(AB.snombre, '') AS Banco,
                AC.sotro AS Comentario,
                IFNULL(AM.snombre, '') AS Moneda
            FROM administracioncontacto AC
            LEFT JOIN administracionbanco AB ON AB.lbanco_id = AC.lbanco_id
            LEFT JOIN administracionmoneda AM ON AM.lmoneda_id = AB.lmoneda_id
            WHERE (AC.snombrecompleto LIKE @Search OR AC.scedulaidentidad LIKE @Search) 
            AND AC.lcontacto_id > 0 
            AND AC.cbaja = 0
            LIMIT @PageSize OFFSET @Page;
        ";

        const string queryTotal = @"
            SELECT COUNT(*) 
            FROM administracioncontacto AC
            LEFT JOIN administracionbanco AB ON AB.lbanco_id = AC.lbanco_id
            LEFT JOIN administracionmoneda AM ON AM.lmoneda_id = AB.lmoneda_id
            WHERE (AC.snombrecompleto LIKE @Search OR AC.scedulaidentidad LIKE @Search) 
            AND AC.lcontacto_id > 0 
            AND AC.cbaja = 0;
        ";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [scriptData: {queryData}]");
        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [scriptTotal: {queryTotal}]");

        try
        {
            using var connection = _context.CreateConnection();

            var parameters = new
            {
                Search = $"%{search}%",
                PageSize = pageSize,
                Page = page
            };

            var data = await connection.QueryAsync<CuentaBanco>(queryData, parameters);
            var total = await connection.ExecuteScalarAsync<int>(queryTotal, parameters);

            bool success = data != null && data.Any();
            string mensaje = success ? "Datos obtenidos correctamente." : "No se encontraron registros.";

            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo,
                $"Fin de metodo [mensaje: {mensaje}, total:{total}, data:{JsonConvert.SerializeObject(data, Formatting.Indented)}]");

            return (data ?? Enumerable.Empty<CuentaBanco>(), success, mensaje, total);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<CuentaBanco>(), false, $"Error al obtener cuentas bancarias: {ex.Message}", 0);
        }
    }
    // Valores de la cuenta del contacto tal como están en la base (texto para comparar y guardar en el historial).
    // record con propiedades (no posicional): Dapper mapea por nombre y la comparación es por valor.
    private sealed record EstadoCuenta
    {
        public string? CTieneCuenta { get; init; }
        public int? LBancoId { get; init; }
        public string? LCuentaBanco { get; init; }
        public string? LCodigoBanco { get; init; }
        public string? SNombreCompleto { get; init; }
        public string? SCedulaIdentidad { get; init; }
        public string? LNit { get; init; }
        public string? CBaja { get; init; }
        public string? SOtro { get; init; }
    }

    private const string QueryEstadoCuenta = @"
            SELECT CAST(ctienecuenta AS CHAR) AS CTieneCuenta, lbanco_id AS LBancoId,
                   CAST(lcuentabanco AS CHAR) AS LCuentaBanco, CAST(lcodigobanco AS CHAR) AS LCodigoBanco,
                   snombrecompleto AS SNombreCompleto, scedulaidentidad AS SCedulaIdentidad,
                   CAST(lnit AS CHAR) AS LNit, CAST(cbaja AS CHAR) AS CBaja, sotro AS SOtro
            FROM administracioncontacto
            WHERE lcontacto_id = @LContactoId";

    private const string QueryInsertHistorial = @"
            INSERT INTO historialcuentacontacto
                (lcontacto_id, sorigen, susuario, dtfecha,
                 ctienecuenta_ant, ctienecuenta_nue, lbanco_id_ant, lbanco_id_nue,
                 lcuentabanco_ant, lcuentabanco_nue, lcodigobanco_ant, lcodigobanco_nue,
                 snombrecompleto_ant, snombrecompleto_nue, scedulaidentidad_ant, scedulaidentidad_nue,
                 lnit_ant, lnit_nue, cbaja_ant, cbaja_nue, sotro_ant, sotro_nue)
            VALUES
                (@LContactoId, @Origen, @Usuario, NOW(),
                 @CTieneCuentaAnt, @CTieneCuentaNue, @LBancoIdAnt, @LBancoIdNue,
                 @LCuentaBancoAnt, @LCuentaBancoNue, @LCodigoBancoAnt, @LCodigoBancoNue,
                 @SNombreCompletoAnt, @SNombreCompletoNue, @SCedulaIdentidadAnt, @SCedulaIdentidadNue,
                 @LNitAnt, @LNitNue, @CBajaAnt, @CBajaNue, @SOtroAnt, @SOtroNue);";

    public async Task<(bool Success, string Mensaje)> UpdateCuentaBanco(string LogTransaccionId, DataCuentaBanco data)
    {
        string nombreMetodo = "UpdateCuentaBanco()";

        const string query = @"
            UPDATE administracioncontacto
            SET
                ctienecuenta = @CTieneCuenta,
                lcuentabanco = @LCuentaBanco,
                lcodigobanco = @LCodigoBanco,
                cbaja = @CBaja,
                snombrecompleto = @SNombreCompleto,
                -- dtfecharegistro NO se actualiza nunca desde Ingreso de cuentas (regla de negocio).
                scedulaidentidad = @SCedulaIdentidad,
                lnit = @LNit,
                susuariomod = @Usuario,
                dtfechamod = NOW(),
                lbanco_id = @LBancoId,
                sotro = @Comentario
            WHERE lcontacto_id = @LContactoId;
        ";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [script: {query}]");

        try
        {
            using var connection = _context.CreateConnection();
            connection.Open();
            using var tx = connection.BeginTransaction();

            // Valores anteriores, con bloqueo de la fila hasta terminar.
            var anterior = await connection.QueryFirstOrDefaultAsync<EstadoCuenta>(
                QueryEstadoCuenta + " FOR UPDATE;", new { data.LContactoId }, tx);

            var rows = await connection.ExecuteAsync(query, new
            {
                data.LContactoId,
                data.CTieneCuenta,
                data.LCuentaBanco,
                data.LCodigoBanco,
                data.CBaja,
                data.SNombreCompleto,
                data.SCedulaIdentidad,
                data.LNit,
                Usuario = data.usuario,
                data.LBancoId,
                data.Comentario
            }, tx);

            bool success = rows > 0;
            bool historial = false;

            // Historial: valores que había y los que se ingresaron (leídos de la base, ya convertidos), usuario y fecha.
            if (success && anterior != null)
            {
                var nuevo = await connection.QueryFirstAsync<EstadoCuenta>(QueryEstadoCuenta + ";", new { data.LContactoId }, tx);
                if (nuevo != anterior)
                {
                    await connection.ExecuteAsync(QueryInsertHistorial, new
                    {
                        data.LContactoId,
                        Origen = HistorialCuentaContactoSql.OrigenIngresoCuenta,
                        Usuario = string.IsNullOrWhiteSpace(data.usuario) ? "SIN USUARIO" : data.usuario.Trim(),
                        CTieneCuentaAnt = anterior.CTieneCuenta, CTieneCuentaNue = nuevo.CTieneCuenta,
                        LBancoIdAnt = anterior.LBancoId, LBancoIdNue = nuevo.LBancoId,
                        LCuentaBancoAnt = anterior.LCuentaBanco, LCuentaBancoNue = nuevo.LCuentaBanco,
                        LCodigoBancoAnt = anterior.LCodigoBanco, LCodigoBancoNue = nuevo.LCodigoBanco,
                        SNombreCompletoAnt = anterior.SNombreCompleto, SNombreCompletoNue = nuevo.SNombreCompleto,
                        SCedulaIdentidadAnt = anterior.SCedulaIdentidad, SCedulaIdentidadNue = nuevo.SCedulaIdentidad,
                        LNitAnt = anterior.LNit, LNitNue = nuevo.LNit,
                        CBajaAnt = anterior.CBaja, CBajaNue = nuevo.CBaja,
                        SOtroAnt = anterior.SOtro, SOtroNue = nuevo.SOtro
                    }, tx);
                    historial = true;
                }
            }

            tx.Commit();
            string mensaje = success ? "Registro actualizado correctamente." : "No se encontró el registro o no se realizaron cambios.";

            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo,
                $"Fin de metodo [mensaje: {mensaje}, rowsAffected:{rows}, historial:{historial}, data:{JsonConvert.SerializeObject(data, Formatting.Indented)}]");

            return (success, mensaje);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (false, $"Error al actualizar cuenta bancaria: {ex.Message}");
        }
    }

    public async Task<(IEnumerable<HistorialCuentaContactoDto> Data, bool Success, string Mensaje)> GetHistorialCuenta(string LogTransaccionId, int lContactoId)
    {
        string nombreMetodo = "GetHistorialCuenta()";
        const string query = HistorialCuentaContactoSql.Select + @"
            WHERE h.lcontacto_id = @LContactoId
            ORDER BY h.dtfecha DESC, h.lhistorial_id DESC;";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [contacto: {lContactoId}]");
        try
        {
            using var connection = _context.CreateConnection();
            var data = (await connection.QueryAsync<HistorialCuentaContactoDto>(query, new { LContactoId = lContactoId })).ToList();
            string mensaje = data.Count > 0 ? "Datos obtenidos correctamente." : "El contacto no tiene historial de cuenta.";
            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [total: {data.Count}]");
            return (data, data.Count > 0, mensaje);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<HistorialCuentaContactoDto>(), false, $"Error al obtener historial de cuenta: {ex.Message}");
        }
    }
}
