using ClosedXML.Excel;

public class VentasCnxXls
{
    public (bool Success, string Base64) Generar(
        IReadOnlyCollection<ItemVentaCnx> ventas,
        IReadOnlyCollection<ItemVentaComision> ventasGrd,
        string fechaInicio,
        string fechaFin,
        string moneda
    )
    {
        if (ventas.Count == 0)
            return (false, string.Empty);

        string[] headers =
        {
            "FECHA",
            "DOCID CLIENTE",
            "CLIENTE",
            "DOCID VENDEDOR",
            "VENDEDOR",
            "TIPO",
            "COMPLEJO",
            "LOTE",
            $"PRECIO {moneda}",
            "% INICIAL",
            $"INICIAL {moneda}",
            "REGISTRADO GRD",
        };

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Ventas CNX");

        ws.Cell(1, 1).Value = "VENTAS CNX - PROCESO DE COMISIONES";
        ws.Range(1, 1, 1, headers.Length).Merge();
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        ws.Cell(2, 1).Value = $"Periodo: {fechaInicio} - {fechaFin}   Moneda: {moneda}";
        ws.Range(2, 1, 2, headers.Length).Merge();
        ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        const int headerRow = 4;
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(headerRow, i + 1).Value = headers[i];

        var headerRange = ws.Range(headerRow, 1, headerRow, headers.Length);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Font.FontColor = XLColor.White;
        headerRange.Style.Fill.BackgroundColor = XLColor.DarkBlue;
        headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        var grdPorNroVenta = ventasGrd
            .Where(x => !string.IsNullOrWhiteSpace(x.SNroVenta))
            .GroupBy(x => x.SNroVenta)
            .ToDictionary(g => g.Key, g => g.First());

        var row = headerRow + 1;
        foreach (var v in ventas.OrderBy(x => x.DFecha).ThenBy(x => x.IdVenta))
        {
            var nroVenta = $"{v.IdVenta}-{v.Lote}";
            ws.Cell(row, 1).Value = v.DFecha;
            ws.Cell(row, 2).Value = v.SCedulaIdentidad ?? string.Empty;
            ws.Cell(row, 3).Value = v.SNombreCompleto;
            ws.Cell(row, 4).Value = v.SCedulaIdentidadVendedor ?? string.Empty;
            ws.Cell(row, 5).Value = v.SNombreCompletoVendedor;
            ws.Cell(row, 6).Value = v.NombreTipoComision;
            ws.Cell(row, 7).Value = v.Complejo ?? string.Empty;
            ws.Cell(row, 8).Value = nroVenta;
            ws.Cell(row, 9).Value = v.DPrecio;
            ws.Cell(row, 10).Value = v.PorcentajeCuotaInicial;
            ws.Cell(row, 11).Value = v.SCuotaInicial;
            ws.Cell(row, 12).Value = grdPorNroVenta.ContainsKey(nroVenta) ? "SI" : "NO";
            row++;
        }

        ws.Cell(row, 1).Value = $"TOTALES ({ventas.Count} ventas):";
        ws.Range(row, 1, row, 8).Merge();
        ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        ws.Cell(row, 9).Value = ventas.Sum(x => x.DPrecio);
        ws.Cell(row, 11).Value = ventas.Sum(x => x.SCuotaInicial);
        ws.Range(row, 1, row, headers.Length).Style.Font.Bold = true;

        ws.Range(headerRow + 1, 1, row - 1, 1).Style.DateFormat.Format = "dd/MM/yyyy";
        ws.Range(headerRow + 1, 9, row, 9).Style.NumberFormat.Format = "#,##0.00";
        ws.Range(headerRow + 1, 11, row, 11).Style.NumberFormat.Format = "#,##0.00";
        ws.Range(headerRow + 1, 10, row - 1, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Range(headerRow + 1, 12, row - 1, 12).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        var tabla = ws.Range(headerRow, 1, row, headers.Length);
        tabla.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tabla.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        ws.Range(headerRow, 1, row - 1, headers.Length).SetAutoFilter();
        ws.SheetView.FreezeRows(headerRow);
        ws.Columns(1, headers.Length).AdjustToContents(5, 45);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return (true, Convert.ToBase64String(stream.ToArray()));
    }
}
