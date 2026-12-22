using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public enum SheetTypeGroup { Number, Text, Unity, Asset }

    public sealed class SheetType
    {
        public readonly string[] Prefixes;
        public readonly string TypeName;
        public readonly SheetTypeGroup Group;
        public readonly string Example;
        public readonly string Note;
        public readonly bool Composite;
        readonly Type type;
        readonly Func<string, object> parse;

        public Type Type => type ?? SheetTypes.FindType(TypeName);
        public bool IsAsset => Group == SheetTypeGroup.Asset;

        // khai báo một kiểu giá trị dùng được trên sheet
        public SheetType(string[] prefixes, Type type, string typeName, SheetTypeGroup group, string example, string note, Func<string, object> parse, bool composite = false)
        {
            Prefixes = prefixes;
            this.type = type;
            TypeName = typeName;
            Group = group;
            Example = example;
            Note = note;
            this.parse = parse;
            Composite = composite;
        }

        // đổi chuỗi trong ô thành giá trị, asset thì tìm theo tên
        public object Parse(string cell, SheetParseContext context)
        {
            if (IsAsset) return context.FindAsset(cell, Type);
            try { return parse(cell); }
            catch (OverflowException e) { throw new FormatException($"'{cell}' vượt giới hạn {TypeName}: {e.Message}"); }
            catch (FormatException e) when (e.Message.StartsWith("Input string")) { throw new FormatException($"'{cell}' không phải {TypeName} (ví dụ đúng: {Example})"); }
        }
    }

    public static class SheetTypes
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static Dictionary<string, SheetType> byPrefix;
        static Dictionary<string, Type> typeCache;

        public static readonly SheetType[] All =
        {
            new(new[] { "n", "int" }, typeof(int), "int", SheetTypeGroup.Number, "12", "Số nguyên 32 bit", s => (int)Integer(s, int.MinValue, int.MaxValue)),
            new(new[] { "l", "long" }, typeof(long), "long", SheetTypeGroup.Number, "9000000000", "Số nguyên 64 bit", s => Integer(s, long.MinValue, long.MaxValue)),
            new(new[] { "u", "uint" }, typeof(uint), "uint", SheetTypeGroup.Number, "12", "Số nguyên không âm 32 bit", s => (uint)Integer(s, uint.MinValue, uint.MaxValue)),
            new(new[] { "ul", "ulong" }, typeof(ulong), "ulong", SheetTypeGroup.Number, "12", "Số nguyên không âm 64 bit", s => ulong.Parse(s.Trim(), NumberStyles.Integer, Inv)),
            new(new[] { "sh", "short" }, typeof(short), "short", SheetTypeGroup.Number, "300", "Số nguyên 16 bit", s => (short)Integer(s, short.MinValue, short.MaxValue)),
            new(new[] { "ush", "ushort" }, typeof(ushort), "ushort", SheetTypeGroup.Number, "300", "Số nguyên không âm 16 bit", s => (ushort)Integer(s, ushort.MinValue, ushort.MaxValue)),
            new(new[] { "by", "byte" }, typeof(byte), "byte", SheetTypeGroup.Number, "255", "Số nguyên 0..255", s => (byte)Integer(s, byte.MinValue, byte.MaxValue)),
            new(new[] { "sb", "sbyte" }, typeof(sbyte), "sbyte", SheetTypeGroup.Number, "-5", "Số nguyên -128..127", s => (sbyte)Integer(s, sbyte.MinValue, sbyte.MaxValue)),
            new(new[] { "f", "float" }, typeof(float), "float", SheetTypeGroup.Number, "1.5", "Số thực, dấu chấm thập phân", s => float.Parse(s.Trim(), NumberStyles.Float, Inv)),
            new(new[] { "d", "double" }, typeof(double), "double", SheetTypeGroup.Number, "0.125", "Số thực độ chính xác kép", s => double.Parse(s.Trim(), NumberStyles.Float, Inv)),
            new(new[] { "b", "bool" }, typeof(bool), "bool", SheetTypeGroup.Text, "true", "true/false, 1/0, yes/no, x", s => Bool(s)),
            new(new[] { "s", "string" }, typeof(string), "string", SheetTypeGroup.Text, "Kiếm gỗ", "Chuỗi, giữ nguyên nội dung ô", s => s),
            new(new[] { "c", "char" }, typeof(char), "char", SheetTypeGroup.Text, "A", "Một ký tự (lấy ký tự đầu)", s => s.Length > 0 ? s[0] : '\0'),
            new(new[] { "v2", "vector2" }, typeof(Vector2), "Vector2", SheetTypeGroup.Unity, "1,2", "x,y", s => (Vector2)Vec(s, 2), true),
            new(new[] { "v3", "vector3" }, typeof(Vector3), "Vector3", SheetTypeGroup.Unity, "1,2,3", "x,y,z", s => (Vector3)Vec(s, 3), true),
            new(new[] { "v4", "vector4" }, typeof(Vector4), "Vector4", SheetTypeGroup.Unity, "1,2,3,4", "x,y,z,w", s => Vec(s, 4), true),
            new(new[] { "v2i", "vector2int" }, typeof(Vector2Int), "Vector2Int", SheetTypeGroup.Unity, "3,4", "x,y số nguyên", s => Vector2Int.RoundToInt(Vec(s, 2)), true),
            new(new[] { "v3i", "vector3int" }, typeof(Vector3Int), "Vector3Int", SheetTypeGroup.Unity, "3,4,5", "x,y,z số nguyên", s => Vector3Int.RoundToInt(Vec(s, 3)), true),
            new(new[] { "q", "quaternion" }, typeof(Quaternion), "Quaternion", SheetTypeGroup.Unity, "0,90,0", "Góc Euler x,y,z (hoặc x,y,z,w)", s => Rotation(s), true),
            new(new[] { "col", "color" }, typeof(Color), "Color", SheetTypeGroup.Unity, "#FF8800", "#RRGGBB[AA], tên màu, hoặc r,g,b[,a] (0..1 hoặc 0..255)", s => ToColor(s), true),
            new(new[] { "rect" }, typeof(Rect), "Rect", SheetTypeGroup.Unity, "0,0,100,50", "x,y,width,height", s => ToRect(Vec(s, 4)), true),
            new(new[] { "sp", "sprite" }, typeof(Sprite), "Sprite", SheetTypeGroup.Asset, "icon_sword", "Tên sprite, tìm trong Sprite Folder", null),
            new(new[] { "tex", "texture" }, typeof(Texture2D), "Texture2D", SheetTypeGroup.Asset, "bg_forest", "Tên texture, tìm trong Asset Folder tìm kiếm", null),
            new(new[] { "pref", "prefab" }, typeof(GameObject), "GameObject", SheetTypeGroup.Asset, "Enemy_Slime", "Tên prefab, tìm trong Prefab Folder", null),
            new(new[] { "au", "audio" }, typeof(AudioClip), "AudioClip", SheetTypeGroup.Asset, "sfx_hit", "Tên AudioClip", null),
            new(new[] { "mat", "material" }, typeof(Material), "Material", SheetTypeGroup.Asset, "M_Gold", "Tên Material", null),
            new(new[] { "skeDat" }, null, "Spine.Unity.SkeletonDataAsset", SheetTypeGroup.Asset, "hero_SkeletonData", "SkeletonDataAsset (cần cài Spine)", null),
            new(new[] { "spine" }, null, "Spine.Unity.SkeletonAnimation", SheetTypeGroup.Asset, "Hero", "Prefab có SkeletonAnimation (cần cài Spine)", null),
        };

        // tìm kiểu theo tiền tố, không phân biệt hoa thường
        public static SheetType Find(string prefix)
        {
            if (byPrefix == null)
            {
                byPrefix = new Dictionary<string, SheetType>(StringComparer.OrdinalIgnoreCase);
                foreach (var t in All)
                    foreach (var p in t.Prefixes) byPrefix[p] = t;
            }
            return byPrefix.TryGetValue(prefix.Trim(), out var type) ? type : null;
        }

        // tìm Type theo tên đầy đủ hoặc tên ngắn trong mọi assembly đã nạp
        public static Type FindType(string name)
        {
            typeCache ??= new Dictionary<string, Type>();
            if (typeCache.TryGetValue(name, out var cached)) return cached;
            Type found = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                found = asm.GetType(name);
                if (found != null) break;
            }
            if (found == null && !name.Contains("."))
            {
                foreach (var t in TypeCache.GetTypesDerivedFrom<object>())
                {
                    if (t.Name != name || t.IsGenericTypeDefinition) continue;
                    found = t;
                    break;
                }
            }
            typeCache[name] = found;
            return found;
        }

        // tìm enum theo tên ngắn hoặc tên đầy đủ, thêm @Assembly để chọn khi trùng tên; báo lỗi khi vẫn trùng
        public static Type FindEnum(string name, out string error) => FindEnum(name, null, out error, out _, out _);

        // như trên, khi trùng tên thì tự chọn: enum có tên đầy đủ đúng bằng chữ trên header, rồi enum nằm trong scriptAssembly;
        // rivals là mọi enum trùng tên và rule là lý do khi phải tự chọn, null khi không trùng
        public static Type FindEnum(string name, string scriptAssembly, out string error, out List<Type> rivals, out string rule)
        {
            error = null;
            rivals = null;
            rule = null;
            name = name.Trim();
            string assembly = null;
            var at = name.IndexOf('@');
            if (at >= 0)
            {
                assembly = name.Substring(at + 1).Trim();
                name = name.Substring(0, at).Trim();
            }
            var matches = new List<Type>();
            foreach (var t in TypeCache.GetTypesDerivedFrom<Enum>())
            {
                if (t.IsGenericType) continue;
                if (assembly != null && t.Assembly.GetName().Name != assembly) continue;
                var full = t.FullName?.Replace('+', '.');
                if (t.Name == name || full == name) matches.Add(t);
            }
            if (matches.Count == 1) return matches[0];
            if (matches.Count > 1)
            {
                var exact = matches.FindAll(t => t.FullName?.Replace('+', '.') == name);
                var pool = exact.Count > 0 ? exact : matches;
                // header đã ghi @Assembly là chọn hẳn, không coi là tự chọn nên không bị kiểm tra lại bằng dữ liệu
                if (exact.Count == 1)
                {
                    if (assembly == null) rivals = matches;
                    rule = assembly == null ? "đúng tên đầy đủ trên header" : null;
                    return exact[0];
                }
                var inScript = scriptAssembly == null ? null : pool.FindAll(t => t.Assembly.GetName().Name == scriptAssembly);
                if (inScript?.Count == 1)
                {
                    if (assembly != null) return inScript[0];
                    rivals = matches;
                    rule = $"cùng assembly với script sinh ra ({scriptAssembly})";
                    return inScript[0];
                }
            }
            var where = assembly != null ? $" trong assembly {assembly}" : "";
            if (matches.Count == 0) error = $"không tìm thấy enum '{name}'{where}";
            else error = $"có {matches.Count} enum tên '{name}'{where}, bấm Sửa để chọn";
            return null;
        }

        // tên ngắn nhất đọc lại đúng enum này: tên ngắn, tên đầy đủ, rồi kèm @Assembly
        public static string EnumHeaderName(Type type)
        {
            var full = type.FullName.Replace('+', '.');
            foreach (var name in new[] { type.Name, full, $"{full}@{type.Assembly.GetName().Name}" })
                if (FindEnum(name, out _) == type) return name;
            return null;
        }

        // xoá cache kiểu sau khi biên dịch lại
        public static void ClearCache() => typeCache = null;

        // tên kiểu dùng trong code sinh ra
        public static string CodeName(Type type)
        {
            if (type == null) return "object";
            if (type.IsGenericType)
            {
                var def = type.GetGenericTypeDefinition();
                var args = type.GetGenericArguments();
                var name = def == typeof(List<>) ? "List" : def.FullName.Substring(0, def.FullName.IndexOf('`'));
                var parts = new string[args.Length];
                for (int i = 0; i < args.Length; i++) parts[i] = CodeName(args[i]);
                return $"{name}<{string.Join(", ", parts)}>";
            }
            if (type.IsArray) return CodeName(type.GetElementType()) + "[]";
            if (type.Namespace == "UnityEngine") return type.Name;
            foreach (var t in All)
                if (t.Group != SheetTypeGroup.Asset && t.Type == type) return t.TypeName;
            return "global::" + type.FullName.Replace('+', '.');
        }

        // đọc số nguyên, chấp nhận dạng 5.0 do sheet trả về
        static long Integer(string s, long min, long max)
        {
            s = s.Trim();
            if (!long.TryParse(s, NumberStyles.Integer, Inv, out var v))
            {
                var d = double.Parse(s, NumberStyles.Float, Inv);
                if (Math.Abs(d - Math.Round(d)) > 1e-9) throw new FormatException($"'{s}' không phải số nguyên");
                v = (long)Math.Round(d);
            }
            if (v < min || v > max) throw new OverflowException($"{v} ngoài khoảng {min}..{max}");
            return v;
        }

        // đọc bool từ nhiều cách viết
        static bool Bool(string s)
        {
            switch (s.Trim().ToLowerInvariant())
            {
                case "true": case "1": case "yes": case "y": case "x": case "v": case "có": return true;
                case "false": case "0": case "no": case "n": case "": case "không": return false;
            }
            throw new FormatException($"'{s}' không phải bool (true/false, 1/0, yes/no)");
        }

        // tách chuỗi "a,b,c" thành mảng float đúng số phần tử
        static float[] Floats(string s, int count)
        {
            var parts = s.Split(',');
            if (parts.Length != count) throw new FormatException($"cần {count} số cách nhau dấu phẩy, nhận '{s}'");
            var v = new float[count];
            for (int i = 0; i < count; i++) v[i] = float.Parse(parts[i].Trim(), NumberStyles.Float, Inv);
            return v;
        }

        // đọc 2-4 số thành Vector4, phần thiếu bằng 0
        static Vector4 Vec(string s, int count)
        {
            var v = Floats(s, count);
            return new Vector4(v[0], v[1], count > 2 ? v[2] : 0f, count > 3 ? v[3] : 0f);
        }

        // đổi x,y,width,height thành Rect
        static Rect ToRect(Vector4 v) => new(v.x, v.y, v.z, v.w);

        // đọc góc quay từ euler hoặc 4 thành phần
        static Quaternion Rotation(string s)
        {
            if (s.Split(',').Length == 4)
            {
                var q = Floats(s, 4);
                return new Quaternion(q[0], q[1], q[2], q[3]);
            }
            var e = Floats(s, 3);
            return Quaternion.Euler(e[0], e[1], e[2]);
        }

        // đọc màu từ mã hex, tên màu hoặc dãy số
        static Color ToColor(string s)
        {
            s = s.Trim();
            if (ColorUtility.TryParseHtmlString(s, out var c)) return c;
            if (!s.Contains(",") && ColorUtility.TryParseHtmlString("#" + s, out c)) return c;
            var parts = s.Split(',');
            if (parts.Length != 3 && parts.Length != 4) throw new FormatException($"màu không hợp lệ '{s}'");
            var v = Floats(s, parts.Length);
            var scale = Array.Exists(v, x => x > 1f) ? 1f / 255f : 1f;
            return new Color(v[0] * scale, v[1] * scale, v[2] * scale, parts.Length == 4 ? v[3] * scale : 1f);
        }
    }
}
