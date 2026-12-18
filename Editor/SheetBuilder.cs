using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Vtcong.SheetImporter.Editor
{
    public sealed class SheetField
    {
        public int Line;
        public string Header;
        public string Sample;
        public string Note;
        public string Warning;
        public bool Guessed;
        public SheetColumn Column;

        public string Error => Column.Valid || Warning != null ? null : Column.Error;
    }

    public sealed class SheetDraft
    {
        public string TabName;
        public string ClassName;
        public readonly List<SheetField> Fields = new();
        public readonly List<string> Errors = new();
        public readonly List<string> Warnings = new();
        public SheetTab Tab;
        public bool TextOnly;
    }

    // dựng nội dung một tab (A1, header, dòng mẫu) từ danh sách field viết tự do
    public static class SheetBuilder
    {
        static readonly Regex Bullet = new(@"^\s*(?:[-*•+]|\d+[.)])\s+");
        static readonly Regex Modifier = new(@"^(?:(?:public|private|protected|internal|readonly|static)\s+|\[[^\]]*\]\s*)+");
        static readonly Regex ListType = new(@"^(?:list|li)<(.+)>$", RegexOptions.IgnoreCase);
        static readonly Regex PairType = new(@"^(?:sheetpair|pair|keyvaluepair|dictionary|p)<([^,<>]+),([^,<>]+)>$", RegexOptions.IgnoreCase);

        // đoán kiểu theo tên khi dòng chỉ ghi tên field, khớp trước thì dùng trước
        static readonly (Regex Pattern, string Prefix)[] Guesses =
        {
            (new Regex(@"^(Is|Has|Can|Enable|Unlocked|Locked)(?=[A-Z0-9_]|$)"), "b"),
            (new Regex(@"(Icon|Sprite|Image|Avatar)$"), "sp"),
            (new Regex(@"Prefab$"), "pref"),
            (new Regex(@"(Color|Tint)$"), "col"),
            (new Regex(@"(Sound|Audio|Sfx|Clip)$"), "au"),
            (new Regex(@"(Position|Offset|Pos)$"), "v3"),
            (new Regex(@"(Name|Desc|Description|Title|Text|Key|Note)$"), "s"),
            (new Regex(@"(Damage|Dmg|Speed|Rate|Ratio|Percent|Chance|Time|Duration|Cooldown|Delay|Range|Radius|Scale|Multiplier|Weight|Force)$"), "f"),
            (new Regex(@"(^|[a-z])(Id|ID|Index|Level|Lv|Count|Amount|Quantity|Cost|Price|Gold|Gem|Coin|Hp|HP|Health|Atk|Def|Exp|Max|Min|Star|Order|Slot|Stack)$"), "n"),
        };

        // dựng tab nháp và gom mọi lỗi, cảnh báo theo đúng luật của importer
        public static SheetDraft Build(string tabName, string className, string fieldText, int sampleRows, SheetSource target = null)
        {
            var draft = new SheetDraft { TabName = tabName?.Trim() ?? string.Empty, ClassName = className?.Trim() ?? string.Empty };
            var lines = (fieldText ?? string.Empty).Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                var field = ParseLine(lines[i]);
                if (field == null) continue;
                field.Line = i + 1;
                draft.Fields.Add(field);
            }

            var headers = draft.Fields.ConvertAll(f => f.Header);
            var columns = SheetColumn.ParseRow(headers);
            foreach (var column in columns)
            {
                var field = draft.Fields[column.Index];
                field.Column = column;
                var colon = field.Header.IndexOf(':');
                if (column.Valid || colon < 0 || column.EnumType != null) continue;
                SheetTypes.FindEnum(field.Header.Substring(colon + 1), out var enumError);
                if (enumError != null && enumError == column.Error) field.Warning = enumError + ", tạo enum rồi mới Generate Script được";
            }

            draft.Tab = new SheetTab { Name = draft.TabName };
            draft.Tab.Rows.Add(new SheetRow { Cells = { draft.ClassName } });
            draft.Tab.Rows.Add(new SheetRow { Cells = headers });
            for (int r = 0; r < sampleRows && draft.Fields.Count > 0; r++)
                draft.Tab.Rows.Add(new SheetRow { Cells = draft.Fields.ConvertAll(f => Sample(f, r)) });
            Validate(draft, target);
            return draft;
        }

        // kiểm tra tên sheet, ô A1 và các field
        static void Validate(SheetDraft draft, SheetSource target)
        {
            if (draft.TabName.Length == 0) draft.Errors.Add("chưa nhập tên sheet");
            else if (draft.Tab.Skipped) draft.Warnings.Add("tên sheet bắt đầu bằng # hoặc _ nên importer sẽ bỏ qua");
            var cls = draft.Tab.ClassName;
            if (draft.ClassName.Length == 0) draft.Errors.Add("chưa nhập ô A1 (tên class)");
            else if (cls.Length == 0) draft.Errors.Add($"ô A1 '{draft.ClassName}' không có chữ không dấu hay số nào");
            else if (cls != draft.ClassName) draft.Warnings.Add($"ô A1 sẽ thành class {cls}");
            if (draft.Fields.Count == 0) draft.Errors.Add("chưa có field nào");
            foreach (var f in draft.Fields)
            {
                if (f.Error != null) draft.Errors.Add($"dòng {f.Line} '{f.Header}': {f.Error}");
                else if (f.Warning != null) draft.Warnings.Add($"dòng {f.Line} '{f.Header}': {f.Warning}");
            }
            if (!target) return;

            if (target.Tabs.Exists(t => string.Equals(t.Name, draft.TabName, StringComparison.OrdinalIgnoreCase))) draft.Errors.Add($"'{target.name}' đã có sheet tên {draft.TabName}");
            var other = cls.Length > 0 ? target.Tabs.Find(t => !t.Skipped && t.ClassName == cls) : null;
            if (other != null) draft.Errors.Add($"class {cls} đã được sheet '{other.Name}' dùng");
            else if (cls.Length > 0)
            {
                var full = string.IsNullOrWhiteSpace(target.Namespace) ? cls : $"{target.Namespace.Trim()}.{cls}";
                if (SheetTypes.FindType(full)?.FullName == full) draft.Warnings.Add($"project đã có class {full}, Generate Script sẽ bị trùng");
            }
        }

        // đọc một dòng: "int Id", "Id int", "Id: int", "n_Id" hoặc chỉ "Id"; thêm "= mẫu" và "// ghi chú"
        static SheetField ParseLine(string line)
        {
            var field = new SheetField();
            var cut = line.IndexOf("//", StringComparison.Ordinal);
            if (cut >= 0)
            {
                field.Note = line.Substring(cut + 2).Trim();
                line = line.Substring(0, cut);
            }
            cut = line.IndexOf('=');
            if (cut >= 0)
            {
                field.Sample = line.Substring(cut + 1).Trim().TrimEnd(';').Trim('"');
                line = line.Substring(0, cut);
            }
            line = Modifier.Replace(Bullet.Replace(line, "").Trim(), "").Trim().TrimEnd(';', ',').Trim();
            if (line.Length == 0) return null;
            line = Regex.Replace(line, @"\s*([<>,\[\]:])\s*", "$1").Replace(">", "> ").Replace("> >", ">>").Replace("> _", ">_").Replace("]", "] ").Trim();

            if (line.IndexOf(' ') < 0 && IsHeader(line))
            {
                field.Header = line;
                return field;
            }
            var colon = line.IndexOf(':');
            var words = new List<string>(line.Replace(':', ' ').Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
            if (words.Count == 1)
            {
                field.Guessed = true;
                field.Header = Guess(words[0]);
                return field;
            }
            var last = words.Count - 1;
            var at = colon >= 0 || !IsKnown(words[0]) && IsKnown(words[last]) ? last : 0;
            var type = words[at];
            words.RemoveAt(at);
            for (int i = 1; i < words.Count; i++) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            field.Header = ToHeader(type, string.Concat(words));
            return field;
        }

        // dòng đã viết sẵn dạng header của importer
        static bool IsHeader(string text)
        {
            var cut = text.IndexOf('_');
            if (cut <= 0) return false;
            var prefix = Regex.Replace(text.Substring(0, cut), @"^(li|list|ar|array)\.", "", RegexOptions.IgnoreCase);
            return prefix.StartsWith("p<", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(prefix, "^(e|enum)$", RegexOptions.IgnoreCase) && text.IndexOf(':') > 0 || SheetTypes.Find(prefix) != null;
        }

        // chữ này có phải tên kiểu dùng được không
        static bool IsKnown(string type)
        {
            type = Unwrap(type, out _);
            if (PairType.IsMatch(type) || FindType(type) != null) return true;
            SheetTypes.FindEnum(type, out var error);
            return error == null;
        }

        // đổi tên kiểu C# và tên field thành header, kiểu lạ coi là enum
        static string ToHeader(string type, string name)
        {
            type = Unwrap(type, out var container);
            var pair = PairType.Match(type);
            if (pair.Success) return $"{container}p<{Short(pair.Groups[1].Value)},{Short(pair.Groups[2].Value)}>_{name}";
            var found = FindType(type);
            return found != null ? $"{container}{found.Prefixes[0]}_{name}" : $"{container}s_{name}:{type}";
        }

        // bóc List<T> hoặc T[] và trả tiền tố li. hoặc ar.
        static string Unwrap(string type, out string container)
        {
            var list = ListType.Match(type);
            container = list.Success ? "li." : type.EndsWith("[]") ? "ar." : string.Empty;
            return list.Success ? list.Groups[1].Value : container.Length > 0 ? type.Substring(0, type.Length - 2) : type;
        }

        // tiền tố ngắn của kiểu, không biết thì giữ nguyên để importer báo lỗi
        static string Short(string type) => FindType(type)?.Prefixes[0] ?? type;

        // tìm kiểu theo tiền tố hoặc tên C# (GameObject, AudioClip...)
        static SheetType FindType(string name) => SheetTypes.Find(name) ?? Array.Find(SheetTypes.All, t => string.Equals(t.TypeName.Substring(t.TypeName.LastIndexOf('.') + 1), name, StringComparison.OrdinalIgnoreCase));

        // đoán header khi chỉ có tên field
        static string Guess(string name)
        {
            var pascal = char.ToUpperInvariant(name[0]) + name.Substring(1);
            foreach (var (pattern, prefix) in Guesses)
            {
                if (pattern.IsMatch(pascal)) return $"{prefix}_{name}";
                if (pascal.Length > 2 && pascal.EndsWith("s") && pattern.IsMatch(pascal.Substring(0, pascal.Length - 1))) return $"li.{prefix}_{name}";
            }
            var type = SheetTypes.FindEnum(pascal, out var error);
            var ns = type?.Namespace ?? string.Empty;
            return error == null && !Regex.IsMatch(ns, "^(System|Unity|Microsoft|Mono)") ? $"s_{name}:{pascal}" : $"s_{name}";
        }

        // giá trị mẫu cho một ô, đọc được bằng chính importer
        static string Sample(SheetField field, int row)
        {
            if (field.Sample != null) return field.Sample;
            var col = field.Column;
            if (!col.Valid) return string.Empty;
            if (col.Container == SheetContainer.None) return Element(col, row);
            var first = Element(col, 0);
            if (first.Length == 0) return first;
            return first + (col.Composite ? ";" : ",") + Element(col, 1);
        }

        // giá trị mẫu của một phần tử, asset để trống vì tên phụ thuộc project
        static string Element(SheetColumn col, int row)
        {
            if (col.EnumType != null)
            {
                var names = Enum.GetNames(col.EnumType);
                return names.Length == 0 ? string.Empty : names[row % names.Length];
            }
            if (col.IsPair) return col.PairKey.IsAsset || col.PairValue.IsAsset ? string.Empty : $"{Single(col.PairKey, row)}:{Single(col.PairValue, row)}";
            if (col.Element.IsAsset) return string.Empty;
            if (col.Element.Type == typeof(string) && col.Container == SheetContainer.None) return $"{col.Field} {row + 1}";
            return Single(col.Element, row);
        }

        // giá trị mẫu của kiểu đơn
        static string Single(SheetType type, int row)
        {
            if (type.Group == SheetTypeGroup.Number) return type.Type == typeof(float) || type.Type == typeof(double) ? (row + 1.5).ToString(CultureInfo.InvariantCulture) : (row + 1).ToString();
            if (type.Type == typeof(bool)) return row % 2 == 0 ? "true" : "false";
            return type.Type == typeof(string) ? $"Text{row + 1}" : type.Example;
        }

        // ghi chú gắn vào ô header trên Google Sheet, null với cột trống hoặc cột ghi chú #
        public static string HeaderNote(SheetField field)
        {
            var col = field.Column;
            var header = field.Header?.Trim() ?? string.Empty;
            if (header.Length == 0 || header.StartsWith("#")) return null;
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(field.Note)) sb.AppendLine(field.Note);
            sb.Append("Kiểu: ").Append(col.Valid ? col.Describe.Replace("global::", "") : field.Header.Substring(field.Header.IndexOf(':') + 1));
            if (col.Element != null) sb.Append("\nVí dụ: ").Append(col.Element.Example).Append("  ·  ").Append(col.Element.Note);
            if (col.Container != SheetContainer.None) sb.Append(col.Composite ? "\nNhiều phần tử cách nhau dấu ;" : "\nNhiều phần tử cách nhau dấu , hoặc ;");
            return sb.ToString();
        }

        // ô chỉ chứa một số
        public static bool IsNumber(SheetColumn col) => col.Container == SheetContainer.None && col.Element != null && col.Element.Group == SheetTypeGroup.Number;

        // ô chỉ chứa true/false
        public static bool IsBool(SheetColumn col) => col.Container == SheetContainer.None && col.Element != null && col.Element.Type == typeof(bool);

        // dựng bản nháp từ một tab có sẵn trong tool: giữ nguyên mọi ô, mỗi cột một field để lấy định dạng và dropdown enum
        public static SheetDraft FromTab(SheetTab tab)
        {
            var draft = new SheetDraft { TabName = tab.Name, ClassName = tab.Rows.Count > 0 ? tab.Rows[0].Get(0) : string.Empty, TextOnly = true };
            draft.Tab = new SheetTab { Name = tab.Name };
            var columns = 0;
            foreach (var row in tab.Rows)
            {
                draft.Tab.Rows.Add(new SheetRow { Cells = row.Cells.ConvertAll(c => c ?? string.Empty) });
                columns = Math.Max(columns, row.Cells.Count);
            }
            for (int c = 0; c < columns; c++)
            {
                var header = tab.Header?.Get(c) ?? string.Empty;
                var column = SheetColumn.Parse(header, c) ?? new SheetColumn { Header = header, Index = c, Error = "cột ghi chú" };
                draft.Fields.Add(new SheetField { Line = c + 1, Header = header, Column = column });
            }
            return draft;
        }

        // nội dung dạng TSV để dán thẳng vào ô A1
        public static string ToTsv(SheetDraft draft)
        {
            var rows = draft.Tab.Rows.ConvertAll(r => string.Join("\t", r.Cells));
            return string.Join("\n", rows);
        }
    }
}
