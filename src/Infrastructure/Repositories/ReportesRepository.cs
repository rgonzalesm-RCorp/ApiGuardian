using Dapper;
using ApiGuardian.Domain.Entities;
using ApiGuardian.Application.Interfaces;
using ApiGuardian.Infrastructure.Persistence;
using Newtonsoft.Json;
using ApiGuardian.Models;

namespace ApiGuardian.Infrastructure.Repositories;

public class ReportesRepository : IReportesRepository
{
    private readonly DapperContext _context;
    private readonly DapperContextSqlServer _sqlContext;
    private readonly ILogService _log;
    private string NOMBREARCHIVO = "ReportesRepository.CS";

    #region "SQL_SCRIPTS_REPORTE_COMISIONES"
    private const string QUERY_VENTA_PERSONAL = @"
        SELECT 
            c.*,
            CASE 
                WHEN b.t = c.CuotaInicial THEN b.Cuotas
                WHEN d.m = c.CuotaInicial1 THEN d.Inicial
                WHEN (c.lCiclo_id >= 56 AND c.Comision <> 0 AND c.Porcentaje <> 0) THEN 'CUOTA INICIAL'
                WHEN (ty.m >= 1 OR d.m <= 12) THEN ty.Inicial
                ELSE ''
            END AS Tipo
        FROM (
            SELECT 
                cr.dtFecha AS Fecha,
                CONCAT(RTRIM(cr.sNroVenta), ' - ', vt.sNombreCompleto, ' (', vt.sCodigo, ')') AS NumeroVenta,
                vp.dPrecioLote CuotaInicial,
                vp.dPorcentajeComision Porcentaje,
                vp.dComision Comision,
                cr.dcuota_inicial AS CuotaInicial1,
                cr.lcontrato_id,
                vp.lCiclo_id,
                cp.lcomplejo_id AS lComplejoid,
                vp.lSemana_id,
                vp.lContacto_id
            FROM AdministracionVentaPersonal vp
            JOIN AdministracionCiclo cl ON vp.lCiclo_id = cl.lCiclo_id
            JOIN AdministracionContacto ct ON vp.lContacto_id = ct.lContacto_id
            JOIN AdministracionContrato cr ON vp.lContrato_id = cr.lContrato_id
            JOIN AdministracionContacto vt ON cr.lContacto_id = vt.lContacto_id
            JOIN AdministracionComplejo cp ON cr.lComplejo_id = cp.lComplejo_id
            LEFT JOIN AdministracionSemanaCiclo sc ON vp.lSemana_id = sc.lSemana_id AND vp.lCiclo_id = sc.lCiclo_id
            LEFT JOIN AdministracionNivel an  ON ct.lNivel_id = an.lNivel_id

            WHERE 
                vp.lCiclo_id = @lCicloId
                AND vp.lContacto_id = @lContactoId
                AND (
                    (vp.lciclo_id >= 55 AND 
                        vp.lcontacto_id <> ( SELECT lcontacto_id FROM administracioncontacto WHERE scedulaidentidad = '4823437')
                    )
                    OR
                    (vp.lciclo_id < 55 AND 
                        vp.lcontacto_id IN ( SELECT lcontacto_id FROM administracioncontacto WHERE lcontacto_id > 3 )
                    )
                )
        ) AS c

        /* Cuotas pagadas */
        LEFT JOIN (
            SELECT CONCAT('CUOTA # ', a.nro_cuotas) AS Cuotas, a.Monto_Pagar AS t, vp.lContacto_id, vp.lContrato_id
            FROM tbl_promocion_pagados a
            JOIN administracionventapersonal vp ON a.lcontrato_id = vp.lcontrato_id AND a.lciclo_id = vp.lciclo_id
            WHERE vp.lciclo_id >= 56 AND vp.lCiclo_id = @lCicloId AND vp.lContacto_id = @lContactoId
        ) AS b ON b.lContacto_id = c.lContacto_id AND b.lContrato_id = c.lContrato_id

        /* Cuota inicial por promo */
        LEFT JOIN (
            SELECT 'Cuota Inicial' AS Inicial, vp.dpreciolote AS m, vp.lContacto_id, vp.lContrato_id
            FROM administracionganadorespromo4semana a
            JOIN administracionventapersonal vp  ON a.lcontrato_id = vp.lcontrato_id AND a.lciclo_id = vp.lciclo_id
            WHERE vp.lciclo_id >= 56 AND vp.dcomision <> 0 AND vp.lCiclo_id = @lCicloId AND vp.lContacto_id = @lContactoId
        ) AS d ON d.lContacto_id = c.lContacto_id AND d.lContrato_id = c.lContrato_id

        /* Cuota residual */
        LEFT JOIN (
            SELECT  'Cuo. Residual' AS Inicial, vp.dpreciolote AS m, vp.lContacto_id, vp.lContrato_id
            FROM administracionventapersonal vp 
            WHERE vp.lCiclo_id = @lCicloId AND vp.lContacto_id = @lContactoId
            GROUP BY vp.lcontrato_id, vp.lciclo_id
        ) AS ty ON ty.lContacto_id = c.lContacto_id AND ty.lContrato_id = c.lContrato_id

    ";
    private const string QUERY_VENTA_GRUPO = @"
        SELECT 
            c.*,
            ATC.abr Tipo,
            CASE
                WHEN c.lciclo_id >= 80 
                    THEN 'CUOTA INICIAL'
                ELSE ''
            END AS BasadoEn

        FROM (
            SELECT 
                
                CONCAT(rtrim(ct.sNombreCompleto), ' (', ct.sCodigo, ')') AS Asesor,
                vg.lGeneracion Generacion,
                vg.dVentaPersonal VentaPersonal,
                vg.dPorcentajeComision PorcentajeComision,
                vg.dComision Comision,
                vg.lciclo_id,
                vg.lContacto_id,
                vg.lContrato_id,
                cr.ltipocontrato_id
            FROM AdministracionVentaGrupo vg
            JOIN AdministracionContacto ct ON vg.lAsesor_id = ct.lContacto_id
            JOIN AdministracionContrato cr ON cr.lContrato_id = vg.lContrato_id
            WHERE vg.lciclo_id =  @lCicloId AND vg.lcontacto_id = @lContactoId
        ) AS c
        INNER JOIN administraciontipocontrato ATC ON ATC.ltipocontrato_id = C.ltipocontrato_id

        ORDER BY c.Generacion;

    ";
    private const string QUERY_BONO_RESIDUAL = @"
        SELECT 
            ltipobono Tipo,
            lporcentajemora1g PocentajeGeneracion,
            1 Bxl,
            ltotalterrenossinmora Terrenos,
            dtotalbono Total
        FROM administracionbonoresidual ABR
        WHERE ABR.lcontacto_id = @lContactoId AND lciclo_id = @lCicloId
    ";
    private const string QUERY_BONO_PAR = @"
        SELECT
            bono Bono,
            persona_que_vendieron CantPar,
            cantidad_venta CantidadVenta
        FROM bonopar
        WHERE l_contacto_ganador_id = @lContactoId
            AND lciclo_id = @lCicloId
    ";
    private const string QUERY_ENCABEZADO = @"
        SELECT 
            (SELECT CONCAT(RTRIM(snombrecompleto), ' (', SCodigo, ')') 
                FROM administracioncontacto 
                WHERE lcontacto_id = @lContactoId) NombreCompleto,
            UPPER(SNombre) Ciclo,
            dtfechainicio Inicio,
            dtfechafin Fin,
            PERIOD_DIFF(
                DATE_FORMAT(CURDATE(), '%Y%m'),
                DATE_FORMAT( (SELECT MIN(crr.dtfecha) FROM administracioncontrato crr WHERE crr.lasesor_id = @lContactoId), '%Y%m')
            ) AS MesActividad
        FROM administracionciclo 
        WHERE lciclo_id = @lCicloId
    ";
    private const string QUERY_BONO_CARRERA = @"
        SELECT
            nivel.snombre AS NivelCiclo,
            COALESCE(reporte.puntosacumulados, 0) AS CantidadVentas,
            COALESCE(reporte.Monto, 0) AS Monto
        FROM reportesmontesion reporte
        INNER JOIN administracionnivel nivel ON nivel.lnivel_id = reporte.nivel_ciclo
        WHERE reporte.lciclo_id = @lCicloId
          AND reporte.lcontacto_id = @lContactoId
    ";
    #endregion
    #region "SCRIPT_REPORTE_APLICACIONES"
    private const string QUERY_APLICACIONES = @"
        SELECT 
            vp.lcontacto_id LContactoId
            , vp.scodigo SCodigo
            , vp.scedulaidentidad SCedulaIdentidad
            , vp.snombrecompleto SNombreCompleto
            , vp.comisionVP ComisionVP
            , IFNULL(VG.comisionVG, 0) ComisionVG
            , IFNULL(BR.comisionBR, 0) ComisionBR
            , IFNULL(BP.comisionBP, 0) ComisionBP
            , IFNULL(RT.retencion, 0) Retencion
            , IFNULL(RT.porcentajeRetecion, 0) PorcentajeRetencion
            , IFNULL(DS.descuento, 0)Descuento
        FROM (
            SELECT sum(dcomision)comisionVP, a.lcontacto_id, b.snombrecompleto, b.scodigo, b.scedulaidentidad  FROM administracionventapersonal a
            inner JOIN administracioncontacto b on a.lcontacto_id = b.lcontacto_id
            WHERE a.lciclo_id = @lCicloId group by a.lcontacto_id
        ) VP
        LEFT JOIN (
            SELECT  sum(dcomision)comisionVG, lcontacto_id FROM administracionventagrupo WHERE lciclo_id = @lCicloId GROUP BY lcontacto_id
        ) VG ON VP.lcontacto_id = VG.lcontacto_id
        LEFT JOIN (
            SELECT  SUM(dtotalbono) comisionBR, lcontacto_id FROM administracionbonoresidual WHERE lciclo_id = @lCicloId GROUP BY lcontacto_id 
        ) BR ON VP.lcontacto_id = BR.lcontacto_id
        LEFT JOIN (
            SELECT  SUM(bono) comisionBP, l_contacto_ganador_id lcontacto_id FROM bonopar  WHERE lciclo_id = @lCicloId group by l_contacto_ganador_id
        ) BP ON VP.lcontacto_id = BP.lcontacto_id
        LEFT JOIN(
            SELECT IFNULL(SUM(montoretencion),0) retencion,IFNULL(MAX(porcentajeret),0) porcentajeRetecion ,  lcontacto_id FROM tbl_retencionempresa WHERE lciclo_id = @lCicloId GROUP BY lcontacto_id
        ) RT ON VP.lcontacto_id = RT.lcontacto_id
        LEFT JOIN (
            SELECT IFNULL(SUM(dtotal),0) descuento, lcontacto_id FROM administraciondescuentociclo WHERE lciclo_id = @lCicloId GROUP BY lcontacto_id
        ) DS ON VP.lcontacto_id = DS.lcontacto_id
        WHERE CASE WHEN @lContactoId <= 0 THEN vp.lcontacto_id > 0 ELSE vp.lcontacto_id = @lContactoId END 
        
