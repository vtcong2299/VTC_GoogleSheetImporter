using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    // danh sách enum public trong code của project (Assets), có ô tìm kiếm
    class EnumDropdown : AdvancedDropdown
    {
        readonly Action<string> onPick;

        // nhận hàm gọi khi chọn, trả tên dùng được trong header
        public EnumDropdown(Action<string> onPick) : base(new AdvancedDropdownState())
        {
            this.onPick = onPick;
            minimumSize = new Vector2(260, 320);
        }

        // dựng danh sách theo tên
        protected override AdvancedDropdownItem BuildRoot()
        {
            var root = new AdvancedDropdownItem("Enum trong project");
            foreach (var name in ProjectEnums()) root.AddChild(new AdvancedDropdownItem(name));
            if (!root.children.Any()) root.AddChild(new AdvancedDropdownItem("Chưa có enum nào, gõ tên vào ô bên cạnh") { enabled = false });
            return root;
        }

        // trả tên enum vừa chọn
        protected override void ItemSelected(AdvancedDropdownItem item) => onPick(item.name);

        // tên các assembly có code nằm trong Assets
        public static HashSet<string> ProjectAssemblies() => new(CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies)
            .Where(a => a.sourceFiles.Any(f => f.StartsWith("Assets/"))).Select(a => a.name));

        // tên ngắn, hoặc kèm namespace khi trùng tên với enum khác
        public static List<string> ProjectEnums()
        {
            var assemblies = ProjectAssemblies();
            var all = TypeCache.GetTypesDerivedFrom<Enum>().Where(t => !t.IsGenericType).ToList();
            var counts = all.GroupBy(t => t.Name).ToDictionary(g => g.Key, g => g.Count());
            return all.Where(t => t.IsVisible && assemblies.Contains(t.Assembly.GetName().Name))
                .Select(t => counts[t.Name] == 1 ? t.Name : t.FullName.Replace('+', '.'))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}
