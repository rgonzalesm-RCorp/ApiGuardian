using System.Data;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using ApiGuardian.Application.Interfaces;
using ApiGuardian.Domain.DTO;
using ApiGuardian.Infrastructure.Persistence;
using Newtonsoft.Json;

namespace ApiGuardian.Infrastructure.Repositories;

public class SionOfficeRepository : ISionOfficeRepository
{
    private readonly DapperContext _context;
    private readonly ILogService _log;
    private const string NOMBREARCHIVO = "SionOfficeRepository.cs";

    public SionOfficeRepository(DapperContext context, ILogService log)
    {
        _context = context;
        _log = log;
    }

    public async Task<(IEnumerable<SionOfficeBancoDto> Data, bool Success, string Mensaje)> GetBancos(string LogTransaccionId)
    {
        const string nombreMetodo = "GetBancos()";

        const string query = @"
            SELECT 
                ab.lbanco_id AS LBancoId,
                ab.snombre AS SNombre,
                ab.scodigo AS SCodigo
            FROM administracionbanco ab
            INNER JOIN administracionmoneda am ON am.lmoneda_id = ab.lmoneda_id
            WHERE ab.estado = 1;
        ";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [script: {query}]");

        try
        {
            using var connection = _context.CreateConnection();
            var data = (await connection.QueryAsync<SionOfficeBancoDto>(query)).ToList();

            bool success = data.Count > 0;
            string mensaje = success ? "Datos obtenidos correctamente." : "No se encontraron registros.";

            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo,
                $"Fin de metodo [mensaje: {mensaje}, total:{data.Count}, data:{JsonConvert.SerializeObject(data, Formatting.Indented)}]");