        ORDER BY vp.snombrecompleto
        
    ";
    #endregion
    #region "SCRITP_DESCUENTO_EMPRESA"
    private const string QUERY_DESCUENTO_EMPRESA = @"SELECT
                    UPPER(concat(ciclo.snombre, '(', DATE_FORMAT( ciclo.dtFechaInicio, '%d/%m/%Y' ), ' - ',    DATE_FORMAT( ciclo.dtFechaFin, '%d/%m/%Y' ),    ')' )) as Ciclo
                    , contacto.snombrecompleto as Asesor
                    , UPPER(complejo.snombre) as Complejo
                    , detDesc.smanzano as Mz
                    , detDesc.slote as Lote
                    , detDesc.suv as Uv
                    , UPPER(tipoDesc.snombre) as Tipo
                    , detDesc.dmonto as Monto
                    , detDesc.sobservacion as Observacion
                    , complejo.lcomplejo_id
                    , UPPER(empresa.snombre) as Empresa
                    , empresa.lempresa_id
                FROM
                    administraciondescuentociclo cicloDesc
                    INNER JOIN administraciondescuentociclodetalle detDesc USING ( ldescuentociclo_id )
                    inner join administracionciclo ciclo using(lciclo_id)
                    inner join administracionsemanaciclo semana on semana.lciclo_id = ciclo.lciclo_id
                    inner join administraciondescuentociclotipo tipoDesc on tipoDesc.ldescuentociclotipo_id = detDesc.ldescuentociclotipo_id
                    inner join administracioncomplejo complejo on complejo.lcomplejo_id = detDesc.lcomplejo_id
                    inner join administracioncontacto contacto on contacto.lcontacto_id = cicloDesc.lcontacto_id
                    inner join tbl_empresacomplejo empresaComp on complejo.lcomplejo_id = empresaComp.lcomplejo_id
                    inner join administracionempresa empresa on empresa.lempresa_id = empresaComp.lempresa_id
                WHERE
                    cicloDesc.lciclo_id = @lCicloId
                    
