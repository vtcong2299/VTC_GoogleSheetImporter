using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public enum SheetContainer { None, List, Array }

    public sealed class SheetColumn
    {
        static readonly Regex Identifier = new(@"^[A-Za-z_][A-Za-z0-9_]*$");

        public int Index;
        public string Header;
        public string Field;
        public string Error;
        public SheetContainer Container;
        public SheetType Element;
        public Type EnumType;
        public SheetType PairKey;
        public SheetType PairValue;
        public string AutoRule;
        public List<(Type Type, int Matched)> Rivals;
        public int ValueCount;

        public bool Valid => Error == null;
        public bool IsPair => PairKey != null;
        public bool Composite => Element != null && Element.Composite;

        public Type ElementType
        {
            get
            {
                if (EnumType != null) return EnumType;
                if (IsPair) return typeof(SheetPair<,>).MakeGenericType(PairKey.Type, PairValue.Type);
                return Element?.Type;
            }
        }

        public Type FieldType
        {
            get
            {
                var e = ElementType;
                if (e == null) return null;
                return Container switch
                {
                    SheetContainer.List => typeof(List<>).MakeGenericType(e),
                    SheetContainer.Array => e.MakeArrayType(),
                    _ => e
                };
            }
        }

        public string Describe => Valid ? SheetTypes.CodeName(FieldType) : Error;

        // đọc một ô header, trả null với cột trống hoặc cột ghi chú bắt đầu bằng #; scriptAssembly dùng để tự chọn enum trùng tên
        public static SheetColumn Parse(string header, int index, string scriptAssembly = null)
        {
            header = header?.Trim();
            if (string.IsNullOrEmpty(header) || header.StartsWith("#")) return null;
            var col = new SheetColumn { Header = header, Index = index };
            var cut = header.IndexOf('_');
            if (cut <= 0 || cut == header.Length - 1) return col.Fail("header phải có dạng kieu_TenField, ví dụ n_Id");

            var typePart = header.Substring(0, cut).Trim();
            var namePart = header.Substring(cut + 1).Trim();
            var lower = typePart.ToLowerInvariant();
            foreach (var (prefix, container) in new[] { ("li.", SheetContainer.List), ("list.", SheetContainer.List), ("ar.", SheetContainer.Array), ("array.", SheetContainer.Array) })
            {
                if (!lower.StartsWith(prefix)) continue;
                col.Container = container;
                typePart = typePart.Substring(prefix.Length);
                lower = typePart.ToLowerInvariant();
                break;
            }

            var colon = namePart.IndexOf(':');
            if (colon >= 0)
            {
                var enumName = namePart.Substring(colon + 1);
                namePart = namePart.Substring(0, colon).Trim();
                if (lower != "s" && lower != "e" && lower != "enum") return col.Fail($"kiểu enum phải viết s_{namePart}:{enumName} hoặc e_{namePart}:{enumName}");
                col.EnumType = SheetTypes.FindEnum(enumName, scriptAssembly, out var enumError, out var rivals, out col.AutoRule);
                if (enumError != null) return col.Fail(enumError);
                if (rivals != null) col.Rivals = rivals.ConvertAll(t => (t, 0));
            }
            else if (lower.StartsWith("p<") && lower.EndsWith(">"))
            {
                var inside = typePart.Substring(2, typePart.Length - 3).Split(',');
                if (inside.Length != 2) return col.Fail("pair phải có dạng p<kieuKey,kieuValue>, ví dụ p<n,s>_Reward");
                col.PairKey = SheetTypes.Find(inside[0]);
                col.PairValue = SheetTypes.Find(inside[1]);
                if (col.PairKey == null || col.PairValue == null) return col.Fail($"kiểu trong pair không hợp lệ: {typePart}");
                if (col.PairKey.Composite || col.PairValue.Composite) return col.Fail("key và value của pair phải là kiểu đơn (số, chuỗi, bool, asset)");
            }
            else
            {
                col.Element = SheetTypes.Find(typePart);
                if (col.Element == null) return col.Fail($"không biết kiểu '{typePart}', xem tab Hướng dẫn");
                if (col.Element.Type == null) return col.Fail($"không tìm thấy kiểu {col.Element.TypeName} trong project");
            }

            if (!Identifier.IsMatch(namePart)) return col.Fail($"tên field '{namePart}' không hợp lệ (chỉ chữ, số, _, không bắt đầu bằng số)");
            col.Field = namePart;
            return col;
        }

        // đọc cả dòng header, báo lỗi field trùng tên
        public static List<SheetColumn> ParseRow(IReadOnlyList<string> headers, string scriptAssembly = null)
        {
            var list = new List<SheetColumn>();
            var names = new HashSet<string>();
            for (int i = 0; i < headers.Count; i++)
            {
                var col = Parse(headers[i], i, scriptAssembly);
                if (col == null) continue;
                if (col.Valid && !names.Add(col.Field)) col.Fail($"field '{col.Field}' bị trùng");
                list.Add(col);
            }
            return list;
        }

        // đọc header của tab, enum trùng tên chỉ được tự chọn khi đọc được hết giá trị trong cột và không enum nào đọc được nhiều hơn
        public static List<SheetColumn> ParseTab(SheetTab tab, string scriptAssembly)
        {
            var columns = ParseRow(tab.Header.Cells, scriptAssembly);
            foreach (var col in columns)
            {
                if (col.Rivals == null || !col.Valid) continue;
                var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int r = 2; r < tab.Rows.Count; r++)
                {
                    var row = tab.Rows[r];
                    if (row.Get(0).TrimStart().StartsWith("#")) continue;
                    foreach (var part in row.Get(col.Index).Split(EnumCheck.Separators))
                        if (part.Trim().Length > 0) values.Add(part.Trim());
                }
                col.ValueCount = values.Count;
                var best = 0;
                var picked = 0;
                for (int i = 0; i < col.Rivals.Count; i++)
                {
                    var matched = 0;
                    foreach (var v in values)
                        if (EnumCheck.Matches(col.Rivals[i].Type, v)) matched++;
                    col.Rivals[i] = (col.Rivals[i].Type, matched);
                    if (col.Rivals[i].Type == col.EnumType) picked = matched;
                    else best = Math.Max(best, matched);
                }
                if (picked == values.Count && best <= picked) continue;
                var name = col.EnumType.FullName.Replace('+', '.');
                col.EnumType = null;
                col.AutoRule = null;
                col.Fail($"có {col.Rivals.Count} enum tên '{name.Substring(name.LastIndexOf('.') + 1)}', enum tự chọn ({name}) chỉ đọc được {picked}/{values.Count} giá trị, bấm Sửa để chọn");
            }
            return columns;
        }

        // đổi nội dung ô thành giá trị đúng kiểu của field
        public object ParseCell(string cell, SheetParseContext context)
        {
            cell ??= string.Empty;
            if (Container == SheetContainer.None) return ParseElement(cell, context);

            var parts = SplitList(cell);
            var type = ElementType;
            if (Container == SheetContainer.Array)
            {
                var array = Array.CreateInstance(type, parts.Count);
                for (int i = 0; i < parts.Count; i++) array.SetValue(ParseElement(parts[i], context), i);
                return array;
            }
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(type));
            foreach (var part in parts) list.Add(ParseElement(part, context));
            return list;
        }

        // tách ô danh sách: ưu tiên dấu ; rồi mới tới dấu phẩy
        List<string> SplitList(string cell)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(cell)) return result;
            var separator = cell.Contains(";") ? ';' : Composite ? '\n' : ',';
            foreach (var part in cell.Split(separator))
                if (!string.IsNullOrWhiteSpace(part)) result.Add(part.Trim());
            return result;
        }

        // đổi một phần tử thành giá trị
        object ParseElement(string text, SheetParseContext context)
        {
            if (EnumType != null) return ParseEnum(text);
            if (!IsPair)
            {
                if (string.IsNullOrWhiteSpace(text) && Element.Type != typeof(string) && !Element.IsAsset) return Default(Element.Type);
                return Element.Parse(Element.Type == typeof(string) ? text : text.Trim(), context);
            }
            var cut = text.IndexOf(':');
            if (cut < 0) throw new FormatException($"pair cần dạng key:value, nhận '{text}'");
            var key = PairKey.Parse(text.Substring(0, cut).Trim(), context);
            var value = PairValue.Parse(text.Substring(cut + 1).Trim(), context);
            return Activator.CreateInstance(ElementType, key, value);
        }

        // đọc enum theo tên hoặc số, enum Flags ghép bằng dấu |
        object ParseEnum(string text)
        {
            text = text.Trim();
            if (text.Length == 0) return Activator.CreateInstance(EnumType);
            try { return Enum.Parse(EnumType, text.Replace('|', ','), true); }
            catch (ArgumentException) { throw new FormatException($"'{text}' không có trong enum {EnumType.Name}"); }
        }

        // giá trị mặc định của kiểu
        static object Default(Type type) => type.IsValueType ? Activator.CreateInstance(type) : null;

        // ghi lỗi và trả lại chính cột này
        SheetColumn Fail(string error)
        {
            Error = error;
            return this;
        }
    }

    public sealed class SheetParseContext
    {
        readonly SheetSource source;
        readonly Dictionary<(string, Type), UnityEngine.Object> cache = new();
        public readonly List<string> Warnings = new();

        // gắn ngữ cảnh tìm asset theo cấu hình sheet
        public SheetParseContext(SheetSource source) => this.source = source;

        // tìm asset theo tên hoặc đường dẫn, cache kết quả
        public UnityEngine.Object FindAsset(string name, Type type)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name) || type == null) return null;
            if (cache.TryGetValue((name, type), out var hit)) return hit;

            var found = Search(name, type);
            if (!found)
            {
                if (type == typeof(Sprite) && source.DefaultSprite) found = source.DefaultSprite;
                Warnings.Add($"không tìm thấy {type.Name} '{name}'" + (found ? ", dùng Default Sprite" : ""));
            }
            cache[(name, type)] = found;
            return found;
        }

        // tìm asset trong thư mục ứng với loại asset
        UnityEngine.Object Search(string name, Type type)
        {
            var isComponent = typeof(Component).IsAssignableFrom(type);
            var loadType = isComponent ? typeof(GameObject) : type;
            if (name.StartsWith("Assets/")) return Pick(AssetDatabase.LoadAllAssetsAtPath(name), System.IO.Path.GetFileNameWithoutExtension(name), loadType, type);

            var folder = type == typeof(Sprite) || type == typeof(Texture2D) ? source.SpriteFolder : loadType == typeof(GameObject) ? source.PrefabFolder : source.SearchFolder;
            var folders = AssetDatabase.IsValidFolder(folder) ? new[] { folder } : new[] { "Assets" };
            var filter = loadType == typeof(GameObject) ? "t:Prefab" : $"t:{loadType.Name}";
            foreach (var guid in AssetDatabase.FindAssets($"{name} {filter}", folders))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var pick = Pick(AssetDatabase.LoadAllAssetsAtPath(path), name, loadType, type);
                if (pick) return pick;
            }
            return null;
        }

        // chọn đúng asset con trùng tên và kiểu
        static UnityEngine.Object Pick(UnityEngine.Object[] assets, string name, Type loadType, Type type)
        {
            foreach (var asset in assets)
            {
                if (!asset || asset.name != name || !loadType.IsInstanceOfType(asset)) continue;
                if (asset is GameObject go && typeof(Component).IsAssignableFrom(type)) return go.GetComponent(type);
                return asset;
            }
            return null;
        }
    }
}
