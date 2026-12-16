using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager;

namespace Vtcong.SheetImporter.Editor
{
    public enum EnumFix { Sheet, Enum, Skip }

    // một giá trị trên sheet không có trong enum, gom mọi ô cùng giá trị
    public sealed class EnumIssue
    {
        public Type EnumType;
        public string Value;
        public string[] Names;
        public int Pick;
        public EnumFix Fix;
        public string AddName;
        public string File;
        public string AddProblem;
        public readonly List<(SheetTab tab, int row, int column)> Cells = new();

        public bool CanAdd => AddProblem == null;
        public bool RenameOnAdd => !string.Equals(AddName, Value, StringComparison.OrdinalIgnoreCase);

        // chuỗi vị trí các ô dạng Tab!C5, rút gọn khi nhiều
        public string Places
        {
            get
            {
                var parts = new List<string>();
                for (int i = 0; i < Cells.Count && i < 4; i++) parts.Add($"{Cells[i].tab.Name}!{EnumCheck.ColumnName(Cells[i].column)}{Cells[i].row + 1}");
                return string.Join(", ", parts) + (Cells.Count > 4 ? $" +{Cells.Count - 4}" : "");
            }
        }
    }

    public static class EnumCheck
    {
        static readonly Regex Identifier = new(@"^[A-Za-z_][A-Za-z0-9_]*$");
        static readonly char[] Separators = { ';', ',', '|' };

        // quét mọi tab hợp lệ, trả các giá trị enum không khớp code
        public static List<EnumIssue> Scan(SheetSource source)
        {
            var issues = new List<EnumIssue>();
            var byKey = new Dictionary<(Type, string), EnumIssue>();
            var files = new Dictionary<Type, string>();
            foreach (var tab in source.Tabs)
            {
                if (tab.Problem != null) continue;
                foreach (var col in SheetColumn.ParseRow(tab.Header.Cells))
                {
                    if (!col.Valid || col.EnumType == null) continue;
                    for (int r = 2; r < tab.Rows.Count; r++)
                    {
                        var row = tab.Rows[r];
                        if (row.Get(0).TrimStart().StartsWith("#")) continue;
                        foreach (var part in row.Get(col.Index).Split(Separators))
                        {
                            var value = part.Trim();
                            if (value.Length == 0 || Matches(col.EnumType, value)) continue;
                            var key = (col.EnumType, value.ToLowerInvariant());
                            if (!byKey.TryGetValue(key, out var issue))
                            {
                                if (!files.TryGetValue(col.EnumType, out var file)) files[col.EnumType] = file = FindEnumFile(col.EnumType);
                                byKey[key] = issue = Create(col.EnumType, value, file);
                                issues.Add(issue);
                            }
                            if (!issue.Cells.Contains((tab, r, col.Index))) issue.Cells.Add((tab, r, col.Index));
                        }
                    }
                }
            }
            issues.Sort((a, b) => a.EnumType == b.EnumType ? string.Compare(a.Value, b.Value, StringComparison.OrdinalIgnoreCase) : string.CompareOrdinal(a.EnumType.FullName, b.EnumType.FullName));
            return issues;
        }