                    and
                        case
                            when cicloDesc.lciclo_id >= 55 then
                                cicloDesc.lcontacto_id != (select lcontacto_id from administracioncontacto where scedulaidentidad = '4823437')
                            else
                                cicloDesc.lcontacto_id in
                                    (select lcontacto_id from administraciondescuentociclo where lciclo_id = cicloDesc.lciclo_id)
                        end
                    AND CASE WHEN @Empresaid > 0 THEN  empresa.lempresa_id ELSE @Empresaid END = @Empresaid
                order by contacto.snombrecompleto";
    #endregion
    #region "SCRIPT_FACTURACION"
    private const string QUERY_FACTURACION = @"SELECT
                                                    dat.*,
                                                    ROUND((dat.TotalComisionVtaGrupoResidual * 7), 2) AS TotalComisionVtaGrupoResidualBs,
                                                    ROUND((dat.TotalComisionVtaPersonal * 7), 2) AS TotalComisionVtaPersonalBs,
                                                    empresa.snombre AS RazonSocial,
                                                    empresa.snit AS Nit,
                                                    UPPER(ciclo.snombre) AS NombreCiclo,
                                                    DATE(ciclo.dtfechainicio) AS FechaInicio,
                                                    DATE(ciclo.dtfechafin) AS FechaFin
                                                FROM
                                                (
                                                    SELECT
                                                        dat.lcontacto_id LContactoId,
                                                        contacto.scodigo SCodigo,
                                                        contacto.scedulaidentidad SCedulaIdentidad,
                                                        contacto.snombrecompleto SNombreCompleto,
                                                        UPPER(P.snombre) Pais,
                                                        UPPER(contacto.sciudad) Ciudad,
                                                        dat.lempresa_id LEmpresaId,
                                                        dat.empresa Empresa,
                                                        SUM(dat.comision_vta_grupo_residual) AS TotalComisionVtaGrupoResidual,
                                                        SUM(dat.comision_vta_personal) AS TotalComisionVtaPersonal,
                                                        dat.lciclo_id LCicloId
                                                    FROM
                                                    (
                                                        SELECT 
                                                            vtaGrupo.lcontacto_id,
                                                            contrato.lcomplejo_id,
                                                            em.lempresa_id AS lempresa_id,
                                                            em.snombre AS empresa,
                                                            vtaGrupo.dcomision AS comision_vta_grupo_residual,
                                                            0 AS comision_vta_personal,
                                                            vtaGrupo.lciclo_id
                                                        FROM administracionventagrupo vtaGrupo
                                                            INNER JOIN administracioncontrato contrato USING (lcontrato_id)
                                                            INNER JOIN (SELECT DISTINCT empresa_id, complejo_id FROM EMPRESA_COMPLEJO) ac on ac.complejo_id = contrato.lcomplejo_id
                                                            INNER JOIN administracionempresa em ON em.lempresa_id = ac.empresa_id 
                                                        WHERE vtaGrupo.lciclo_id = @LCicloId
                                                        AND vtaGrupo.lcontacto_id > 1
                                                        AND vtaGrupo.lcontacto_id = @LContactoId

                                                        UNION ALL

                                                        SELECT
                                                            residual.lcontacto_id,
                                                            residual.lcomplejo_id,
                                                            em.lempresa_id AS lempresa_id,
                                                            em.snombre AS empresa,
                                                            residual.dmonto AS comision_vta_grupo_residual,
                                                            0 AS comision_vta_personal,
                                                            residual.lciclo_id
                                                        FROM administracionredempresacomplejo residual
                                                            INNER JOIN (SELECT DISTINCT empresa_id, complejo_id FROM EMPRESA_COMPLEJO) complejo on complejo.complejo_id = residual.lcomplejo_id
                                                            INNER JOIN administracionempresa em ON em.lempresa_id = complejo.empresa_id
                                                        WHERE residual.lciclo_id = @LCicloId
                                                        AND residual.lcontacto_id = @LContactoId

                                                        UNION ALL

                                                        SELECT
                                                            vtaPersonal.lcontacto_id,
                                                            contrato.lcomplejo_id,
                                                            em.lempresa_id AS lempresa_id,
                                                            em.snombre AS empresa,
                                                            0 AS comision_vta_grupo_residual,
                                                            vtaPersonal.dcomision AS comision_vta_personal,
                                                            vtaPersonal.lciclo_id
                                                        FROM administracionventapersonal vtaPersonal
                                                            INNER JOIN administracioncontrato contrato USING (lcontrato_id)
                                                            INNER JOIN (SELECT DISTINCT empresa_id, complejo_id FROM EMPRESA_COMPLEJO) ec on ec.complejo_id = contrato.lcomplejo_id
                                                            INNER JOIN administracionempresa em ON em.lempresa_id = ec.empresa_id
                                                        WHERE vtaPersonal.lciclo_id = @LCicloId
                                                        AND vtaPersonal.lcontacto_id = @LContactoId

                                                        UNION ALL

                                                        SELECT
                                                            bonopar.l_contacto_ganador_id AS lcontacto_id,
                                                            contrato.lcomplejo_id,
                                                            em.empresa_id AS lempresa_id,
                                                            em.empresa_nombre AS empresa,
                                                            SUM(IFNULL(bonopar.bono / NULLIF(bonopar.cantidad_venta, 0), 0)) AS comision_vta_grupo_residual,
                                                            0 AS comision_vta_personal,
                                                            bonopar.lciclo_id
                                                        FROM bonopar
                                                            INNER JOIN bonopardetalle detalle ON detalle.bonopar_id = bonopar.id
                                                            INNER JOIN administracioncontrato contrato ON contrato.lcontrato_id = detalle.l_contrato_id
                                                            INNER JOIN complejosempresa em ON em.lcomplejo_id = contrato.lcomplejo_id
                                                        WHERE bonopar.lciclo_id = @LCicloId
                                                        AND bonopar.l_contacto_ganador_id = @LContactoId
                                                        GROUP BY bonopar.l_contacto_ganador_id, contrato.lcomplejo_id, em.empresa_id, em.empresa_nombre, bonopar.lciclo_id

                                                        

                                                    ) dat
                                                        INNER JOIN administracioncontacto contacto 
                                                            ON dat.lcontacto_id = contacto.lcontacto_id
                                                        LEFT JOIN basepais P ON P.lpais_id = contacto.lpais_id
                                                    GROUP BY dat.lcontacto_id, dat.lempresa_id
                                                ) dat
                                                LEFT OUTER JOIN (
                                                    SELECT lcontacto_id
                                                    FROM administracionventapersonal
                                                    WHERE lciclo_id = @LCicloId
                                                    GROUP BY lcontacto_id
                                                ) datVtaPersonal ON dat.LContactoId = datVtaPersonal.lcontacto_id
                                                INNER JOIN administracionempresa empresa ON empresa.lempresa_id = dat.LEmpresaId
                                                INNER JOIN administracionciclo ciclo ON ciclo.lciclo_id = dat.LCicloId
                                                WHERE datVtaPersonal.lcontacto_id IS NOT NULL
                                                AND (
                                                        CASE 
                                                            WHEN ciclo.lciclo_id >= 55 THEN
                                                                dat.LContactoId != (
                                                                    SELECT lcontacto_id 
                                                                    FROM administracioncontacto 
                                                                    WHERE scedulaidentidad = '4823437'
                                                                )
                                                            ELSE
                                                                dat.LContactoId IN (
                                                                    SELECT lcontacto_id 
                                                                    FROM administracioncontacto 
                                                                    WHERE lcontacto_id > 3
                                                                )
                                                        END
                                                    )
                                                AND dat.LContactoId = @LContactoId;
                                                ";
    #endregion
    #region  "SCRIPT_PRORRATEO"
    private const string QUERY_PRORRATEO = @"SELECT
    ACT.lcodigobanco AS LCodigoBanco,
    ACT.lcuentabanco AS LCuentaBanco,
    ACT.snombrecompleto AS SNombreCompleto,
    ACT.scedulaidentidad AS SCedulaIdentidad,
    CE.snombre AS SEmpresa,
    TC.Importe,
    IFNULL(R.Retencion, 0) AS Retencion,
    TC.Importe - IFNULL(R.Retencion, 0) AS Liquido,
    IFNULL(TC.Descuento, 0) AS Descuento,
    IFNULL(P.dmonto, 0) AS Prorrateo,
    CE.lempresa_id AS EmpresaId,
    P.lprorrateo_id AS LProrrateoId,
    ACT.lcontacto_id AS LContactoId,
    ACI.snombre AS Ciclo
FROM
(
    SELECT
        X.lcontacto_id,
        X.empresa_id,
        SUM(X.ComisionPersonal) AS ComisionPersonal,
        SUM(X.ComisionGrupo) AS ComisionGrupo,
        SUM(X.ComisionResidual) AS ComisionResidual,
        SUM(X.ComisionBonoPar) AS ComisionBonoPar,
        SUM(X.Descuento) AS Descuento,
        SUM(X.ComisionPersonal + X.ComisionGrupo + X.ComisionResidual + X.ComisionBonoPar) AS Importe
    FROM
    (
        SELECT
            AVP.lcontacto_id,
            EC.empresa_id,
            SUM(AVP.dcomision) AS ComisionPersonal,
            0 AS ComisionGrupo,
            0 AS ComisionResidual,
            0 AS ComisionBonoPar,
            0 AS Descuento
        FROM administracionventapersonal AVP
        INNER JOIN administracioncontrato AC ON AC.lcontrato_id = AVP.lcontrato_id
        INNER JOIN empresa_complejo EC ON EC.complejo_id = AC.lcomplejo_id
        WHERE AVP.lciclo_id = @LCicloId AND AVP.lcontacto_id > 3
        GROUP BY AVP.lcontacto_id, EC.empresa_id
        UNION ALL
        SELECT
            AVG.lcontacto_id,
            EC.empresa_id,
            0 AS ComisionPersonal,
            SUM(AVG.dcomision) AS ComisionGrupo,
            0 AS ComisionResidual,
            0 AS ComisionBonoPar,
            0
        FROM administracionventagrupo AVG
        INNER JOIN administracioncontrato AC ON AC.lcontrato_id = AVG.lcontrato_id
        INNER JOIN empresa_complejo EC ON EC.complejo_id = AC.lcomplejo_id
        WHERE AVG.lciclo_id = @LCicloId AND AVG.lcontacto_id > 3
        GROUP BY AVG.lcontacto_id, EC.empresa_id
        UNION ALL
        SELECT
            ABR.lcontacto_id,
            EC.empresa_id,
            0 AS ComisionPersonal,
            0 AS ComisionGrupo,
            SUM(ABR.dmonto) AS ComisionResidual,
            0 AS ComisionBonoPar,
            0
        FROM administracionredempresacomplejo ABR
        INNER JOIN empresa_complejo EC ON EC.complejo_id = ABR.lcomplejo_id
        WHERE ABR.lciclo_id = @LCicloId AND ABR.lcontacto_id > 3
        GROUP BY ABR.lcontacto_id, EC.empresa_id
        UNION ALL
        SELECT
            BP.l_contacto_ganador_id AS lcontacto_id,
            EC.empresa_id,
            0 AS ComisionPersonal,
            0 AS ComisionGrupo,
            0 AS ComisionResidual,
            SUM(IFNULL(BP.bono / NULLIF(BP.cantidad_venta, 0), 0)) AS ComisionBonoPar,
            0
        FROM bonopar BP
        INNER JOIN bonopardetalle BPD ON BPD.bonopar_id = BP.id
        INNER JOIN administracioncontrato AC ON AC.lcontrato_id = BPD.l_contrato_id
        INNER JOIN empresa_complejo EC ON EC.complejo_id = AC.lcomplejo_id
        WHERE BP.lciclo_id = @LCicloId AND BP.l_contacto_ganador_id > 3
        GROUP BY BP.l_contacto_ganador_id, EC.empresa_id

        union all
        SELECT AD.lcontacto_id, EC.empresa_id, 0, 0, 0, 0, SUM(ADE.dmonto) AS Descuento
        FROM administraciondescuentociclo AD
        INNER JOIN administraciondescuentociclodetalle ADE ON ADE.ldescuentociclo_id = AD.ldescuentociclo_id
        INNER JOIN empresa_complejo EC ON EC.complejo_id = ADE.lcomplejo_id
        WHERE AD.lciclo_id = @LCicloId AND AD.lcontacto_id > 3
        GROUP BY AD.lcontacto_id, EC.empresa_id
    ) X 
    GROUP BY X.lcontacto_id, X.empresa_id
    HAVING SUM( X.ComisionPersonal + X.ComisionGrupo + X.ComisionResidual + X.ComisionBonoPar + X.Descuento ) > 0

) TC

INNER JOIN administracioncontacto ACT ON ACT.lcontacto_id = TC.lcontacto_id
INNER JOIN administracionempresa CE ON CE.lempresa_id = TC.empresa_id
INNER JOIN administracionciclo ACI ON ACI.lciclo_id = @LCicloId
LEFT JOIN
(
    SELECT
        RE.lcontacto_id,
        RE.idempresa AS empresa_id,
        SUM(RE.montoretencion) AS Retencion
    FROM tbl_retencionempresa RE
    WHERE RE.lciclo_id = @LCicloId AND RE.lcontacto_id > 3 AND RE.lcontacto_id <> 6474
    GROUP BY RE.lcontacto_id, RE.idempresa
) R ON R.lcontacto_id = TC.lcontacto_id AND R.empresa_id = TC.empresa_id

LEFT JOIN
(
    SELECT
        ACPR.lcontacto_id,
        CASE
            WHEN ACPR.lempresa_id_temp = 20 THEN 21
            WHEN ACPR.lempresa_id_temp = 13 THEN 14
            ELSE ACPR.lempresa_id_temp
        END AS empresa_id,
        MAX(ACPR.lprorrateo_id) AS lprorrateo_id,
        SUM(ACPR.dmonto) AS dmonto
    FROM administracioncomisionprorrateo ACPR
    WHERE ACPR.lciclo_id = @LCicloId
    GROUP BY ACPR.lcontacto_id,
        CASE
            WHEN ACPR.lempresa_id_temp = 20 THEN 21
            WHEN ACPR.lempresa_id_temp = 13 THEN 14
            ELSE ACPR.lempresa_id_temp
        END

) P ON P.lcontacto_id = TC.lcontacto_id AND P.empresa_id = TC.empresa_id
ORDER BY ACT.snombrecompleto, CE.snombre;";
    /*private const string QUERY_PRORRATEO = @"select * from (
                                                select 
                                                    ACT.lcodigobanco LCodigoBanco
                                                    , ACT.lcuentabanco LCuentaBanco
                                                    , ACT.snombrecompleto SNombreCompleto
                                                    , ACT.scedulaidentidad SCedulaIdentidad
                                                    , CE.snombre SEmpresa
                                                    , IFNULL(VtaPersonal.ComisionPersonal, 0) + IFNULL(VtaGrupo.ComisionGrupo, 0) + IFNULL(BonoResidual.ComisionResidual, 0) + IFNULL(BonoPar.ComisionBonoPar, 0) Importe
                                                    , IFNULL(Retencion.Retencion, 0) Retencion
                                                    , IFNULL(VtaPersonal.ComisionPersonal, 0) + IFNULL(VtaGrupo.ComisionGrupo, 0)+IFNULL(BonoResidual.ComisionResidual, 0) + IFNULL(BonoPar.ComisionBonoPar, 0)  - IFNULL(Retencion.Retencion, 0) Liquido
                                                    , IFNULL(Descuento.Descuento, 0) Descuento
                                                    , ACPR.dmonto Prorrateo
                                                    , CE.lempresa_id  EmpresaId
                                                    , ACPR.lprorrateo_id LProrrateoId
                                                    , ACT.lcontacto_id LContactoId
                                                    , ACI.snombre Ciclo
                                                from administracioncomisionprorrateo ACPR
                                                inner join administracionempresa CE on CE.lempresa_id = CASE 
                                                                                                            WHEN ACPR.lempresa_id_temp = 20 THEN 21
                                                                                                            WHEN ACPR.lempresa_id_temp = 13 THEN 14
                                                                                                            ELSE ACPR.lempresa_id_temp  
                                                                                                        end
                                                inner join administracioncontacto ACT on ACT.lcontacto_id =  ACPR.lcontacto_id 
                                                INNER JOIN administracionciclo ACI ON ACI.lciclo_id = ACPR.lciclo_id
                                                LEFT JOIN (
                                                    select SUM(AVP.dcomision) ComisionPersonal, AVP.lcontacto_id, CE.empresa_id  from administracionventapersonal AVP 
                                                    inner join administracioncontrato AC on AC.lcontrato_id = AVP.lcontrato_id
                                                    inner join (
                                                        SELECT distinct EC.complejo_id lcomplejo_id, EC.empresa_id FROM administracionempresa E
                                                        INNER JOIN empresa_complejo EC ON EC.empresa_id = E.lempresa_id
                                                    ) CE on CE.lcomplejo_id = AC.lcomplejo_id 
                                                    where AVP.lciclo_id = @LCicloId and AVP.lcontacto_Id > 3  
                                                    GROUP BY AVP.lcontacto_id, CE.empresa_id
                                                )VtaPersonal on VtaPersonal.empresa_id = CE.lempresa_id and VtaPersonal.lcontacto_id = ACPR.lcontacto_id 
                                                left join (
                                                    select sum(AVG.dcomision) ComisionGrupo, AVG.lcontacto_id, CE.empresa_id  from administracionventagrupo AVG
                                                    inner join administracioncontrato AC on AC.lcontrato_id = AVG.lcontrato_id
                                                    inner join (
                                                        SELECT distinct EC.complejo_id lcomplejo_id, EC.empresa_id FROM administracionempresa E
                                                        INNER JOIN empresa_complejo EC ON EC.empresa_id = E.lempresa_id
                                                    ) CE on CE.lcomplejo_id = AC.lcomplejo_id
                                                    where AVG.lciclo_id = @LCicloId and AVG.lcontacto_Id > 3  
                                                    GROUP BY AVG.lcontacto_id, CE.empresa_id 
                                                )VtaGrupo on VtaGrupo.empresa_id = CE.lempresa_id and VtaGrupo.lcontacto_id = ACPR.lcontacto_id 
                                                left join (
                                                    select SUM(ABR.dmonto)ComisionResidual, ABR.lcontacto_id, CE.empresa_id from administracionredempresacomplejo ABR
                                                    inner join (
                                                        SELECT distinct EC.complejo_id lcomplejo_id, EC.empresa_id FROM administracionempresa E
                                                        INNER JOIN empresa_complejo EC ON EC.empresa_id = E.lempresa_id
                                                    ) CE on CE.lcomplejo_id = ABR.lcomplejo_id
                                                    where ABR.lciclo_id = @LCicloId and ABR.lcontacto_Id > 3  
                                                    GROUP BY ABR.lcontacto_id, CE.empresa_id 
                                                )BonoResidual on BonoResidual.empresa_id = CE.lempresa_id and BonoResidual.lcontacto_id = ACPR.lcontacto_id 
                                                left join (
                                                    SELECT SUM(ADE.dmonto)Descuento, AD.lcontacto_id, CE.empresa_id   FROM administraciondescuentociclo AD 
                                                    inner join administraciondescuentociclodetalle ADE on ADE.ldescuentociclo_id = AD.ldescuentociclo_id
                                                    inner join (
                                                        SELECT distinct EC.complejo_id lcomplejo_id, EC.empresa_id FROM administracionempresa E
                                                        INNER JOIN empresa_complejo EC ON EC.empresa_id = E.lempresa_id
                                                    ) CE on CE.lcomplejo_id = ADE.lcomplejo_id
                                                    WHERE AD.lciclo_id = @LCicloId and AD.lcontacto_Id > 3  
                                                    GROUP BY AD.lcontacto_id, CE.empresa_id 
                                                ) Descuento on Descuento.empresa_id = CE.lempresa_id and Descuento.lcontacto_id = ACPR.lcontacto_id
                                                left join (
                                                    SELECT SUM(IFNULL(BP.bono / NULLIF(BP.cantidad_venta, 0), 0)) ComisionBonoPar, BP.l_contacto_ganador_id lcontacto_id, CE.empresa_id  FROM bonopar BP 
                                                    inner join bonopardetalle BPD on BPD.bonopar_id = BP.id
                                                    inner join administracioncontrato AC on AC.lcontrato_id = BPD.l_contrato_id
                                                    inner join (
                                                        SELECT distinct EC.complejo_id lcomplejo_id, EC.empresa_id FROM administracionempresa E
                                                        INNER JOIN empresa_complejo EC ON EC.empresa_id = E.lempresa_id
                                                    ) CE on CE.lcomplejo_id = AC.lcomplejo_id
                                                    WHERE BP.lciclo_id = @LCicloId and BP.l_contacto_ganador_id > 3  
                                                    group by BP.l_contacto_ganador_id, CE.empresa_id 
                                                )BonoPar on BonoPar.empresa_id = CE.lempresa_id and BonoPar.lcontacto_id = ACPR.lcontacto_id
                                                left join (
                                                    select SUM(montoretencion) Retencion, RE.lcontacto_id, CE.lempresa_id empresa_id from tbl_retencionempresa RE
                                                    inner join administracionempresa CE on CE.lempresa_id = RE.idempresa 
                                                    WHERE RE.lciclo_id = @LCicloId and RE.lcontacto_Id > 3 and RE.lcontacto_Id != 6474
                                                    group by RE.lcontacto_id, CE.lempresa_id 
                                                )Retencion on Retencion.empresa_id = CE.lempresa_id and Retencion.lcontacto_id = ACPR.lcontacto_id
                                                where ACPR.lciclo_id = @LCicloId
                                                ) dat where  dat.Prorrateo > 0 ";
    
    */
    #endregion
    #region "SCRIPT_COMISION_SERVICIO"
    const string QUERY_COMISION_SERVICIO = @"SELECT 
                                                scodigo SCodigo
                                                , snombrecompleto SNombreCompleto
                                                , sum(comisionpersonal) Comision
                                                , sum(servicio) Servicio
                                                , CASE
                                                    WHEN MAX(Factura.lcontacto_id) IS NULL THEN 16
                                                    ELSE 0
                                                  END PorcentajeRetencion
                                                , CASE
                                                    WHEN MAX(Factura.lcontacto_id) IS NULL THEN ROUND(SUM(comisionpersonal + servicio) * 0.16, 2)
                                                    ELSE 0
                                                  END MontoRetencion
                                                , empresa_id EmpresaId
                                                , AE.snombre Empresa
                                                , AE.snit SNit
                                                , UPPER(ACI.snombre) Ciclo
                                                , ACI.dtfechainicio FechaInicio
                                                , ACI.dtfechafin FechaFin
                                            FROM (
                                                select 
                                                ACT.scodigo
                                                , ACT.snombrecompleto
                                                , SUM(AVP.dcomision) ComisionPersonal
                                                , 0 Servicio
                                                , 0 MontoRetencion
                                                , 0 PorcentajeRetencion
                                                , CE.empresa_id
                                                , ACT.lcontacto_id
                                                , AVP.lciclo_id
                                                from administracionventapersonal AVP 
                                                inner join administracioncontrato AC on AC.lcontrato_id = AVP.lcontrato_id
                                                inner join administracioncontacto ACT on ACT.lcontacto_id = AVP.lcontacto_Id  AND ACT.cbaja = 0 and ACT.lcontacto_id != 6474
                                                inner join (
                                                    SELECT distinct EC.complejo_id lcomplejo_id, EC.empresa_id FROM administracionempresa E
                                                    INNER JOIN empresa_complejo EC ON EC.empresa_id = E.lempresa_id
                                                ) CE on CE.lcomplejo_id = AC.lcomplejo_id and CASE WHEN @Empresaid > 0 THEN CE.empresa_id ELSE @Empresaid END = @Empresaid
                                                where AVP.lciclo_id = @LCicloId and AVP.lcontacto_Id > 3  
                                                GROUP BY AVP.lcontacto_id, CE.empresa_id

                                                union all

                                                select  
                                                ACT.scodigo
                                                , ACT.snombrecompleto
                                                , 0 ComisionPersonal
                                                , sum(AVG.dcomision) Servicio
                                                , 0
                                                , 0
                                                , CE.empresa_id
                                                , ACT.lcontacto_id
                                                , AVG.lciclo_id
                                                from administracionventagrupo AVG
                                                inner join administracioncontrato AC on AC.lcontrato_id = AVG.lcontrato_id
                                                inner join administracioncontacto ACT on ACT.lcontacto_id = AVG.lcontacto_Id  AND ACT.cbaja = 0 and ACT.lcontacto_id != 6474
                                                inner join (
                                                    SELECT distinct EC.complejo_id lcomplejo_id, EC.empresa_id FROM administracionempresa E
                                                    INNER JOIN empresa_complejo EC ON EC.empresa_id = E.lempresa_id
                                                ) CE on CE.lcomplejo_id = AC.lcomplejo_id and CASE WHEN @Empresaid > 0 THEN CE.empresa_id ELSE @Empresaid END = @Empresaid
                                                where AVG.lciclo_id = @LCicloId and AVG.lcontacto_id > 3  
                                                GROUP BY AVG.lcontacto_id, CE.empresa_id 

                                                union all

                                                select
                                                ACT.scodigo
                                                , ACT.snombrecompleto
                                                , 0 ComisionPersonal
                                                , sum(ABR.dmonto) Servicio
                                                , 0
                                                , 0
                                                , CE.empresa_id
                                                , ACT.lcontacto_id
                                                , ABR.lciclo_id
                                                from administracionredempresacomplejo ABR
                                                inner join administracioncontacto ACT on ACT.lcontacto_id = ABR.lcontacto_Id AND ACT.cbaja = 0 and ACT.lcontacto_id != 6474
                                                inner join (
                                                    SELECT distinct EC.complejo_id lcomplejo_id, EC.empresa_id FROM administracionempresa E
                                                    INNER JOIN empresa_complejo EC ON EC.empresa_id = E.lempresa_id
                                                ) CE on CE.lcomplejo_id = ABR.lcomplejo_id and CASE WHEN @Empresaid > 0 THEN CE.empresa_id ELSE @Empresaid END = @Empresaid
                                                where ABR.lciclo_id = @LCicloId and ABR.lcontacto_id > 3
                                                GROUP BY ABR.lcontacto_id, CE.empresa_id 

                                                union all

                                                SELECT 
                                                ACT.scodigo
                                                , ACT.snombrecompleto
                                                , 0 ComisionPersonal
                                                , SUM(IFNULL(BP.bono / NULLIF(BP.cantidad_venta, 0), 0)) Servicio
                                                , 0
                                                , 0
                                                , CE.empresa_id
                                                , ACT.lcontacto_id
                                                , BP.lciclo_id
                                                FROM bonopar BP 
                                                inner join administracioncontacto ACT on ACT.lcontacto_id = BP.l_contacto_ganador_id  AND ACT.cbaja = 0 and ACT.lcontacto_id != 6474
                                                inner join bonopardetalle BPD on BPD.bonopar_id = BP.id
                                                inner join administracioncontrato AC on AC.lcontrato_id = BPD.l_contrato_id
                                                inner join (
                                                    SELECT distinct EC.complejo_id lcomplejo_id, EC.empresa_id FROM administracionempresa E
                                                    INNER JOIN empresa_complejo EC ON EC.empresa_id = E.lempresa_id
                                                ) CE on CE.lcomplejo_id = AC.lcomplejo_id
                                                WHERE BP.lciclo_id = @LCicloId and BP.l_contacto_ganador_id > 3 and CASE WHEN @Empresaid > 0 THEN CE.empresa_id ELSE @Empresaid END = @Empresaid
                                                group by BP.l_contacto_ganador_id, CE.empresa_id 
                                                union all
                                                SELECT 
                                                ACT.scodigo
                                                , ACT.snombrecompleto
                                                , 0 ComisionPersonal
                                                , 0 Servicio
                                                , sum(RET.montoretencion) 
                                                , RET.porcentajeret
                                                , CE.lempresa_id
                                                , ACT.lcontacto_id
                                                , RET.lciclo_id
                                                FROM tbl_retencionempresa RET
                                                inner join administracioncontacto ACT on ACT.lcontacto_id = RET.lcontacto_id  AND ACT.cbaja = 0 and ACT.lcontacto_id != 6474
                                                inner join administracionempresa CE on CE.lempresa_id = RET.idempresa and CASE WHEN @Empresaid > 0 THEN CE.lempresa_id ELSE @Empresaid END = @Empresaid
                                                WHERE RET.lciclo_id = @LCicloId and RET.lcontacto_id > 3 and CE.lempresa_id = @EmpresaId
                                                group by RET.lcontacto_id, CE.lempresa_id 
                                            ) DAT
                                            inner join administracionempresa AE on AE.lempresa_id = DAT.empresa_id 
                                            inner join administracionciclo ACI on ACI.lciclo_id = DAT.lciclo_id
                                            LEFT JOIN (
                                                SELECT DISTINCT lciclo_id, lcontacto_id
                                                FROM administracionciclopresentafactura
                                            ) Factura
                                                ON Factura.lciclo_id = DAT.lciclo_id
                                               AND Factura.lcontacto_id = DAT.lcontacto_id
                                            where CASE WHEN @Empresaid > 0 THEN empresa_id ELSE @Empresaid END = @Empresaid
                                            group by scodigo 
                                            , snombrecompleto 
                                            , empresa_id 
                                            , AE.snombre 
 
