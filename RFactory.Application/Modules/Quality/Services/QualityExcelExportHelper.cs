using System;
using System.Collections.Generic;
using System.IO;
using ClosedXML.Excel;

namespace RFactory.Application.Modules.Quality.Services;

/// <summary>
/// Shared ClosedXML helper for building consistently styled multi-sheet Excel workbooks
/// across Quality Control exports.
/// </summary>
public static class QualityExcelExportHelper
{
    public const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static void AddTableSheet<T>(
        XLWorkbook workbook,
        string sheetName,
        IReadOnlyList<(string Header, Func<T, object?> ValueSelector, XLAlignmentHorizontalValues? Align)> columns,
        IEnumerable<T> rows)
    {
        var safeName = sheetName.Length > 31 ? sheetName[..31] : sheetName;
        var ws = workbook.Worksheets.Add(safeName);

        for (var c = 0; c < columns.Count; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = columns[c].Header;
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F766E");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Alignment.WrapText = true;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
        }
        ws.Row(1).Height = 26;
        ws.SheetView.FreezeRows(1);

        var rowIndex = 2;
        foreach (var item in rows)
        {
            for (var c = 0; c < columns.Count; c++)
            {
                var cell = ws.Cell(rowIndex, c + 1);
                var val = columns[c].ValueSelector(item);
                SetCellValue(cell, val);

                if (columns[c].Align.HasValue)
                {
                    cell.Style.Alignment.Horizontal = columns[c].Align!.Value;
                }
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#E2E8F0");
            }
            if (rowIndex % 2 == 1)
            {
                ws.Range(rowIndex, 1, rowIndex, columns.Count).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
            }
            rowIndex++;
        }

        if (rowIndex > 2)
        {
            ws.Range(1, 1, rowIndex - 1, columns.Count).SetAutoFilter();
        }

        ws.Columns().AdjustToContents(1, Math.Max(rowIndex - 1, 1), 10, 48);
    }

    public static void SetCellValue(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                cell.Value = Blank.Value;
                break;
            case DateTime dt:
                cell.Value = dt;
                cell.Style.DateFormat.Format = dt.TimeOfDay == TimeSpan.Zero ? "dd/MM/yyyy" : "dd/MM/yyyy HH:mm";
                break;
            case decimal dec:
                cell.Value = dec;
                cell.Style.NumberFormat.Format = "#,##0.####";
                break;
            case double dbl:
                cell.Value = dbl;
                cell.Style.NumberFormat.Format = "#,##0.####";
                break;
            case int i:
                cell.Value = i;
                break;
            case long l:
                cell.Value = l;
                break;
            case ulong ul:
                cell.Value = (double)ul;
                break;
            case bool b:
                cell.Value = b ? "Có" : "Không";
                break;
            default:
                cell.Value = value.ToString();
                break;
        }
    }

    public static byte[] ToBytes(XLWorkbook workbook)
    {
        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }
}
