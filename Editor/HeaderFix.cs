using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;

namespace Vtcong.SheetImporter.Editor
{
    // một cách sửa header: nhãn ngắn để chọn, header đầy đủ để ghi, số giá trị trong cột đọc được
    public sealed class HeaderSuggestion
    {
        public string Header;
        public string Label;
        public string Note;
        public int Strict;
        public int Order;
        public int Matched;
        public int Total;
        public bool Recommended;

        public bool Full => Matched == Total;
    }

    // gợi ý sửa một header lỗi; mỗi gợi ý đã được đọc lại bằng SheetColumn.Parse nên chắc chắn hợp lệ
    public static class HeaderFix
    {
        static readonly Regex Container = new(@"^(li|list|ar|array)\.", RegexOptions.IgnoreCase);
        const int MaxSuggestions = 8;

        // các cách sửa cho cột lỗi, khớp nhiều giá trị lên đầu, cái chắc chắn nhất có cờ Recommended
        public static List<HeaderSuggestion> Suggest(SheetColumn col, List<SheetColumn> columns, SheetTab tab, SheetSource source)
        {
            var result = new List<HeaderSuggestion>();
            var header = col.Header.Trim();
            var used = new HashSet<string>();
            foreach (var c in columns)
                if (c != col && c.Valid) used.Add(c.Field);

            var cut = header.IndexOf('_');
            if (cut <= 0 || cut == header.Length - 1)
            {
                var name = Identifier(cut == header.Length - 1 ? header.TrimEnd('_') : header);
                foreach (var prefix in new[] { "n", "f", "b", "s" }) AddType(result, $"{prefix}_{name}", col.Index, used);
            }
            else
            {
                var typePart = header.Substring(0, cut).Trim();
                var namePart = header.Substring(cut + 1).Trim();
                var container = Container.Match(typePart).Value;
                typePart = typePart.Substring(container.Length);
                string enumPart = null;
                var colon = namePart.IndexOf(':');
                if (colon >= 0)
                {
                    enumPart = namePart.Substring(colon + 1).Trim();
                    namePart = namePart.Substring(0, colon).Trim();
                }
                var field = Unique(Identifier(namePart), used);

                if (enumPart != null)
                {
                    foreach (var t in EnumCandidates(enumPart, source.Namespace, ScriptAssembly(source.ScriptFolder)))
                    {
                        var name = SheetTypes.EnumHeaderName(t);
                        // tên ngắn trùng header đang lỗi (tool đã tự chọn nhưng dữ liệu không khớp) thì ghi kèm @Assembly để chọn hẳn
                        if (name == enumPart)
                        {
                            var pinned = $"{t.FullName.Replace('+', '.')}@{t.Assembly.GetName().Name}";
                            name = SheetTypes.FindEnum(pinned, out _) == t ? pinned : null;
                        }
                        if (name == null) continue;
                        var at = name.IndexOf('@');
                        Add(result, $"{container}s_{field}:{name}", at < 0 ? name : name.Substring(0, at), t.Assembly.GetName().Name, 0, col.Index, used);
                    }
                }
                else if (SheetTypes.Find(typePart) == null && !typePart.StartsWith("p<", StringComparison.OrdinalIgnoreCase))
                {
                    var asEnum = SheetTypes.FindEnum(typePart, out var enumError);
                    if (enumError == null) Add(result, $"{container}s_{field}:{typePart}", typePart, asEnum.Assembly.GetName().Name, 0, col.Index, used);
                    foreach (var prefix in ClosestPrefixes(typePart)) AddType(result, $"{container}{prefix}_{field}", col.Index, used);
                }
                if (result.Count == 0)
                {
                    // kiểu đúng, chỉ sai tên field (ký tự lạ, trùng tên)
                    var fixedHeader = $"{header.Substring(0, cut).Trim()}_{field}{(enumPart != null ? ":" + enumPart : "")}";
                    Add(result, fixedHeader, fixedHeader, namePart == field ? "đổi tên field" : "tên field hợp lệ", 5, col.Index, used);
                }
            }

            var values = Values(tab, col.Index);
            var context = new SheetParseContext(source);
            foreach (var s in result)
            {
                s.Total = values.Count;
                s.Matched = Count(s.Header, col.Index, values, context);
            }
            result.Sort((a, b) => a.Matched != b.Matched ? b.Matched.CompareTo(a.Matched) : a.Strict != b.Strict ? a.Strict.CompareTo(b.Strict) : a.Order.CompareTo(b.Order));
            if (result.Count > 0)
            {
                var top = result[0];
                var next = result.Count > 1 ? result[1] : null;
                // chỉ khuyên dùng khi đọc được hết và hơn hẳn cái sau: khớp nhiều hơn, hoặc cùng khớp nhưng kiểu chặt hơn (int trước float, string)
                top.Recommended = top.Full && (next == null || next.Matched < top.Matched || next.Strict > top.Strict) && (top.Total > 0 || result.Count == 1);
            }
            return result;
        }

