using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow
    {
        bool scrollToEnd;
        SheetTab nameTab;

        // thêm tab mới chỉ có trong tool, có sẵn ô A1, hai cột mẫu và một dòng trống để sửa tiếp trên lưới
        void AddTab(SheetSource s)
        {
            if (editing) CommitCell(s);
            var name = "NewTab";
            for (int i = 2; TabNameTaken(s, name, null); i++) name = $"NewTab{i}";
            Undo.RecordObject(s, "Thêm tab");
            // chưa từng đọc danh sách trên Google thì coi các tab đang có là đã lên Google, chỉ tab mới là của tool
            if (!s.RemoteKnown)
            {
                s.SetRemoteTabs(s.Tabs.ConvertAll(t => t.Name));
                s.RemoteCheckedAt = null;
            }
            var tab = new SheetTab { Name = name };
            tab.Rows.Add(new SheetRow { Cells = { name } });
            tab.Rows.Add(new SheetRow { Cells = { "n_Id", "s_Name" } });
            tab.Rows.Add(new SheetRow { Cells = { string.Empty, string.Empty } });
            s.Tabs.Add(tab);
            SelectTab(s, s.Tabs.Count - 1);
            detail = Detail.Data;
            tabsScroll.y = float.MaxValue;
            SaveTabs(s);
            GUIUtility.ExitGUI();
        }

        // tên tab đã dùng trong tool hoặc trên Google, không phân biệt hoa thường như Google
        static bool TabNameTaken(SheetSource s, string name, SheetTab except)
        {
            return s.Tabs.Exists(t => t != except && string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))
                   || s.RemoteTabs.Exists(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        }

        // lưu asset và tính lại trạng thái sau khi đổi cấu trúc tab
        void SaveTabs(SheetSource s)
        {
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssetIfDirty(s);
            infos.Clear();
            Repaint();
        }

        // thanh sửa cấu trúc, chỉ hiện với tab chưa có trên Google: tên, dòng, cột, xoá, tạo trên Google
        void DrawLocalTabBar(SheetSource s, SheetTab tab)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12);
                GUILayout.Label("Tên tab", GUILayout.Width(50));
                EditorGUI.BeginChangeCheck();
                var name = EditorGUILayout.DelayedTextField(tab.Name, ui.Field, GUILayout.MinWidth(80), GUILayout.MaxWidth(240));
                // bấm sang tab khác khi đang gõ thì Unity trả chữ vừa gõ cho ô của tab mới, nên đổi tên tab đã vẽ lần trước
                if (EditorGUI.EndChangeCheck() && nameTab != null && s.Tabs.Contains(nameTab)) RenameTab(s, nameTab, name.Trim());
                if (Event.current.type == EventType.Repaint) nameTab = tab;
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(s.SpreadsheetId)))
                    if (Primary(new GUIContent("Tạo tab này trên Google", "Tab chỉ có trong tool, bấm để tạo tab cùng tên với toàn bộ nội dung trên Google Sheet"))) CreateRemoteTab(s, tab);
                GUILayout.Space(10);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12);
                if (Small(new GUIContent("+ Dòng", "Thêm dòng trống ở cuối"))) AddRow(s, tab);
                if (Small(new GUIContent("+ Cột", "Chọn kiểu rồi sửa tên field ngay trên header"))) ColumnMenu(s, tab);
                var content = new GUIContent("+ Cột enum", "Chọn enum có trong code của project. Enum khác thì gõ s_Ten:TenEnum vào header");
                var rect = GUILayoutUtility.GetRect(content, ui.Mini);
                if (GUI.Button(rect, content, ui.Mini)) new EnumDropdown(e => AddColumn(s, tab, "s_", e.Substring(e.LastIndexOf('.') + 1), ":" + e)).Show(rect);
                GUILayout.Space(8);
                var selected = selTab == tab;
                using (new EditorGUI.DisabledScope(!selected || selRow < 2 || selRow >= tab.Rows.Count))
                    if (Small(new GUIContent("Xoá dòng", "Xoá dòng của ô đang chọn"))) RemoveCells(s, tab, true);
                using (new EditorGUI.DisabledScope(!selected || selRow < 1 || selCol < 0))
                    if (Small(new GUIContent("Xoá cột", "Xoá cột của ô đang chọn"))) RemoveCells(s, tab, false);
                GUILayout.FlexibleSpace();
                if (Small(new GUIContent("Xoá tab", "Xoá tab này khỏi tool"))) RemoveTab(s, tab);
                GUILayout.Space(10);
            }
            GUILayout.Space(4);
        }

        // đổi tên tab, từ chối tên trống hoặc trùng
        void RenameTab(SheetSource s, SheetTab tab, string name)
        {
            if (name.Length == 0 || name == tab.Name) return;
            if (TabNameTaken(s, name, tab))
            {
                EditorUtility.DisplayDialog("Đổi tên tab", $"Đã có tab tên \"{name}\" trong tool hoặc trên Google.", "OK");
                GUIUtility.ExitGUI();
            }
            Undo.RecordObject(s, "Đổi tên tab");
            foreach (var e in s.Edits)
                if (e.Tab == tab.Name) e.Tab = name;
            tab.Name = name;
            SaveTabs(s);
        }

        // thêm dòng trống ở cuối và chọn ô đầu
        void AddRow(SheetSource s, SheetTab tab)
        {
            if (editing) CommitCell(s);
            Undo.RecordObject(s, "Thêm dòng");
            while (tab.Rows.Count < 2) tab.Rows.Add(new SheetRow());
            tab.Rows.Add(new SheetRow { Cells = tab.Header.Cells.ConvertAll(_ => string.Empty) });
            selTab = tab;
            selRow = tab.Rows.Count - 1;
            selCol = 0;
            detail = Detail.Data;
            gridScroll.y = tab.Rows.Count * RowHeight;
            SaveTabs(s);
            GUIUtility.ExitGUI();
        }

        // menu chọn kiểu cho cột mới: đơn, List hoặc mảng
        void ColumnMenu(SheetSource s, SheetTab tab)
        {
            var menu = new GenericMenu();
            foreach (var (group, container) in new[] { ("", ""), ("List/", "li."), ("Mảng/", "ar.") })
            {
                if (group == "List/") menu.AddSeparator("");
                foreach (var type in SheetTypes.All)
                {
                    var prefix = $"{container}{type.Prefixes[0]}_";
                    menu.AddItem(new GUIContent($"{group}{type.TypeName.Substring(type.TypeName.LastIndexOf('.') + 1)}   {prefix}"), false, () => AddColumn(s, tab, prefix, "Field", ""));
                }
            }
            menu.ShowAsContext();
        }

        // thêm cột ở cuối với tên field chưa dùng rồi mở ô header để sửa tên
        void AddColumn(SheetSource s, SheetTab tab, string prefix, string field, string suffix)
        {
            if (editing) CommitCell(s);
            Undo.RecordObject(s, "Thêm cột");
            while (tab.Rows.Count < 2) tab.Rows.Add(new SheetRow());
            var columns = SheetColumn.ParseRow(tab.Header.Cells);
            var name = field;
            for (int i = 2; columns.Exists(c => c.Field == name); i++) name = field + i;
            var index = 0;
            foreach (var row in tab.Rows) index = Mathf.Max(index, row.Cells.Count);
            while (tab.Header.Cells.Count < index) tab.Header.Cells.Add(string.Empty);
            tab.Header.Cells.Add(prefix + name + suffix);
            selTab = tab;
            selRow = 1;
            selCol = index;
            detail = Detail.Data;
            scrollToEnd = true;
            StartEdit(tab, 1, index);
            SaveTabs(s);
        }

        // xoá dòng hoặc cột của ô đang chọn, giữ ô A1; ô sửa cũ của tab bỏ vì vị trí đã lệch
        void RemoveCells(SheetSource s, SheetTab tab, bool row)
        {
            StopEdit();
            Undo.RecordObject(s, row ? "Xoá dòng" : "Xoá cột");
            if (row) tab.Rows.RemoveAt(selRow);
            else
                for (int r = 1; r < tab.Rows.Count; r++)
                    if (selCol < tab.Rows[r].Cells.Count) tab.Rows[r].Cells.RemoveAt(selCol);
            s.Edits.RemoveAll(e => e.Tab == tab.Name);
            selTab = null;
            SaveTabs(s);
            GUIUtility.ExitGUI();
        }

        // hỏi lại rồi xoá tab khỏi tool
        void RemoveTab(SheetSource s, SheetTab tab)
        {
            if (!EditorUtility.DisplayDialog("Xoá tab", $"Xoá tab \"{tab.Name}\" khỏi tool? Tab này chưa có trên Google.\nScript và asset đã sinh vẫn giữ nguyên.", "Xoá", "Huỷ")) GUIUtility.ExitGUI();
            StopEdit();
            Undo.RecordObject(s, "Xoá tab");
            s.Edits.RemoveAll(e => e.Tab == tab.Name);
            s.Tabs.Remove(tab);
            s.SelectedTab = Mathf.Clamp(s.SelectedTab, 0, Mathf.Max(0, s.Tabs.Count - 1));
            selTab = null;
            SaveTabs(s);
            GUIUtility.ExitGUI();
        }
    }
}
