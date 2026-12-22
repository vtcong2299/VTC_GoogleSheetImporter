using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;

namespace Vtcong.SheetImporter.Editor
{
    // gợi ý sửa một header lỗi; mỗi gợi ý đã được đọc lại bằng SheetColumn.Parse nên chắc chắn hợp lệ
    public static class HeaderFix
    {
        static readonly Regex Container = new(@"^(li|list|ar|array)\.", RegexOptions.IgnoreCase);
        const int MaxSuggestions = 6;

        // danh sách (header mới, lý do) cho cột lỗi, rỗng khi không đoán được
        public static List<(string Header, string Why)> Suggest(SheetColumn col, List<SheetColumn> columns, string ns, string scriptAssembly)
        {
            var result = new List<(string, string)>();
            var header = col.Header.Trim();
            var used = new HashSet<string>();
            foreach (var c in columns)
                if (c != col && c.Valid) used.Add(c.Field);

            var cut = header.IndexOf('_');
            if (cut <= 0 || cut == header.Length - 1)
            {
                var name = Identifier(cut == header.Length - 1 ? header.TrimEnd('_') : header);
                foreach (var prefix in new[] { "s", "n", "f", "b" }) Add(result, $"{prefix}_{name}", "thêm kiểu trước tên field", col.Index, used);
                return result;
            }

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
                foreach (var (enumName, why) in EnumCandidates(enumPart, ns, scriptAssembly)) Add(result, $"{container}s_{field}:{enumName}", why, col.Index, used);
            }
            else if (SheetTypes.Find(typePart) == null && !typePart.StartsWith("p<", StringComparison.OrdinalIgnoreCase))
            {
                SheetTypes.FindEnum(typePart, out var enumError);
                if (enumError == null) Add(result, $"{container}s_{field}:{typePart}", $"{typePart} là enum", col.Index, used);
                foreach (var prefix in ClosestPrefixes(typePart)) Add(result, $"{container}{prefix}_{field}", $"kiểu gần với '{typePart}'", col.Index, used);
            }
            if (result.Count == 0)
            {
                // kiểu đúng, chỉ sai tên field (ký tự lạ, trùng tên)
                var type = header.Substring(0, cut).Trim();
                Add(result, $"{type}_{field}{(enumPart != null ? ":" + enumPart : "")}", namePart == field ? "đổi tên field" : $"tên field hợp lệ: {field}", col.Index, used);
            }
            return result;
        }

        // ứng viên enum: ưu tiên cùng assembly với script sinh ra, rồi namespace của sheet, rồi code trong Assets; không có thì tên gần giống
        static List<(string, string)> EnumCandidates(string name, string ns, string scriptAssembly)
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

            var result = new List<(string, string)>();
            foreach (var (t, _) in list)
            {
                var header = SheetTypes.EnumHeaderName(t);
                if (header == null) continue;
                var where = string.IsNullOrEmpty(t.Namespace) ? "không namespace" : $"namespace {t.Namespace}";
                var asm = t.Assembly.GetName().Name;
                result.Add((header, $"{where} · {asm}" + (asm == scriptAssembly ? " · cùng assembly với script sinh ra" : "")));
            }
            return result;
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

        // đọc thử một header, trả (hợp lệ, mô tả kiểu hoặc lỗi)
        public static (bool ok, string text) Check(string header, int index, List<SheetColumn> columns, SheetColumn self)
        {
            var col = SheetColumn.Parse(header, index);
            if (col == null) return (true, "cột ghi chú, tool bỏ qua cột này");
            if (!col.Valid) return (false, col.Error);
            if (columns.Exists(c => c != self && c.Valid && c.Field == col.Field)) return (false, $"field '{col.Field}' trùng cột khác");
            return (true, col.Describe);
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
        static void Add(List<(string, string)> result, string header, string why, int index, HashSet<string> used)
        {
            if (result.Count >= MaxSuggestions || result.Exists(r => r.Item1 == header)) return;
            var col = SheetColumn.Parse(header, index);
            if (col != null && col.Valid && !used.Contains(col.Field)) result.Add((header, why));
        }
    }
}