        // các giá trị khác nhau (đã trim) của cột trong các dòng dữ liệu, bỏ dòng # và ô trống
        static List<string> Values(SheetTab tab, int column)
        {
            var set = new HashSet<string>();
            var list = new List<string>();
            for (int r = 2; r < tab.Rows.Count; r++)
            {
                var row = tab.Rows[r];
                if (row.Get(0).TrimStart().StartsWith("#")) continue;
                var cell = row.Get(column).Trim();
                if (cell.Length > 0 && set.Add(cell)) list.Add(cell);
            }
            return list;
        }

        // số giá trị đọc được bằng header này, -1 khi header không đọc được
        static int Count(string header, int index, List<string> values, SheetParseContext context)
        {
            var col = SheetColumn.Parse(header, index);
            if (col == null || !col.Valid) return -1;
            var matched = 0;
            foreach (var v in values)
            {
                try
                {
                    col.ParseCell(v, context);
                    matched++;
                }
                catch (Exception) { }
            }
            return matched;
        }

        // đọc thử header gõ tay: hợp lệ hay không, mô tả kiểu hoặc lỗi, và số giá trị đọc được
        public static (bool ok, string text) Check(string header, int index, List<SheetColumn> columns, SheetColumn self, SheetTab tab, SheetSource source)
        {
            var col = SheetColumn.Parse(header, index);
            if (col == null) return (true, "cột ghi chú, tool bỏ qua cột này");
            if (!col.Valid) return (false, col.Error);
            if (columns.Exists(c => c != self && c.Valid && c.Field == col.Field)) return (false, $"field '{col.Field}' trùng cột khác");
            var values = Values(tab, index);
            if (values.Count == 0) return (true, col.Describe);
            var matched = Count(header, index, values, new SheetParseContext(source));
            var text = $"{col.Describe.Replace("global::", "")} · đọc được {matched}/{values.Count} giá trị";
            return (true, matched < values.Count ? text + " (ô còn lại sẽ báo lỗi khi Generate Asset)" : text);
        }

        // ứng viên enum: ưu tiên cùng assembly với script sinh ra, rồi namespace của sheet, rồi code trong Assets; không có thì tên gần giống
        static List<Type> EnumCandidates(string name, string ns, string scriptAssembly)
        {
            var list = new List<(Type type, int rank)>();
            var projectAssemblies = EnumDropdown.ProjectAssemblies();
            var all = TypeCache.GetTypesDerivedFrom<Enum>();
            var at = name.IndexOf('@');
            if (at >= 0) name = name.Substring(0, at);
            var shortName = name.Substring(name.LastIndexOf('.') + 1).Trim();
            foreach (var t in all)
            {
                if (t.IsGenericType || t.Name != shortName) continue;
                list.Add((t, Rank(t, ns, projectAssemblies, scriptAssembly)));
            }
            if (list.Count == 0)
            {
                var lower = shortName.ToLowerInvariant();
                foreach (var t in all)
                {
                    if (t.IsGenericType || !t.IsVisible || !projectAssemblies.Contains(t.Assembly.GetName().Name)) continue;
                    var d = EnumCheck.Distance(lower, t.Name.ToLowerInvariant());
                    if (d <= Math.Max(2, lower.Length / 3)) list.Add((t, d * 10 + Rank(t, ns, projectAssemblies, scriptAssembly)));
                }
            }
            list.Sort((a, b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) : string.CompareOrdinal(a.type.FullName, b.type.FullName));
            return list.ConvertAll(x => x.type);
        }

