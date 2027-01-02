using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    // đọc file .xlsx Google xuất ra thành các tab, giá trị ô cùng dạng với Google Sheets API
    public static class XlsxReader
    {
        const string RelationNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        static readonly DateTime Epoch = new(1899, 12, 30);
        static readonly Regex Escaped = new("_x([0-9A-Fa-f]{4})_");

        // Google ghi số từ 10^15 trở lên dạng 1.05553E+15, chỉ còn 6 chữ số có nghĩa
        static readonly Regex Rounded = new(@"^-?\d\.\d{4,5}E[+-]?\d+$");

        // kiểu ngày giờ có sẵn của Excel, file không ghi chuỗi định dạng
        static readonly Dictionary<int, string> BuiltinDates = new()
        {
            [14] = "m/d/yyyy",
            [15] = "d-mmm-yy",
            [16] = "d-mmm",
            [17] = "mmm-yy",
            [18] = "h:mm AM/PM",
            [19] = "h:mm:ss AM/PM",
            [20] = "h:mm",
            [21] = "h:mm:ss",
            [22] = "m/d/yyyy h:mm",
            [45] = "mm:ss",
            [46] = "[h]:mm:ss",
            [47] = "mm:ss.0"
        };

        // file có phải zip không, trang HTML của Google thì không phải
        public static bool IsXlsx(byte[] data) => data != null && data.Length > 4 && data[0] == 'P' && data[1] == 'K';

        // đọc mọi tab theo thứ tự trong file, hidden cho biết tab nào đang ẩn
        public static List<SheetTab> Read(byte[] data, out List<bool> hidden)
        {
            using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
            var workbook = Xml(zip, "xl/workbook.xml") ?? throw new Exception("File xlsx thiếu xl/workbook.xml");
            var targets = new Dictionary<string, string>();
            foreach (var relation in Elements(Xml(zip, "xl/_rels/workbook.xml.rels"), "Relationship"))
                if (((string)relation.Attribute("Type") ?? "").EndsWith("/worksheet")) targets[(string)relation.Attribute("Id")] = (string)relation.Attribute("Target");

            var strings = SharedStrings(zip);
            var formats = DateFormats(Xml(zip, "xl/styles.xml"));
            var date1904 = false;
            foreach (var properties in Elements(workbook, "workbookPr")) date1904 = (string)properties.Attribute("date1904") is "1" or "true";

            var tabs = new List<SheetTab>();
            hidden = new List<bool>();
            foreach (var sheet in Elements(workbook, "sheet"))
            {
                var id = (string)sheet.Attribute(XName.Get("id", RelationNs));
                if (id == null || !targets.TryGetValue(id, out var target)) continue;
                var tab = new SheetTab { Name = (string)sheet.Attribute("name") };
                var entry = zip.GetEntry(target.StartsWith("/") ? target.Substring(1) : "xl/" + target) ?? throw new Exception($"File xlsx thiếu nội dung tab {tab.Name}");
                using (var stream = entry.Open()) ReadRows(stream, tab, strings, formats, date1904);
                tabs.Add(tab);
                hidden.Add(((string)sheet.Attribute("state") ?? "visible") != "visible");
            }
            return tabs;
        }

        // đọc các ô có giá trị vào đúng dòng cột, ô và dòng trống ở cuối không thêm vào giống API
        static void ReadRows(Stream stream, SheetTab tab, List<string> strings, List<string> formats, bool date1904)
        {
            using var reader = XmlReader.Create(stream);
            int row = -1, column = -1;
            var rounded = new List<string>();
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element) continue;
                if (reader.LocalName == "row")
                {
                    row = reader.GetAttribute("r") is { } number ? int.Parse(number, CultureInfo.InvariantCulture) - 1 : row + 1;
                    column = -1;
                    continue;
                }
                if (reader.LocalName != "c") continue;
                column = reader.GetAttribute("r") is { } address ? ColumnIndex(address) : column + 1;
                var type = reader.GetAttribute("t");
                var style = reader.GetAttribute("s") is { } s ? int.Parse(s, CultureInfo.InvariantCulture) : 0;
                var value = ReadCell(reader);
                if (type is null or "n" && Rounded.IsMatch(value)) rounded.Add(SheetGenerator.Letter(column) + (row + 1));
                var text = CellText(value, type, style < formats.Count ? formats[style] : null, strings, date1904);
                if (text.Length == 0) continue;

                while (tab.Rows.Count <= row) tab.Rows.Add(new SheetRow());
                var cells = tab.Rows[row].Cells;
                while (cells.Count < column) cells.Add(string.Empty);
                cells.Add(text);
            }
            if (rounded.Count == 0) return;
            Debug.LogWarning($"[Sheet Importer] Tab {tab.Name}: {rounded.Count} ô số quá lớn hoặc quá nhỏ có thể bị Google làm tròn còn 6 chữ số khi tải không dùng key: {string.Join(", ", rounded.GetRange(0, Math.Min(10, rounded.Count)))}{(rounded.Count > 10 ? "..." : "")}. Cần đủ chữ số thì dùng key hoặc đặt ô dạng văn bản.");
        }

        // lấy nội dung thô của thẻ c: giá trị đã tính trong v hoặc chữ trong is, bỏ công thức
        static string ReadCell(XmlReader reader)
        {
            if (reader.IsEmptyElement) return string.Empty;
            var value = string.Empty;
            var depth = reader.Depth;
            while (reader.Read() && reader.Depth > depth)
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName is "v" or "is") value = ReadText(reader, reader.LocalName == "v");
            return value;
        }

        // ghép chữ bên trong thẻ hiện tại, raw lấy mọi chữ, không thì chỉ lấy thẻ t và bỏ phần phiên âm rPh
        static string ReadText(XmlReader reader, bool raw)
        {
            if (reader.IsEmptyElement) return string.Empty;
            var sb = new StringBuilder();
            var depth = reader.Depth;
            bool inText = raw, phonetic = false;
            while (reader.Read() && reader.Depth > depth)
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element when !reader.IsEmptyElement:
                        if (reader.LocalName == "rPh") phonetic = true;
                        if (reader.LocalName == "t") inText = true;
                        break;
                    case XmlNodeType.EndElement:
                        if (reader.LocalName == "rPh") phonetic = false;
                        if (reader.LocalName == "t") inText = false;
                        break;
                    case XmlNodeType.Text:
                    case XmlNodeType.CDATA:
                    case XmlNodeType.Whitespace:
                    case XmlNodeType.SignificantWhitespace:
                        if (inText && !phonetic) sb.Append(reader.Value);
                        break;
                }
            }
            return sb.ToString();
        }

        // đổi giá trị thô của ô thành chuỗi theo kiểu ô và định dạng ngày
        static string CellText(string value, string type, string dateFormat, List<string> strings, bool date1904)
        {
            if (value.Length == 0) return value;
            switch (type)
            {
                case "s": return strings[int.Parse(value, CultureInfo.InvariantCulture)];
                case "str":
                case "inlineStr": return Unescape(value);
                case "b": return value == "1" || value == "true" ? "true" : "false";
                case "e":
                case "d": return value;
            }
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return value;
            return dateFormat != null ? FormatDate(date1904 ? number + 1462 : number, dateFormat) : GoogleSheetClient.CellText(number);
        }

        // bảng chuỗi dùng chung, rich text được ghép lại thành một chuỗi
        static List<string> SharedStrings(ZipArchive zip)
        {
            var strings = new List<string>();
            var entry = zip.GetEntry("xl/sharedStrings.xml");
            if (entry == null) return strings;
            using var stream = entry.Open();
            using var reader = XmlReader.Create(stream);
            while (reader.Read())
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "si") strings.Add(Unescape(ReadText(reader, false)));
            return strings;
        }

        // định dạng ngày của từng style ô, null khi style không phải ngày giờ
        static List<string> DateFormats(XDocument styles)
        {
            var custom = new Dictionary<int, string>();
            foreach (var format in Elements(styles, "numFmt")) custom[(int)format.Attribute("numFmtId")] = (string)format.Attribute("formatCode");
            var result = new List<string>();
            foreach (var group in Elements(styles, "cellXfs"))
            {
                foreach (var xf in group.Elements())
                {
                    var id = (int?)xf.Attribute("numFmtId") ?? 0;
                    if (custom.TryGetValue(id, out var code)) result.Add(IsDate(code) ? code : null);
                    else result.Add(BuiltinDates.TryGetValue(id, out var builtin) ? builtin : null);
                }
            }
            return result;
        }

        // định dạng có ký hiệu ngày giờ nằm ngoài chữ trong ngoặc kép và khối [màu], [$tiền tệ]
        static bool IsDate(string code)
        {
            foreach (var (token, literal) in Tokens(code))
                if (!literal && (token[0] == '[' || "ymdhs".IndexOf(char.ToLowerInvariant(token[0])) >= 0)) return true;
            return false;
        }

        // tách định dạng thành ký hiệu và chữ giữ nguyên, chỉ lấy phần đầu trước dấu ;
        static List<(string token, bool literal)> Tokens(string code)
        {
            var tokens = new List<(string, bool)>();
            for (int i = 0; i < code.Length;)
            {
                var c = code[i];
                if (c == ';') break;
                if (c == '"')
                {
                    var end = code.IndexOf('"', i + 1);
                    if (end < 0) end = code.Length;
                    tokens.Add((code.Substring(i + 1, end - i - 1), true));
                    i = end + 1;
                }
                else if (c == '\\' || c == '_' || c == '*')
                {
                    if (c == '\\' && i + 1 < code.Length) tokens.Add((code[i + 1].ToString(), true));
                    if (c == '_') tokens.Add((" ", true));
                    i += 2;
                }
                else if (c == '[')
                {
                    var end = code.IndexOf(']', i);
                    if (end < 0) end = code.Length - 1;
                    var block = code.Substring(i, end - i + 1).ToLowerInvariant();
                    if (Regex.IsMatch(block, @"^\[(h+|m+|s+)\]$")) tokens.Add((block, false));
                    i = end + 1;
                }
                else if (string.Compare(code, i, "AM/PM", 0, 5, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    tokens.Add(("AM/PM", false));
                    i += 5;
                }
                else if (string.Compare(code, i, "A/P", 0, 3, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    tokens.Add(("A/P", false));
                    i += 3;
                }
                else if ("ymdhs".IndexOf(char.ToLowerInvariant(c)) >= 0)
                {
                    var end = i;
                    while (end < code.Length && char.ToLowerInvariant(code[end]) == char.ToLowerInvariant(c)) end++;
                    tokens.Add((code.Substring(i, end - i).ToLowerInvariant(), false));
                    i = end;
                }
                else if (c == '.' && i + 1 < code.Length && code[i + 1] == '0')
                {
                    var end = i + 1;
                    while (end < code.Length && code[end] == '0') end++;
                    tokens.Add((code.Substring(i, end - i), false));
                    i = end;
                }
                else
                {
                    tokens.Add((c.ToString(), true));
                    i++;
                }
            }
            return tokens;
        }

        // đổi số serial thành chữ ngày giờ đúng định dạng của ô
        static string FormatDate(double serial, string code)
        {
            var tokens = Tokens(code);
            var milliseconds = (long)Math.Round(serial * 86400000d);
            DateTime time;
            try { time = Epoch.AddMilliseconds(milliseconds); }
            catch (ArgumentOutOfRangeException) { return GoogleSheetClient.CellText(serial); }
            var half = tokens.Exists(t => !t.literal && t.token is "AM/PM" or "A/P");
            var sb = new StringBuilder();
            for (int i = 0; i < tokens.Count; i++)
            {
                var (token, literal) = tokens[i];
                if (literal) sb.Append(token);
                else if (token[0] == '[') sb.Append((milliseconds / (token[1] == 'h' ? 3600000 : token[1] == 'm' ? 60000 : 1000)).ToString(new string('0', token.Length - 2), CultureInfo.InvariantCulture));
                else if (token == "AM/PM") sb.Append(time.Hour < 12 ? "AM" : "PM");
                else if (token == "A/P") sb.Append(time.Hour < 12 ? "A" : "P");
                else if (token[0] == '.') sb.Append('.').Append(time.Millisecond.ToString("000", CultureInfo.InvariantCulture).PadRight(token.Length - 1, '0').Substring(0, token.Length - 1));
                else if (token[0] == 'h') sb.Append(Number(half ? (time.Hour + 11) % 12 + 1 : time.Hour, token));
                else if (token[0] == 's') sb.Append(Number(time.Second, token));
                else if (token[0] == 'm' && token.Length <= 2 && IsMinute(tokens, i)) sb.Append(Number(time.Minute, token));
                else if (token[0] == 'y') sb.Append(token.Length <= 2 ? Number(time.Year % 100, "yy") : time.Year.ToString("0000", CultureInfo.InvariantCulture));
                else if (token.Length <= 2) sb.Append(Number(token[0] == 'm' ? time.Month : time.Day, token));
                else if (token == "mmmmm") sb.Append(time.ToString("MMMM", CultureInfo.InvariantCulture)[0]);
                else if (token[0] == 'm') sb.Append(time.ToString(token.Length == 3 ? "MMM" : "MMMM", CultureInfo.InvariantCulture));
                else sb.Append(time.ToString(token.Length == 3 ? "ddd" : "dddd", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        // ký hiệu m là phút khi đứng sau giờ hoặc trước giây, còn lại là tháng
        static bool IsMinute(List<(string token, bool literal)> tokens, int index)
        {
            for (int i = index - 1; i >= 0; i--)
            {
                if (tokens[i].literal) continue;
                if (tokens[i].token.TrimStart('[')[0] == 'h') return true;
                break;
            }
            for (int i = index + 1; i < tokens.Count; i++)
                if (!tokens[i].literal) return tokens[i].token.TrimStart('[')[0] == 's';
            return false;
        }

        // số một hoặc hai chữ số theo độ dài ký hiệu
        static string Number(int value, string token) => value.ToString(token.Length == 1 ? "0" : "00", CultureInfo.InvariantCulture);

        // cột tính từ 0 của địa chỉ ô như AB12
        static int ColumnIndex(string address)
        {
            var column = 0;
            foreach (var c in address)
            {
                if (c < 'A' || c > 'Z') break;
                column = column * 26 + c - 'A' + 1;
            }
            return column - 1;
        }

        // trả lại ký tự điều khiển mà xlsx ghi dạng _x000D_
        static string Unescape(string text) => text.IndexOf("_x", StringComparison.Ordinal) < 0 ? text : Escaped.Replace(text, m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());

        // đọc một file XML trong zip, null khi không có
        static XDocument Xml(ZipArchive zip, string path)
        {
            var entry = zip.GetEntry(path);
            if (entry == null) return null;
            using var stream = entry.Open();
            return XDocument.Load(stream);
        }

        // mọi thẻ có tên này, không quan tâm namespace
        static IEnumerable<XElement> Elements(XDocument document, string name)
        {
            if (document == null) yield break;
            foreach (var element in document.Descendants())
                if (element.Name.LocalName == name) yield return element;
        }
    }
}
