using System;
using System.Collections.Generic;
using System.Text;

namespace Vtcong.SheetImporter.Editor
{
    // nội dung một tab trong tool, chuẩn bị để tạo trên Google; mỗi vị trí cột có một SheetColumn, cột trống hoặc # thì không hợp lệ
    public sealed class SheetDraft
    {
        public SheetTab Tab;
        public readonly List<SheetColumn> Columns = new();

        // giữ nguyên mọi ô của tab, đọc kiểu từng cột để lấy định dạng và dropdown enum
        public static SheetDraft FromTab(SheetTab tab)
        {
            var draft = new SheetDraft { Tab = tab };
            var count = 0;
            foreach (var row in tab.Rows) count = Math.Max(count, row.Cells.Count);
            for (int c = 0; c < count; c++)
            {
                var header = tab.Header?.Get(c) ?? string.Empty;
                draft.Columns.Add(SheetColumn.Parse(header, c) ?? new SheetColumn { Header = header, Index = c, Error = "cột ghi chú" });
            }
            return draft;
        }

        // ghi chú gắn vào ô header trên Google Sheet, null với cột trống hoặc cột ghi chú #
        public static string HeaderNote(SheetColumn col)
        {
            var header = col.Header.Trim();
            if (header.Length == 0 || header.StartsWith("#")) return null;
            var sb = new StringBuilder();
            sb.Append("Kiểu: ").Append(col.Valid ? col.Describe.Replace("global::", "") : header.Substring(header.IndexOf(':') + 1));
            if (col.Element != null) sb.Append("\nVí dụ: ").Append(col.Element.Example).Append("  ·  ").Append(col.Element.Note);
            if (col.Container != SheetContainer.None) sb.Append(col.Composite ? "\nNhiều phần tử cách nhau dấu ;" : "\nNhiều phần tử cách nhau dấu , hoặc ;");
            return sb.ToString();
        }

        // ô chỉ chứa một số
        public static bool IsNumber(SheetColumn col) => col.Container == SheetContainer.None && col.Element != null && col.Element.Group == SheetTypeGroup.Number;

        // ô chỉ chứa true/false
        public static bool IsBool(SheetColumn col) => col.Container == SheetContainer.None && col.Element != null && col.Element.Type == typeof(bool);
    }
}
