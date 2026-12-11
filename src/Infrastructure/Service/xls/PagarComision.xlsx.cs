
using ClosedXML.Excel;

public class PagarComisionxls
{
    // Columnas al final: Forma Pago, Moneda Destino, Entidad Destino, Fecha Solicitud.
    private const int ColumnasDatosPago = 4;
 

    public async Task<(bool success, string base64)> GetPagarComisionXls(
    List<RptPagarComision> listado, List<RptProrrateo> prorrateo, List<EmpresaHeaderPagarComision> headerEmpresa, List<RedistribucionPagoComision> redistribucionesPorRetencion, string moneda)
    {
        if (listado == null || !listado.Any())
            return (false, string.Empty);

        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Pagar Comisión");

        const int headerRow = 2;
        const int firstDataRow = headerRow + 1;

        // CONFIGURACIÓN DE COLUMNAS
        ConfigurarColumnas(worksheet, headerEmpresa);

        // ENCABEZADOS
        CrearEncabezados(worksheet, headerRow, headerEmpresa, moneda);

        // DETALLE
        int currentRow = firstDataRow;
        var grupos = prorrateo
            .GroupBy(x => new { x.LContactoId, x.EmpresaId })
            .Select(g => new
            {
                g.Key.LContactoId,
                g.Key.EmpresaId,
                Prorrateo = g.Sum(x => x.Prorrateo),
                Retencion = g.Sum(x => x.Retencion)
            })
            .ToList();

        var prorrateoLookup = new Dictionary<(int LContactoId, int EmpresaId), decimal>();

        foreach (var contacto in grupos.GroupBy(x => x.LContactoId))
        {
            var lContactoId = contacto.Key;
            foreach (var item in contacto)
            {
                prorrateoLookup[(item.LContactoId, item.EmpresaId)] = item.Prorrateo;
            }

            foreach (var regla in redistribucionesPorRetencion)
            {
                if (regla.EmpresaOrigenId <= 0 || regla.EmpresaAsumeId <= 0)
                    continue;
                var empresaOrigen = contacto.FirstOrDefault(item => item.EmpresaId == regla.EmpresaOrigenId);
                var retencionOrigen = contacto
                    .Where(item => item.EmpresaId == regla.EmpresaOrigenId)
                    .Sum(item => item.Retencion);
                if (retencionOrigen > 0 && empresaOrigen != null)
                {
                    var montoOrigen = prorrateoLookup.GetValueOrDefault((lContactoId, regla.EmpresaOrigenId));
                    prorrateoLookup[(lContactoId, regla.EmpresaOrigenId)] = 0m;
                    prorrateoLookup[(lContactoId, regla.EmpresaAsumeId)] =
                        prorrateoLookup.GetValueOrDefault((lContactoId, regla.EmpresaAsumeId)) + montoOrigen;
                }
            }
        }




        foreach (var item in listado)
        {
            EscribirFilaDetalle(worksheet, currentRow, item);
            worksheet.Cell(currentRow, 8).Value = item.ComisionDespuesRetencion;
            int rowAux = 9;
            decimal montoTotal = 0;
            foreach (var itemH in headerEmpresa)
            {
                if (prorrateoLookup.TryGetValue((item.LContactold, itemH.EmpresaId), out var monto))
                {
                    montoTotal += monto;
                    worksheet.Cell(currentRow, rowAux).Value = monto;
                }
                else
                {
                    worksheet.Cell(currentRow, rowAux).Value = 0;
                }
                rowAux +=1;
            }
            worksheet.Cell(currentRow, rowAux).Value = item.TotalDescuento;
            rowAux += 1;
            worksheet.Cell(currentRow, rowAux).Value = montoTotal;
            EscribirDatosPago(worksheet, currentRow, rowAux + 1, item);
            currentRow++;
        }

        // TOTALIZADORES
        EscribirTotalizador(worksheet, currentRow, listado, headerEmpresa, prorrateoLookup);

        // BORDES
        AplicarBordes(worksheet, headerRow, currentRow, headerEmpresa);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        return (true, Convert.ToBase64String(stream.ToArray()));
    }
    private static void ConfigurarColumnas(IXLWorksheet ws, List<EmpresaHeaderPagarComision> headerEmpresa)
    {
        ws.Column(2).Width = 18;
        ws.Column(3).Width = 12;
        ws.Column(4).Width = 22;
        ws.Column(5).Width = 20;
        ws.Column(6).Width = 35;
        ws.Column(7).Width = 14;

        ws.Column(8).Width = 16;
        ws.Column(8).Style.NumberFormat.Format = "#,##0.00";
        ws.Column(8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        int rowAux = 9;
        foreach (var item in headerEmpresa)
        {
            ws.Column(rowAux).Width = 16;
            ws.Column(rowAux).Style.NumberFormat.Format = "#,##0.00";
            ws.Column(rowAux).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            rowAux += 1;
        }
        ws.Column(rowAux).Width = 16;
        ws.Column(rowAux).Style.NumberFormat.Format = "#,##0.00";
        ws.Column(rowAux).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        rowAux += 1;
        ws.Column(rowAux).Width = 16;
        ws.Column(rowAux).Style.NumberFormat.Format = "#,##0.00";
        ws.Column(rowAux).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        // Forma Pago, Moneda Destino, Entidad Destino, Fecha Solicitud
        for (int i = 1; i <= ColumnasDatosPago; i++)
        {
            ws.Column(rowAux + i).Width = 16;
            ws.Column(rowAux + i).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
        ws.Column(rowAux + ColumnasDatosPago).Style.NumberFormat.Format = "dd/MM/yyyy";
    }
    private static void CrearEncabezados(IXLWorksheet ws, int row, List<EmpresaHeaderPagarComision> headerEmpresa, string moneda)
    {
        int rowAux = 9;
        ws.Cell(row, 2).Value = "TIPO CTA";
        ws.Cell(row, 3).Value = "COD. CLIENTE";
        ws.Cell(row, 4).Value = "CTA. BANCO";
        ws.Cell(row, 5).Value = "CIUDAD";
        ws.Cell(row, 6).Value = "ASESOR";
        ws.Cell(row, 7).Value = "CI";
        ws.Cell(row, 8).Value = $"COMISIÓN INICIAL {moneda}";
        foreach (var item in headerEmpresa)
        {
            string nombre = item.SEmpresa;
            nombre = nombre.Replace("S.R.L.", "");
            nombre = nombre.Replace("S.R.L", "");
            nombre = nombre.Replace("INMOBILIARIA", "");
            ws.Cell(row, rowAux).Value = nombre;
            rowAux += 1;
        }

        ws.Cell(row, rowAux).Value = $"TOTAL DESCUENTO {moneda}";
        rowAux += 1;
        ws.Cell(row, rowAux).Value = $"TOTAL A PAGAR {moneda}";
        ws.Cell(row, ++rowAux).Value = "FORMA PAGO";
        ws.Cell(row, ++rowAux).Value = "MONEDA DESTINO";
        ws.Cell(row, ++rowAux).Value = "ENTIDAD DESTINO";
        ws.Cell(row, ++rowAux).Value = "FECHA SOLICITUD";

        var range = ws.Range(row, 2, row, rowAux);
        range.Style.Font.Bold = true;
        range.Style.Fill.BackgroundColor = XLColor.LightGray;
        range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
    }
    private static void EscribirFilaDetalle(IXLWorksheet ws, int row, RptPagarComision item)
    {
        ws.Cell(row, 2).Value = item.TipoCuenta;
        ws.Cell(row, 3).Value = item.CodigoCliente;
        ws.Cell(row, 4).Value = item.CuentaBanco;
        ws.Cell(row, 5).Value = item.Ciudad;
        ws.Cell(row, 6).Value = item.NombreCompleto;
        ws.Cell(row, 7).Value = item.CedulaIdentidad;

        /*ws.Cell(row, 8).Value =
            item.Personal +
            item.Grupo +
            item.Residual +
            item.BonoPar -
            item.Descuento -
            item.Retencion;*/
    }
    private static void EscribirDatosPago(IXLWorksheet ws, int row, int col, RptPagarComision item)
    {
        // Contacto sin banco: Forma Pago, Moneda Destino y Entidad Destino quedan vacios.
        if (item.FormaPago.HasValue) ws.Cell(row, col).Value = item.FormaPago.Value;
        if (item.MonedaDestino.HasValue) ws.Cell(row, col + 1).Value = item.MonedaDestino.Value;
        ws.Cell(row, col + 2).Value = item.EntidadDestino ?? string.Empty;
        ws.Cell(row, col + 3).Value = item.FechaSolicitud;
    }
    private static void EscribirTotalizador(
        IXLWorksheet ws,
        int row,
        List<RptPagarComision> listado,
        List<EmpresaHeaderPagarComision> headerEmpresa,
        Dictionary<(int LContactoId, int EmpresaId), decimal> prorrateoLookup)
    {
        decimal totalComisionDespuesRetencion = listado.Sum(x => x.ComisionDespuesRetencion);

        ws.Cell(row, 2).Value = "TOTAL";
        ws.Range(row, 2, row, 7).Merge();
        ws.Cell(row, 2).Style.Font.Bold = true;
        ws.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        ws.Cell(row, 8).Value = totalComisionDespuesRetencion;
        ws.Cell(row, 8).Style.Font.Bold = true;
        ws.Cell(row, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        int rowAux = 9;
        decimal totalGeneral = 0;

        

        foreach(var item in headerEmpresa)
        {
            decimal totalEmpresa = 0;

            foreach (var v in listado)
            {
                if (prorrateoLookup.TryGetValue((v.LContactold, item.EmpresaId), out var monto))
                {
                    totalEmpresa += monto;
                }
            }
            totalGeneral += totalEmpresa;

            ws.Cell(row, rowAux).Value = totalEmpresa;
            ws.Cell(row, rowAux).Style.Font.Bold = true;
            ws.Cell(row, rowAux).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            rowAux +=1;
        }

        ws.Cell(row, rowAux).Value = listado.Sum(item => item.TotalDescuento);
        ws.Cell(row, rowAux).Style.Font.Bold = true;
        ws.Cell(row, rowAux).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        rowAux += 1;

        ws.Cell(row, rowAux).Value = totalGeneral;
        ws.Cell(row, rowAux).Style.Font.Bold = true;
        ws.Cell(row, rowAux).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        var range = ws.Range(row, 2, row, (10 + ColumnasDatosPago + headerEmpresa.Count));
        range.Style.Fill.BackgroundColor = XLColor.LightGray;
        range.Style.Border.TopBorder = XLBorderStyleValues.Thin;
        range.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        range.Style.Border.LeftBorder = XLBorderStyleValues.Thin;
        range.Style.Border.RightBorder = XLBorderStyleValues.Thin;
    }
    private static void AplicarBordes(IXLWorksheet ws, int headerRow, int totalRow, List<EmpresaHeaderPagarComision> headerEmpresa)
    {
        var detailRange = ws.Range(headerRow, 2, totalRow - 1, (10 + ColumnasDatosPago + headerEmpresa.Count));
        detailRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        detailRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
    }

}