        // điểm ưu tiên của một enum: cùng assembly script 0, cùng namespace sheet 1, code trong Assets 2, còn lại 3
        static int Rank(Type t, string ns, HashSet<string> projectAssemblies, string scriptAssembly)
        {
            if (t.Assembly.GetName().Name == scriptAssembly) return 0;
            if (!string.IsNullOrWhiteSpace(ns) && t.Namespace != null && (t.Namespace == ns.Trim() || t.Namespace.StartsWith(ns.Trim() + "."))) return 1;
            return projectAssemblies.Contains(t.Assembly.GetName().Name) ? 2 : 3;
        }

        // tiền tố kiểu gần nhất với chữ gõ sai
        static List<string> ClosestPrefixes(string typePart)
        {
            var lower = typePart.ToLowerInvariant();
            var scored = new List<(string prefix, int d)>();
            foreach (var t in SheetTypes.All)
            foreach (var p in t.Prefixes)
            {
                var d = EnumCheck.Distance(lower, p.ToLowerInvariant());
                if (d <= Math.Max(1, lower.Length / 3)) scored.Add((t.Prefixes[0], d));
            }
            scored.Sort((a, b) => a.d.CompareTo(b.d));
            var result = new List<string>();
            foreach (var (p, _) in scored)
                if (!result.Contains(p)) result.Add(p);
            return result;
        }

        // độ chặt của kiểu cơ bản khi cùng đọc được hết dữ liệu: bool, int, long, float, double rồi kiểu khác, string sau cùng
        static int Strictness(string prefix) => prefix switch
        {
            "b" => 1,
            "n" => 2,
            "l" => 3,
            "f" => 4,
            "d" => 5,
            "s" => 9,
            _ => 6
        };

        // thêm gợi ý kiểu cơ bản, nhãn là chính header, chú thích là tên kiểu C#
        static void AddType(List<HeaderSuggestion> result, string header, int index, HashSet<string> used)
        {
            var cut = header.IndexOf('_');
            var prefix = Container.Replace(header.Substring(0, cut), "").ToLowerInvariant();
            var col = SheetColumn.Parse(header, index);
            Add(result, header, header, col != null && col.Valid ? col.Describe.Replace("global::", "") : prefix, Strictness(prefix), index, used);
        }

        // đổi chữ tự do thành tên C#: bỏ dấu tiếng Việt, viết hoa đầu mỗi từ, bỏ ký tự lạ
        static string Identifier(string text)
        {
            var sb = new StringBuilder();
            var upper = true;
            foreach (var ch in text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                if (ch < 128 && (char.IsLetterOrDigit(ch) || ch == '_'))
                {
                    sb.Append(upper ? char.ToUpperInvariant(ch) : ch);
                    upper = false;
                }
                else upper = true;
            }
            return SheetSource.ToIdentifier(sb.ToString());
        }

        // assembly mà script sinh ra trong thư mục này sẽ thuộc về
        public static string ScriptAssembly(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return null;
            var name = UnityEditor.Compilation.CompilationPipeline.GetAssemblyNameFromScriptPath(folder.TrimEnd('/') + "/X.cs");
            return name?.EndsWith(".dll") == true ? name.Substring(0, name.Length - 4) : name;
        }

        // tên field chưa dùng, thêm số ở cuối khi trùng
        static string Unique(string name, HashSet<string> used)
        {
            if (name.Length == 0) name = "Field";
            var result = name;
            for (int i = 2; used.Contains(result); i++) result = name + i;
            return result;
        }

        // chỉ thêm gợi ý đọc lại được, không trùng field khác và chưa có trong danh sách
        static void Add(List<HeaderSuggestion> result, string header, string label, string note, int strict, int index, HashSet<string> used)
        {
            if (result.Count >= MaxSuggestions || result.Exists(r => r.Header == header)) return;
            var col = SheetColumn.Parse(header, index);
            if (col == null || !col.Valid || used.Contains(col.Field)) return;
            result.Add(new HeaderSuggestion { Header = header, Label = label, Note = note, Strict = strict, Order = result.Count });
        }
    }
}