            return (data, success, mensaje);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<SionOfficeBancoDto>(), false, $"Error al obtener bancos: {ex.Message}");
        }
    }

    private const string SelectCuenta = @"
            SELECT 
                c.lcuenta_id AS LCuentaId,
                c.lusuarioidso AS LUsuarioIdSO,
                c.lbanco_id AS LBancoId,
                IFNULL(ab.snombre, '') AS Banco,
                IFNULL(am.snombre, '') AS Moneda,
                c.ltipocuenta_id AS LTipoCuentaId,
                c.snrocuenta AS SNroCuenta,
                c.snombre AS SNombre,
                c.scarnet AS SCarnet,
                c.estado AS Estado,
                c.fechaadd AS FechaAdd,
                c.usuarioadd AS UsuarioAdd,
                c.fechamod AS FechaMod,
                c.usuariomod AS UsuarioMod
            FROM sionofficecuenta c
            LEFT JOIN administracionbanco ab ON ab.lbanco_id = c.lbanco_id
            LEFT JOIN administracionmoneda am ON am.lmoneda_id = ab.lmoneda_id";

    // Carnet y nro. de cuenta son datos personales: en el log solo se dejan los últimos 4 caracteres.
    private static string Enmascarar(string? valor) =>
        string.IsNullOrEmpty(valor) ? "" : valor.Length <= 4 ? new string('*', valor.Length) : new string('*', valor.Length - 4) + valor[^4..];

    private static string ResumenLog(SionOfficeCuentaListaDto? c) =>
        c == null ? "null" : $"lCuentaId:{c.LCuentaId}, lUsuarioIdSO:{c.LUsuarioIdSO}, lBancoId:{c.LBancoId}, lTipoCuentaId:{c.LTipoCuentaId}, sNroCuenta:{Enmascarar(c.SNroCuenta)}, sCarnet:{Enmascarar(c.SCarnet)}, estado:{c.Estado}";

    private static string ResumenLog(SionOfficeCuentaDto c) =>
        $"lCuentaId:{c.LCuentaId}, lUsuarioIdSO:{c.LUsuarioIdSO}, lBancoId:{c.LBancoId}, lTipoCuentaId:{c.LTipoCuentaId}, sNroCuenta:{Enmascarar(c.SNroCuenta)}, sCarnet:{Enmascarar(c.SCarnet)}, estado:{c.Estado}";

    public async Task<(SionOfficeCuentaListaDto? Data, bool Success, string Mensaje)> GetCuentaActivaPorUsuario(string LogTransaccionId, string lUsuarioIdSO)
    {
        const string nombreMetodo = "GetCuentaActivaPorUsuario()";
        const string query = SelectCuenta + @"
            WHERE c.lusuarioidso = @LUsuarioIdSO AND c.estado = 1
            ORDER BY c.lcuenta_id DESC
            LIMIT 1;";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [lUsuarioIdSO: {lUsuarioIdSO}, script: {query}]");

        try
        {
            using var connection = _context.CreateConnection();
            var data = await connection.QueryFirstOrDefaultAsync<SionOfficeCuentaListaDto>(query, new { LUsuarioIdSO = lUsuarioIdSO });

            bool success = data != null;
            string mensaje = success ? "Datos obtenidos correctamente." : "El usuario no tiene una cuenta activa.";

            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [mensaje: {mensaje}, data: {ResumenLog(data)}]");
            return (data, success, mensaje);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (null, false, $"Error al obtener la cuenta: {ex.Message}");
        }
    }

    public async Task<(SionOfficeCuentaListaDto? Data, bool Success, string Mensaje)> GetCuentaPorId(string LogTransaccionId, int lCuentaId)
    {
        const string nombreMetodo = "GetCuentaPorId()";
        const string query = SelectCuenta + @"
            WHERE c.lcuenta_id = @LCuentaId;";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [lCuentaId: {lCuentaId}, script: {query}]");

        try
        {
            using var connection = _context.CreateConnection();
            var data = await connection.QueryFirstOrDefaultAsync<SionOfficeCuentaListaDto>(query, new { LCuentaId = lCuentaId });

            bool success = data != null;
            string mensaje = success ? "Datos obtenidos correctamente." : "No se encontró el registro.";

            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [mensaje: {mensaje}, data: {ResumenLog(data)}]");
            return (data, success, mensaje);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (null, false, $"Error al obtener la cuenta: {ex.Message}");
        }
    }

    public async Task<(int LCuentaId, bool Success, string Mensaje)> InsertCuenta(string LogTransaccionId, SionOfficeCuentaDto data, string usuario)
    {
        const string nombreMetodo = "InsertCuenta()";
        const string query = @"
            INSERT INTO sionofficecuenta
                (lusuarioidso, lbanco_id, ltipocuenta_id, snrocuenta, snombre, scarnet, estado,
                 fechaadd, usuarioadd, fechamod, usuariomod)
            VALUES
                (@LUsuarioIdSO, @LBancoId, @LTipoCuentaId, @SNroCuenta, @SNombre, @SCarnet, @Estado,
                 NOW(), @Usuario, NOW(), @Usuario);
            SELECT LAST_INSERT_ID();";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [data: {ResumenLog(data)}, usuario: {usuario}, script: {query}]");

        try
        {
            using var connection = _context.CreateConnection();
            connection.Open();

            var nombreLock = NombreLock(data.LUsuarioIdSO!);
            if (!await ObtenerLock(connection, nombreLock))
                return (0, false, "No se pudo registrar la cuenta en este momento, intente nuevamente.");

            try
            {
                if (data.Estado == 1 && await ContarCuentasActivas(connection, data.LUsuarioIdSO!, 0) > 0)
                {
                    const string msj = "El usuario ya tiene una cuenta activa. Actualícela o elimínela antes de registrar otra.";
                    _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [mensaje: {msj}]");
                    return (0, false, msj);
                }

                var id = await connection.ExecuteScalarAsync<int>(query, new
                {
                    data.LUsuarioIdSO,
                    data.LBancoId,
                    data.LTipoCuentaId,
                    data.SNroCuenta,
                    data.SNombre,
                    data.SCarnet,
                    data.Estado,
                    Usuario = usuario
                });

                bool success = id > 0;
                string mensaje = success ? "Registro insertado correctamente." : "No se realizó el guardado.";

                _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [mensaje: {mensaje}, lCuentaId: {id}]");
                return (id, success, mensaje);
            }
            finally
            {
                await LiberarLock(connection, nombreLock);
            }
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (0, false, $"Error al insertar la cuenta: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Mensaje)> UpdateCuenta(string LogTransaccionId, SionOfficeCuentaDto data, string usuario)
    {
        const string nombreMetodo = "UpdateCuenta()";
        // lusuarioidso no se actualiza: una cuenta no cambia de dueño.
        const string query = @"
            UPDATE sionofficecuenta
            SET
                lbanco_id = @LBancoId,
                ltipocuenta_id = @LTipoCuentaId,
                snrocuenta = @SNroCuenta,
                snombre = @SNombre,
                scarnet = @SCarnet,
                estado = @Estado,
                fechamod = NOW(),
                usuariomod = @Usuario
            WHERE lcuenta_id = @LCuentaId;";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [data: {ResumenLog(data)}, usuario: {usuario}, script: {query}]");

        try
        {
            using var connection = _context.CreateConnection();
            connection.Open();

            var nombreLock = NombreLock(data.LUsuarioIdSO!);
            if (!await ObtenerLock(connection, nombreLock))
                return (false, "No se pudo actualizar la cuenta en este momento, intente nuevamente.");

            try
            {
                if (data.Estado == 1 && await ContarCuentasActivas(connection, data.LUsuarioIdSO!, data.LCuentaId) > 0)
                {
                    const string msj = "El usuario ya tiene otra cuenta activa.";
                    _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [mensaje: {msj}]");
                    return (false, msj);
                }

                var rows = await connection.ExecuteAsync(query, new
                {
                    data.LCuentaId,
                    data.LBancoId,
                    data.LTipoCuentaId,
                    data.SNroCuenta,
                    data.SNombre,
                    data.SCarnet,
                    data.Estado,
                    Usuario = usuario
                });

                bool success = rows > 0;
                string mensaje = success ? "Registro actualizado correctamente." : "No se encontró el registro o no se realizaron cambios.";

                _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [mensaje: {mensaje}, rowsAffected: {rows}]");
                return (success, mensaje);
            }
            finally
            {
                await LiberarLock(connection, nombreLock);
            }
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (false, $"Error al actualizar la cuenta: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Mensaje)> DeleteCuenta(string LogTransaccionId, int lCuentaId, string usuario)
    {
        const string nombreMetodo = "DeleteCuenta()";
        const string query = @"
            UPDATE sionofficecuenta
            SET
                estado = 0,
                fechamod = NOW(),
                usuariomod = @Usuario
            WHERE lcuenta_id = @LCuentaId AND estado = 1;";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [lCuentaId: {lCuentaId}, usuario: {usuario}, script: {query}]");

        try
        {
            using var connection = _context.CreateConnection();
            var rows = await connection.ExecuteAsync(query, new { LCuentaId = lCuentaId, Usuario = usuario });

            bool success = rows > 0;
            string mensaje = success ? "Registro eliminado correctamente." : "No se encontró una cuenta activa con ese id.";

            _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [mensaje: {mensaje}, rowsAffected: {rows}]");
            return (success, mensaje);
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Fin de metodo", ex);
            return (false, $"Error al eliminar la cuenta: {ex.Message}");
        }
    }

    public async Task<string?> GetNombreBancoActivo(string LogTransaccionId, int lBancoId)
    {
        const string nombreMetodo = "GetNombreBancoActivo()";
        const string query = @"
            SELECT snombre FROM administracionbanco
            WHERE lbanco_id = @LBancoId AND estado = 1
            LIMIT 1;";

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Inicio de metodo [lBancoId: {lBancoId}]");

        using var connection = _context.CreateConnection();
        var nombre = await connection.QueryFirstOrDefaultAsync<string?>(query, new { LBancoId = lBancoId });

        _log.Info(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, $"Fin de metodo [banco: {nombre ?? "no encontrado"}]");
        return nombre;
    }

    private static Task<int> ContarCuentasActivas(IDbConnection connection, string lUsuarioIdSO, int lCuentaIdExcluir)
    {
        const string query = @"
            SELECT COUNT(*) FROM sionofficecuenta
            WHERE lusuarioidso = @LUsuarioIdSO AND estado = 1 AND lcuenta_id <> @LCuentaIdExcluir;";
        return connection.ExecuteScalarAsync<int>(query, new { LUsuarioIdSO = lUsuarioIdSO, LCuentaIdExcluir = lCuentaIdExcluir });
    }

    // Bloqueo con nombre de MySQL por usuario: evita que dos altas simultáneas del mismo usuario
    // creen dos cuentas activas. Se usa hash porque lusuarioidso puede superar el largo permitido del nombre.
    private static string NombreLock(string lUsuarioIdSO) =>
        "sionofficecuenta_" + Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(lUsuarioIdSO)));

    private const int SegundosEsperaLock = 5;

    private static async Task<bool> ObtenerLock(IDbConnection connection, string nombreLock) =>
        await connection.ExecuteScalarAsync<int?>("SELECT GET_LOCK(@Nombre, @Segundos);",
            new { Nombre = nombreLock, Segundos = SegundosEsperaLock }) == 1;

    private static Task LiberarLock(IDbConnection connection, string nombreLock) =>
        connection.ExecuteAsync("SELECT RELEASE_LOCK(@Nombre);", new { Nombre = nombreLock });
}