        // giá trị đọc được bằng tên (không phân biệt hoa thường) hoặc bằng số
        static bool Matches(Type enumType, string value)
        {
            if (long.TryParse(value, out _)) return true;
            foreach (var name in Enum.GetNames(enumType))
                if (string.Equals(name, value, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // dựng issue, gợi ý tên gần nhất và chọn sẵn cách sửa
        static EnumIssue Create(Type enumType, string value, string file)
        {
            var issue = new EnumIssue { EnumType = enumType, Value = value, Names = Enum.GetNames(enumType), File = file, AddName = SheetSource.ToIdentifier(value) };
            if (file == null) issue.AddProblem = "không tìm thấy file khai báo enum trong Assets hoặc package nhúng";
            else if (!Identifier.IsMatch(issue.AddName)) issue.AddProblem = $"'{value}' không đổi được thành tên C#";
            else if (Array.Exists(issue.Names, n => string.Equals(n, issue.AddName, StringComparison.OrdinalIgnoreCase))) issue.AddProblem = $"enum đã có {issue.AddName}, chọn sửa sheet";

            var best = int.MaxValue;
            var plain = Normalize(value);
            for (int i = 0; i < issue.Names.Length; i++)
            {
                var d = Distance(plain, Normalize(issue.Names[i]));
                if (d >= best) continue;
                best = d;
                issue.Pick = i;
            }
            var close = issue.Names.Length > 0 && best <= Math.Max(1, plain.Length / 3);
            issue.Fix = close || !issue.CanAdd ? issue.Names.Length > 0 ? EnumFix.Sheet : EnumFix.Skip : EnumFix.Enum;
            return issue;
        }

        // chữ thường, bỏ khoảng trắng và gạch để so gần đúng
        static string Normalize(string s) => Regex.Replace(s.ToLowerInvariant(), @"[\s_\-]", "");

        // khoảng cách Levenshtein giữa hai chuỗi
        static int Distance(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++) cur[j] = Math.Min(Math.Min(cur[j - 1], prev[j]) + 1, prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                (prev, cur) = (cur, prev);
            }
            return prev[b.Length];
        }

        // ghi lên Google rồi sửa code enum; lỗi mạng thì dừng trước khi đụng code
        public static string Apply(SheetSource source, List<EnumIssue> issues)
        {
            var cells = new Dictionary<(SheetTab, int, int), string>();
            var adds = new Dictionary<Type, List<EnumIssue>>();
            foreach (var issue in issues)
            {
                if (issue.Fix == EnumFix.Skip || (issue.Fix == EnumFix.Enum && !issue.CanAdd)) continue;
                if (issue.Fix == EnumFix.Enum)
                {
                    if (!adds.TryGetValue(issue.EnumType, out var list)) adds[issue.EnumType] = list = new List<EnumIssue>();
                    list.Add(issue);
                    if (!issue.RenameOnAdd) continue;
                }
                var replace = issue.Fix == EnumFix.Sheet ? issue.Names[issue.Pick] : issue.AddName;
                var pattern = new Regex($@"(^|[;,|])(\s*){Regex.Escape(issue.Value)}(?=\s*(?:[;,|]|$))", RegexOptions.IgnoreCase);
                foreach (var (tab, row, column) in issue.Cells)
                {
                    var key = (tab, row, column);
                    if (!cells.TryGetValue(key, out var text)) text = tab.Rows[row].Get(column);
                    cells[key] = pattern.Replace(text, m => m.Groups[1].Value + m.Groups[2].Value + replace);
                }
            }

            var report = new StringBuilder();
            if (cells.Count > 0)
            {
                var writes = new List<(string, int, int, string)>();
                foreach (var pair in cells) writes.Add((pair.Key.Item1.Name, pair.Key.Item2, pair.Key.Item3, pair.Value));
                GoogleSheetClient.WriteCells(source.SpreadsheetId, writes);
                foreach (var pair in cells)
                {
                    var (tab, row, column) = pair.Key;
                    var cellList = tab.Rows[row].Cells;
                    while (cellList.Count <= column) cellList.Add(string.Empty);
                    cellList[column] = pair.Value;
                }
                EditorUtility.SetDirty(source);
                AssetDatabase.SaveAssetIfDirty(source);
                report.AppendLine($"Đã sửa {cells.Count} ô trên Google Sheet.");
            }

            foreach (var pair in adds)
            {
                var names = pair.Value.ConvertAll(i => i.AddName);
                AddMembers(pair.Value[0].File, pair.Key, names);
                report.AppendLine($"Thêm vào {pair.Key.Name}: {string.Join(", ", names)}");
            }
            if (adds.Count > 0)
            {
                AssetDatabase.Refresh();
                report.AppendLine("\nChờ Unity biên dịch xong rồi bấm Asset để đổ lại dữ liệu.");
            }
            return report.Length > 0 ? report.ToString() : "Không có gì để sửa.";
        }

        // tìm file .cs khai báo enum trong Assets và package nhúng hoặc local
        static string FindEnumFile(Type enumType)
        {
            var decl = Declaration(enumType.Name);
            var ns = enumType.Namespace;
            var roots = new List<string> { Path.GetFullPath("Assets") };
            foreach (var p in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
                if (p.source == PackageSource.Embedded || p.source == PackageSource.Local) roots.Add(p.resolvedPath);

            string fallback = null;
            foreach (var root in roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
                {
                    var text = File.ReadAllText(path);
                    if (!text.Contains(enumType.Name) || !decl.IsMatch(text)) continue;
                    var nsMatch = ns == null ? !text.Contains("namespace ") : Regex.IsMatch(text, $@"\bnamespace\s+{Regex.Escape(ns)}\s*[{{;]");
                    if (nsMatch) return path;
                    fallback ??= path;
                }
            }
            return fallback;
        }

        // regex dòng khai báo enum tới dấu {
        static Regex Declaration(string name) => new($@"\benum\s+{Regex.Escape(name)}\b(\s*:\s*[\w.]+)?\s*\{{");

        // chèn thành viên mới vào cuối enum, giữ thụt lề, dấu phẩy và kiểu xuống dòng của file
        static void AddMembers(string path, Type enumType, List<string> names)
        {
            var bytes = File.ReadAllBytes(path);
            var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            var text = File.ReadAllText(path);
            var match = Declaration(enumType.Name).Match(text);
            if (!match.Success) throw new Exception($"không thấy khai báo enum {enumType.Name} trong {path}");
            var open = match.Index + match.Length;
            var close = text.IndexOf('}', open);
            var body = text.Substring(open, close - open);
            var plain = StripComments(body);
            var nl = text.Contains("\r\n") ? "\r\n" : "\n";

            var isFlags = enumType.IsDefined(typeof(FlagsAttribute), false);
            var members = new List<string>();
            var next = NextValue(enumType, isFlags);
            foreach (var name in names)
            {
                members.Add(plain.Contains("=") || isFlags ? $"{name} = {next}" : name);
                next = isFlags ? next << 1 : next + 1;
            }

            var last = plain.TrimEnd().Length - 1;
            var trailing = last >= 0 && plain[last] == ',';
            string newBody;
            if (!body.Contains("\n"))
                newBody = last < 0 ? $" {string.Join(", ", members)} " : body.Substring(0, last + 1) + (trailing ? " " : ", ") + string.Join(", ", members) + body.Substring(last + 1);
            else
            {
                var indent = MemberIndent(body, text, open);
                var sb = new StringBuilder(body);
                var at = 0;
                if (last >= 0)
                {
                    if (!trailing) sb.Insert(last + 1, ",");
                    var eol = sb.ToString().IndexOfAny(new[] { '\r', '\n' }, last + 1);
                    at = eol < 0 ? sb.Length : eol;
                }
                sb.Insert(at, nl + indent + string.Join("," + nl + indent, members) + (trailing ? "," : ""));
                newBody = sb.ToString();
            }
            File.WriteAllText(path, text.Substring(0, open) + newBody + text.Substring(close), new UTF8Encoding(bom));
        }

        // giá trị kế tiếp: lớn nhất cộng 1, enum Flags lấy luỹ thừa 2 kế tiếp
        static long NextValue(Type enumType, bool isFlags)
        {
            long max = -1;
            foreach (var v in Enum.GetValues(enumType)) max = Math.Max(max, Convert.ToInt64(v));
            if (!isFlags) return max + 1;
            long p = 1;
            while (p <= max) p <<= 1;
            return p;
        }

        // thụt lề của thành viên đầu tiên, enum rỗng thì lấy dòng khai báo cộng 4 dấu cách
        static string MemberIndent(string body, string text, int open)
        {
            foreach (var line in body.Split('\n'))
            {
                var t = line.TrimEnd('\r');
                if (t.Trim().Length > 0 && !t.TrimStart().StartsWith("//")) return t.Substring(0, t.Length - t.TrimStart().Length);
            }
            var start = text.LastIndexOf('\n', Math.Max(0, open - 1)) + 1;
            var head = text.Substring(start, open - start);
            return head.Substring(0, head.Length - head.TrimStart().Length) + "    ";
        }

        // thay comment bằng dấu cách, giữ nguyên độ dài để chỉ số khớp với chuỗi gốc
        static string StripComments(string s)
        {
            var c = s.ToCharArray();
            for (int i = 0; i < c.Length - 1; i++)
            {
                if (c[i] == '/' && c[i + 1] == '/')
                    while (i < c.Length && c[i] != '\n' && c[i] != '\r') c[i++] = ' ';
                else if (c[i] == '/' && c[i + 1] == '*')
                {
                    var end = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    end = end < 0 ? c.Length : end + 2;
                    for (; i < end; i++) if (c[i] != '\n' && c[i] != '\r') c[i] = ' ';
                    i--;
                }
            }
            return new string(c);
        }

        // đổi chỉ số cột 0 thành chữ A, B, ..., AA
        public static string ColumnName(int index)
        {
            var name = string.Empty;
            for (index++; index > 0; index = (index - 1) / 26) name = (char)('A' + (index - 1) % 26) + name;
            return name;
        }
    }
}
