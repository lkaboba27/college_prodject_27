using ClosedXML.Excel;
using Microsoft.Win32;

namespace SubHub.Desktop.Services;

public static class ExcelExport
{
    public static void Save<T>(string sheet, List<T> rows, Dictionary<string, Func<T, object?>> columns)
    {
        var dlg = new SaveFileDialog { Filter = "Excel|*.xlsx", FileName = $"{sheet}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx" };
        if (dlg.ShowDialog() != true) return;
        WriteWorkbook(dlg.FileName, sheet, rows, columns);
        System.Windows.MessageBox.Show($"Сохранено: {dlg.FileName}", "Экспорт", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
    }

    public static void WriteWorkbook<T>(string path, string sheet, IReadOnlyList<T> rows, Dictionary<string, Func<T, object?>> columns)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet(sheet);
        int c = 1;
        foreach (var h in columns.Keys) { ws.Cell(1, c).Value = h; ws.Cell(1, c).Style.Font.Bold = true; c++; }
        for (int r = 0; r < rows.Count; r++)
        {
            c = 1;
            foreach (var f in columns.Values) { ws.Cell(r + 2, c).Value = XLCellValue.FromObject(f(rows[r])); c++; }
        }
        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(1);
        wb.SaveAs(path);
    }
}