                                            ";
    #endregion 

    // Fuente única de importes para Comisión/Servicio y Aplicaciones.
    const string QUERY_COMISION_SERVICIO_RETENCION = @"SELECT
        contacto.scodigo SCodigo,
        contacto.snombrecompleto SNombreCompleto,
        SUM(COALESCE(retencion.vpers, 0)) Comision,
        SUM(COALESCE(retencion.vgrupo, 0) + COALESCE(retencion.residual, 0)) Servicio,
        MAX(COALESCE(retencion.porcentajeret, 0)) PorcentajeRetencion,
        SUM(COALESCE(retencion.montoretencion, 0)) MontoRetencion,
        empresa.snombre Empresa,
        empresa.snit SNit,
        UPPER(ciclo.snombre) Ciclo,
        ciclo.dtfechainicio FechaInicio,
        ciclo.dtfechafin FechaFin
    FROM tbl_retencionempresa retencion
    INNER JOIN administracioncontacto contacto ON contacto.lcontacto_id = retencion.lcontacto_id
    INNER JOIN administracionempresa empresa ON empresa.lempresa_id = retencion.idempresa
    INNER JOIN administracionciclo ciclo ON ciclo.lciclo_id = retencion.lciclo_id
    WHERE retencion.lciclo_id = @LCicloId
      AND retencion.lcontacto_id > 3
      AND retencion.lcontacto_id <> 6474
      AND contacto.cbaja = 0
      AND CASE WHEN @EmpresaId > 0 THEN retencion.idempresa ELSE @EmpresaId END = @EmpresaId
    GROUP BY
        contacto.scodigo,
        contacto.snombrecompleto,
        empresa.lempresa_id,
        empresa.snombre,
        empresa.snit,
        ciclo.snombre,
        ciclo.dtfechainicio,
        ciclo.dtfechafin;";
    #region "SCRIPT_PAGAR_COMISION"
    private const string QUERY_PAGAR_COMISION = @"
                                            SELECT
                                                CASE 
                                                    WHEN ACT.ctienecuenta = 1 THEN 'CTA BANCO $US'
                                                    WHEN ACT.ctienecuenta = 2 THEN 'CTA BANCO BS'
                                                    WHEN ACT.ctienecuenta = 3 THEN 'SION PAY'
                                                    WHEN ACT.ctienecuenta = 4 THEN 'PAGO TERCEROS'
                                                    ELSE ''
                                                END TipoCuenta
                                                , ACT.scodigo CodigoCliente
                                                , ACT.lcuentabanco CuentaBanco
                                                , ACT.sciudad Ciudad
                                                , ACT.snombrecompleto NombreCompleto
                                                , COMISION.lcontacto_id LContactoId, SUM(COMISION.Personal)Personal, SUM(COMISION.BonoPar) BonoPar, SUM(COMISION.Residual) Residual
                                                , SUM(COMISION.Grupo) Grupo, SUM(COMISION.Descuento) Descuento, SUM(COMISION.Retencion) Retencion
                                                , (SELECT UPPER(ACL.snombre) FROM administracionciclo ACL WHERE ACL.Lciclo_id = @LCicloId LIMIT 1) Ciclo
                                                , ACT.scedulaidentidad CedulaIdentidad
                                                , ACT.lcontacto_id LContactold
                                                -- Sin banco (Sion Pay, terceros, sin cuenta): las 3 columnas van vacias.
                                                , CASE WHEN AB.lbanco_id IS NULL THEN NULL
                                                       WHEN AB.lbanco_id = ABP.lbanco_id THEN 1 ELSE 3 END FormaPago
                                                , CASE WHEN AB.lbanco_id IS NULL THEN NULL
                                                       WHEN AB.lbanco_id = ABP.lbanco_id THEN 0 ELSE 1 END MonedaDestino
                                                , AB.scodigo EntidadDestino
                                            FROM (
                                                SELECT AVP.lcontacto_id, SUM(AVP.dcomision) Personal, 0 BonoPar, 0 Residual, 0 Grupo, 0 Descuento, 0 Retencion
                                                FROM administracionventapersonal AVP
                                                WHERE AVP.lciclo_id = @LCicloId AND AVP.lcontacto_id > 3 AND AVP.lcontacto_id != 6474
                                                GROUP BY AVP.lcontacto_id
                                                UNION ALL
                                                SELECT BP.l_contacto_ganador_id, 0 Personal, SUM(BP.bono) BonoPar, 0 Residual, 0 Grupo, 0 Descuento, 0 Retencion
                                                FROM bonopar BP
                                                WHERE BP.Lciclo_id = @LCicloId AND BP.l_contacto_ganador_id > 3 AND BP.l_contacto_ganador_id != 6474
                                                GROUP BY BP.l_contacto_ganador_id
                                                UNION ALL
                                                SELECT ABR.lcontacto_id , 0 Personal, 0 BonoPar, dtotalbono Residual, 0 Grupo, 0 Descuento, 0 Retencion
                                                FROM administracionbonoresidual ABR
                                                WHERE lciclo_id = @LCicloId AND ABR.lcontacto_id > 3 AND ABR.lcontacto_id != 6474
                                                GROUP BY ABR.lcontacto_id 
                                                UNION ALL
                                                SELECT AVG.lcontacto_id, 0 Personal, 0 BonoPar, 0 Residual, SUM(AVG.dcomision) Grupo, 0 Descuento, 0 Retencion
                                                FROM AdministracionVentaGrupo AVG
                                                WHERE AVG.lciclo_id = @LCicloId AND AVG.lcontacto_id > 3 AND AVG.lcontacto_id != 6474
                                                GROUP BY AVG.lcontacto_id
                                                UNION ALL
                                                SELECT ADC.lcontacto_id, 0 Personal, 0 BonoPar, 0 Residual, 0 Grupo, SUM(DTOTAL) Descuento, 0 Retencion
                                                FROM administraciondescuentociclo ADC
                                                WHERE ADC.lciclo_id = @LCicloId AND ADC.lcontacto_id > 3 AND ADC.lcontacto_id != 6474
                                                GROUP BY ADC.lcontacto_id
                                                UNION ALL
                                                SELECT RET.lcontacto_id, 0 Personal, 0 BonoPar, 0 Residual, 0 Grupo, 0 Descuento, SUM(RET.MONTORETENCION) Retencion
                                                FROM tbl_retencionempresa RET
                                                WHERE RET.lciclo_id = @LCicloId AND RET.lcontacto_id > 3 AND RET.lcontacto_id != 6474
                                                GROUP BY RET.lcontacto_id
                                            ) COMISION 
                                            INNER JOIN administracioncontacto ACT ON ACT.lcontacto_id = COMISION.lcontacto_id
                                            LEFT JOIN administracionbanco AB ON AB.lbanco_id = ACT.lbanco_id
                                            LEFT JOIN administracionbanco ABP ON ABP.bpagoempresa = 1 AND ABP.estado = 1
                                            WHERE ACT.cbaja = 0
                                            GROUP BY COMISION.lcontacto_id";
    #endregion
    #region "SCRIPT_PLAN_CARRERA"
    private const string QUERY_PLAN_CARRERA = @"SELECT 
                                                    a.id_nro Nro,
                                                    vp.snombre Ciclo,
                                                    CASE 
                                                        WHEN ac.ctienecuenta = 1 THEN 'CUENTA DE BANCO $US'
                                                        WHEN ac.ctienecuenta = 2 THEN 'CUENTA DE BANCO BS'
                                                        WHEN ac.ctienecuenta = 3 THEN 'SION PAY'
                                                        WHEN ac.ctienecuenta = 4 THEN 'PAGOS A TERCEROS'
                                                        ELSE 0 
                                                    END Tipo,
                                                    COALESCE(ac.lcuentabanco,0) Cuenta,
                                                    COALESCE(ac.lcodigobanco,0) CodigoBanco,
                                                    ac.snombrecompleto Nombre,
                                                    ac.scedulaidentidad Carnet,
                                                    ac.sciudad Ciudad,
                                                    CASE WHEN vp.lciclo_id>=105 THEN a.Produccion ELSE a.lpuntosmesrango END PuntosR,
                                                    a.Monto Monto,
                                                    c.snombre NivelAlcanzadoCiclo,
                                                    e.snombre NivelConsolidado, 
                                                    a.niveles_escalados Escalados,

