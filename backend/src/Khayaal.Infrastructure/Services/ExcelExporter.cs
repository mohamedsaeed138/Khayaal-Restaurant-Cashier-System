using ClosedXML.Excel;
using Khayaal.Application.Features;

namespace Khayaal.Infrastructure.Services;

public sealed class ExcelExporter : IExcelExporter
{
    public byte[] Export(string sheet, bool rightToLeft, IReadOnlyList<string> headers, IEnumerable<object?[]> rows)
    {
        using var book = new XLWorkbook();
        var ws = book.Worksheets.Add(sheet);
        ws.RightToLeft = rightToLeft;
        for (var c = 0; c < headers.Count; c++) ws.Cell(1, c + 1).Value = headers[c];
        var r = 2;
        foreach (var row in rows)
        {
            // Text is written as text, never as a formula, so a name like "=1+1" stays harmless.
            for (var c = 0; c < row.Length; c++) ws.Cell(r, c + 1).Value = XLCellValue.FromObject(row[c]);
            r++;
        }
        var header = ws.Range(1, 1, 1, headers.Count).Style;
        header.Font.Bold = true;
        header.Font.FontColor = XLColor.White;
        header.Fill.BackgroundColor = XLColor.FromHtml("#C93A50");
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents(1, Math.Min(r, 200), 8, 60);
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }
}