                                                    ac.scodigo Codigo,
                                                    ac.lpais_id,d.sNombre Pais,
                                                    CASE WHEN vp.lciclo_id>=105 THEN a.Monto ELSE a.puntosacumulados END PuntosAc,
                                                    a.nivel_ciclo,
                                                    vp.lciclo_id sciclo, 
                                                    a.subieron_nivel SubieronNivel,
                                                    a.Produccion Produccion,
                                                    a.Produccion ProduccionRed,
                                                    a.puntosacumulados ProduccionValida
                                                FROM reportesmontesion a
                                                INNER JOIN  administracioncontacto ac ON a.lcontacto_id=ac.lcontacto_id 
                                                INNER JOIN administracionnivel c ON a.nivel_ciclo =c.lnivel_id
                                                INNER JOIN basepais d ON d.lPais_id=ac.lpais_id 
                                                INNER JOIN administracionnivel e ON e.lnivel_id=a.nivel_consolidado_mes
                                                INNER JOIN  administracionciclo vp ON a.lciclo_id=vp.lciclo_id 
                                                WHERE vp.lCiclo_id = @LCicloId ORDER BY a.id_nro";
    #endregion
    #region "SCRIPT_ASCENSO_RANGO"
    private const string QUERY_ASCENSO_RANGO = @"select 
                                                    a.nroascensos Nro
                                                    , ab.snombre Mes
                                                    , b.snombrecompleto Nombre 
                                                    , b.scedulaidentidad CI
                                                    , b.stelefonomovil Telefono
                                                    , b.sciudad Ciudad
                                                    , d.sNombre Pais 
                                                    , a.lpuntosmesrango PuntosAlcanzado
                                                    , a.Produccion ProduccionRed
                                                    , a.puntosacumulados ProduccionValida
                                                    , CONCAT(nivelAlcanzado.lnivel_id, ': ', UPPER(nivelAlcanzado.snombre)) NivelAlcanzado
                                                    , (
                                                        SELECT GROUP_CONCAT(UPPER(nivelAscendido.snombre) ORDER BY nivelAscendido.lnivel_id SEPARATOR ' / ')
                                                        FROM administracionnivel nivelAscendido
                                                        WHERE nivelAscendido.lnivel_id BETWEEN GREATEST(1, a.nivel_ciclo - a.niveles_escalados + 1) AND a.nivel_ciclo
                                                    ) RangosTotalesAscendidos
                                                    , CASE
                                                        WHEN a.niveles_escalados = 1 THEN 'CERTIFICADO Y PIN DE RANGO'
                                                        WHEN a.niveles_escalados > 1 THEN 'CERTIFICADOS Y PINES DE RANGOS'
                                                        ELSE ''
                                                    END Adicional
                                                    , CASE 
                                                        WHEN a.niveles_escalados=1 THEN c.monto_incentivo
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=3) THEN (160.00+470.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=4) THEN (470.00+470.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=5) THEN (470.00+1570.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=6) THEN (1570.00+3130.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=7) THEN (3130.00+0.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=8) THEN (0.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=9) THEN (25000.00+0.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=10) THEN (0.00+313000.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=11) THEN (313000.00+62500.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=4) THEN (160.00+470.00+470.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=5) THEN (470.00+470.00+1570.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=6) THEN (470.00+1570.00+3130.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=7) THEN (1570.00+3130.00+0.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=8) THEN (3130.00+0.00+25000.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=9) THEN (0.00+25000.00+0.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=10) THEN (25000.00+0.00+313000.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=11) THEN (0.00+313000.00+62500.00)
                                                        WHEN (a.niveles_escalados >=4 AND a.nivel_ciclo=5) THEN (160.00+470.00+470.00+1570.00)
                                                        ELSE 0
                                                    END IncentivoDolares
                                                    , CASE 
                                                        WHEN a.niveles_escalados=1 THEN c.incentivo_especie
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=3) THEN convert( 'pin + pin ' using latin1) 
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=4) THEN convert( 'pin + computadora+pin ' using latin1)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=5) THEN convert( 'computadora+pin + iphone7+pin ' using latin1)
                                                        when (a.niveles_escalados =2 AND a.nivel_ciclo=6) then convert( 'iphone7+pin  + viaje en crucero con acompañante+pin ' using latin1)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=7) THEN convert( 'VIAJE EN CRUCERO CON ACOMPAÑANTE+PIN+VEHICULO+PIN 'using latin1)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=8) THEN convert(  'VEHICULO + PIN ' using latin1)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=9) THEN convert( 'VIAJE A DUBAI+ACOMPAÑANTE+PIN + MERCEDES C180+PIN ' using latin1)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=10) THEN convert( 'MERCEDES C180+PIN + VIAJE A BORA-BORA + 1 ACOMPAÑANTE +ANILLO EMBAJADOR INTERCONTINENTAL+PIN ' using latin1)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=11) THEN convert( '1 ACOMPAÑANTE +ANILLO EMBAJADOR INTERCONTINENTAL+PIN + UN INMUEBLE+PIN ' using latin1)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=4) THEN convert( 'PIN + PIN + COMPUTADORA+PIN ' using latin1)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=5) THEN convert( 'PIN + COMPUTADORA+PIN + IPHONE7+PIN ' using latin1)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=6) THEN convert( 'COMPUTADORA+PIN + IPHONE7+PIN + VIAJE EN CRUCERO CON ACOMPAÑANTE+PIN  ' using latin1)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=7) THEN convert( 'IPHONE7+PIN + VIAJE EN CRUCERO CON ACOMPAÑANTE+PIN + VEHICULO+PIN  ' using latin1)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=8) THEN convert( 'VIAJE EN CRUCERO CON ACOMPAÑANTE+PIN + VEHICULO+PIN + VIAJE A DUBAI+ACOMPAÑANTE+PIN ' using latin1)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=9) THEN convert( ' VEHICULO+PIN + VIAJE A DUBAI+ACOMPAÑANTE+PIN + MERCEDES C180+PIN ' using latin1)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=10) THEN convert( 'VIAJE A DUBAI+ACOMPAÑANTE+PIN + MERCEDES C180+PIN + VIAJE A BORA-BORA + 1 ACOMPAÑANTE + ANILLO EMBAJADOR INTERCONTINENTAL+PIN ' using latin1)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=11) THEN convert( 'MERCEDES C180+PIN + VIAJE A BORA-BORA + 1 ACOMPAÑANTE + ANILLO EMBAJADOR INTERCONTINENTAL+PIN + UN INMUEBLE +PIN ' using latin1)
                                                        WHEN (a.niveles_escalados >=4 AND a.nivel_ciclo=5) THEN convert( 'PIN + PIN + COMPUTADORA+PIN + IPHONE7+PIN ' using latin1)
                                                        ELSE 0
                                                    END Incentivo
                                                    , CASE 
                                                        WHEN a.niveles_escalados=1 THEN c.valor_especie
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=3) THEN (0.00+0.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=4) THEN (0.00+500.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=5) THEN (500.00+750.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=6) THEN (750.00+3600.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=7) THEN (3600.00+18750.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=8) THEN (18750.00+4200.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=9) THEN (4200.00+700000.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=10) THEN (700000.00+128000.00)
                                                        WHEN (a.niveles_escalados =2 AND a.nivel_ciclo=11) THEN (128000.00+625000.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=4) THEN (0.00+0.00+500.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=5) THEN (0.00+500.00+750.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=6) THEN (500.00+750.00+3600.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=7) THEN (750.00+3600.00+18750.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=8) THEN (3600.00+18750.00+4200.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=9) THEN (18750.00+4200.00+700000.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=10) THEN (4200.00+700000.00+128000.00)
                                                        WHEN (a.niveles_escalados =3 AND a.nivel_ciclo=11) THEN (700000.00+128000.00+625000.00)
                                                        WHEN (a.niveles_escalados >=4 AND a.nivel_ciclo=5) THEN (0.00+0.00+500.00+750.00)
                                                        ELSE 0
                                                    END  ValorEspecie
                                                    , b.scodigo Codigo 
                                                    , b.lpais_id PaisId
                                                    , a.puntosacumulados PuntosAcumulados
                                                    , e.snombre NivelConsolidado
                                                    , a.niveles_escalados NivelesEscalados
                                                    , a.nivel_ciclo NivelCicloId
                                                    , CASE WHEN a.Observacion='NO ASCENDIO O NO LLEGO' THEN '' ELSE A.OBSERVACION END Observ
                                                FROM reportesmontesion a
                                                INNER JOIN  administracioncontacto b ON a.lcontacto_id=b.lcontacto_id 
                                                INNER JOIN administracionciclo ab ON ab.lciclo_id=a.lciclo_id 
                                                INNER JOIN nuevospremiosmontesion c ON a.nivel_ciclo =c.lpremiosmonte_id 
                                                INNER JOIN administracionnivel nivelAlcanzado ON nivelAlcanzado.lnivel_id = a.nivel_ciclo
                                                INNER JOIN basepais d ON d.lPais_id=b.lpais_id 
                                                INNER JOIN administracionnivel e ON e.lnivel_id=a.nivel_consolidado_mes
                                                WHERE a.subieron_nivel=1
                                                  AND ab.lCiclo_id = @LCicloId
                                                  AND a.nivel_ciclo > a.nivel_consolidado_mes
                                                ORDER BY a.nroascensos";
    #endregion
    public ReportesRepository(DapperContext context, DapperContextSqlServer sqlContext, ILogService log)
    {
        _context = context;
        _sqlContext = sqlContext;
        _log = log;
    }
    public async Task<(ReporteComisionesDto Data, bool Success, string Mensaje)> GetReporteComision(string LogTransaccionId, int lCicloId, int lContactoId)
    {
        string NombreMetodo = "GetReporteComision()";

        ReporteComisionesDto DataResponse = new ReporteComisionesDto();
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script venta personal: {QUERY_VENTA_PERSONAL}]");
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script venta grupo: {QUERY_VENTA_GRUPO}]");
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script bono residual: {QUERY_BONO_RESIDUAL}]");
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script bono par: {QUERY_BONO_PAR}]");
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script encabezado: {QUERY_ENCABEZADO}]");
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script bon carrera: {QUERY_BONO_CARRERA}]");

        try
        {
            using var connection = _context.CreateConnection();

            DataResponse.VentasPersonales = await connection.QueryAsync<VentaItem>(QUERY_VENTA_PERSONAL, new { lCicloId, lContactoId });
            DataResponse.VentasGrupo = await connection.QueryAsync<VentaGrupoItem>(QUERY_VENTA_GRUPO, new { lCicloId, lContactoId });
            DataResponse.BonoRedisual = await connection.QueryAsync<BonoRedisualItem>(QUERY_BONO_RESIDUAL, new { lCicloId, lContactoId });
            DataResponse.BonoPar = await connection.QueryAsync<BonoParItem>(QUERY_BONO_PAR, new { lCicloId, lContactoId });
            DataResponse.Encabezado = await connection.QuerySingleOrDefaultAsync<Encabezado>(QUERY_ENCABEZADO, new { lCicloId, lContactoId });
            DataResponse.BonoCarrera = await connection.QueryAsync<BonoCarrera>(QUERY_BONO_CARRERA, new { lCicloId, lContactoId });



            return (DataResponse, true, "Okey");
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, "Fin de metodo", ex);
            return (new ReporteComisionesDto(), false, $"Error al obtener el reporte de comisiones: {ex.Message}");
        }
    }
    public async Task<(RptAplicaciones Data, bool Success, string Mensaje)> GetReporteAplicacines(string LogTransaccionId, int lCicloId, int lContactoId)
    {
        const string NombreMetodo = "GetReporteAplicacines()";
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script aplicaciones: {QUERY_APLICACIONES}]");
        RptAplicaciones DataResponse = new RptAplicaciones();
        try
        {
            using var connection = _context.CreateConnection();

            DataResponse.Aplicaciones = await connection.QueryAsync<AplicacionesItem>(
                QUERY_APLICACIONES,
                new { lCicloId, lContactoId }
            );

            return (DataResponse, true, "listado de aplicaciones obtenidas correctamente.");
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, "Fin de metodo", ex);
            return (new RptAplicaciones(), false, $"Error al obtener aplicaciones del ciclo: {ex.Message}");
        }

    }
    public async Task<(IEnumerable<RptDescuentoEmpresa> Data, bool Success, string Mensaje)> GetReporteDecuentoEmpresa(string LogTransaccionId, int lCicloId, int Empresaid)
    {
        const string NombreMetodo = "GetReporteDecuentoEmpresa()";
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script descuento empresa: {QUERY_DESCUENTO_EMPRESA}]");
        try
        {
            using var connection = _context.CreateConnection();

            var Descuentos = await connection.QueryAsync<RptDescuentoEmpresa>(
                QUERY_DESCUENTO_EMPRESA,
                new { lCicloId, Empresaid }
            );

            return (Descuentos, true, "listado de descuento obtenidas correctamente.");
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<RptDescuentoEmpresa>(), false, $"Error al obtener descuento por empresa del ciclo: {ex.Message}");
        }

    }
    public async Task<(IEnumerable<RptFacturacion> Data, bool Success, string Mensaje)> GetReporteFacturacion(string LogTransaccionId, int LCicloId, int LContactoId)
    {
        const string NombreMetodo = "GetReporteDecuentoEmpresa()";
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script facturacion: {QUERY_FACTURACION}]");
        try
        {
            using var connection = _context.CreateConnection();

            var Facturacion = await connection.QueryAsync<RptFacturacion>(
                QUERY_FACTURACION,
                new { LCicloId, LContactoId }
            );

            return (Facturacion, true, "listado de facturacion obtenidos correctamente.");
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<RptFacturacion>(), false, $"Error al obtener la facturacion: {ex.Message}");
        }
    }
    public async Task<(IEnumerable<RptProrrateo> Data, bool Success, string Mensaje)> GetReporteProrrateo(string LogTransaccionId, int LCicloId)
    {
        const string NombreMetodo = "GetReporteProrrateo()";
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script prorrateo: {QUERY_PRORRATEO}]");
        try
        {
            using var connection = _context.CreateConnection();

            var Prorrateo = await connection.QueryAsync<RptProrrateo>(
                QUERY_PRORRATEO,
                new { LCicloId }
            );

            return (Prorrateo, true, "listado de prorrateo obtenidos correctamente.");
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<RptProrrateo>(), false, $"Error al obtener la prorrateo: {ex.Message}");
        }
    }
    public async Task<(IEnumerable<RptComisionServicio> Data, bool Success, string Mensaje)> GetReporteComisionServicio(string LogTransaccionId, int LCicloId, int EmpresaId)
    {
        const string NombreMetodo = "GetReporteComisionServicio()";
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, "Inicio de reporte Comisión/Servicio desde tbl_retencionempresa.");
        try
        {
            using var connection = _context.CreateConnection();

            var Prorrateo = await connection.QueryAsync<RptComisionServicio>(
                QUERY_COMISION_SERVICIO_RETENCION,
                new { LCicloId, EmpresaId }
            );

            return (Prorrateo, true, "listado de comision servicio obtenidos correctamente.");
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<RptComisionServicio>(), false, $"Error al obtener la comision servicio: {ex.Message}");
        }
    }
    public async Task<(IEnumerable<RptPagarComision> Data, bool Success, string Mensaje)> GetReportePagarComision(string LogTransaccionId, int LCicloId)
    {
        const string NombreMetodo = "GetReportePagarComision()";
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script pagar comision: {QUERY_PAGAR_COMISION}]");
        try
        {
            using var connection = _context.CreateConnection();

            var pagarComision = await connection.QueryAsync<RptPagarComision>(
                QUERY_PAGAR_COMISION,
                new { LCicloId }
            );

            return (pagarComision, true, "listado de pagar comision obtenidos correctamente.");
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<RptPagarComision>(), false, $"Error al obtener la pagar de comision: {ex.Message}");
        }
    }

    public async Task<(IEnumerable<DescuentoAplicacionesProrrateo> Data, bool Success, string Mensaje)> GetDescuentosAplicacionesProrrateo(string LogTransaccionId, int lCicloId)
    {
        const string nombreMetodo = "GetDescuentosAplicacionesProrrateo()";
        const string sql = """
            SELECT
                encabezado.lcontacto_id ContactoId,
                SUM(COALESCE(detalle.dmonto, 0)) Monto
            FROM administraciondescuentociclo encabezado
            INNER JOIN administraciondescuentociclodetalle detalle
                ON detalle.ldescuentociclo_id = encabezado.ldescuentociclo_id
            WHERE encabezado.lciclo_id = @LCicloId
              AND encabezado.lcontacto_id > 3
              AND encabezado.lcontacto_id <> 6474
            GROUP BY encabezado.lcontacto_id;
            """;
        try
        {
            using var connection = _context.CreateConnection();
            var descuentos = await connection.QueryAsync<DescuentoAplicacionesProrrateo>(sql, new { LCicloId = lCicloId });
            return (descuentos, true, "Descuentos obtenidos correctamente.");
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, nombreMetodo, "Error al obtener descuentos del ciclo.", ex);
            return (Enumerable.Empty<DescuentoAplicacionesProrrateo>(), false, ex.Message);
        }
    }
    public async Task<(IEnumerable<ItemPlanCarrera> Data, bool Success, string Mensaje)> GetReportePlanCarrera(string LogTransaccionId, int LCicloId)
    {
        const string NombreMetodo = "GetReportePlanCarrera()";
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script plan carrera: {QUERY_PLAN_CARRERA}]");
        try
        {
            using var connection = _context.CreateConnection();

            var planCarrera = await connection.QueryAsync<ItemPlanCarrera>(
                QUERY_PLAN_CARRERA,
                new { LCicloId }
            );

            return (planCarrera, true, "listado de plan de carrera obtenidos correctamente.");
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<ItemPlanCarrera>(), false, $"Error al obtener de el listado del plan de carrera: {ex.Message}");
        }
    }
    public async Task<(IEnumerable<ItemAscensoRango> Data, bool Success, string Mensaje)> GetReporteAscensoRango(string LogTransaccionId, int LCicloId)
    {
        const string NombreMetodo = "GetReporteAscensoRango()";
        _log.Info(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, $"Inicio de metodo [script ascenso rango: {QUERY_ASCENSO_RANGO}]");
        try
        {
            using var connection = _context.CreateConnection();

            var ascesoRango = (await connection.QueryAsync<ItemAscensoRango>(
                QUERY_ASCENSO_RANGO,
                new { LCicloId }
            )).ToList();

            for (var indice = 0; indice < ascesoRango.Count; indice++)
                ascesoRango[indice].Nro = indice + 1;

            return (ascesoRango, true, "listado de plan de carrera obtenidos correctamente.");
        }
        catch (Exception ex)
        {
            _log.Error(LogTransaccionId, NOMBREARCHIVO, NombreMetodo, "Fin de metodo", ex);
            return (Enumerable.Empty<ItemAscensoRango>(), false, $"Error al obtener de el listado de ascenso de rango: {ex.Message}");
        }
    }
}
