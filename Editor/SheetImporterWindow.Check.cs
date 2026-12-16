using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow
    {
        static readonly string[] FixLabels = { "Sửa sheet thành", "Thêm vào enum", "Bỏ qua" };

        List<EnumIssue> issues;
        SheetSource issuesSource;

        // quét giá trị enum của cả sheet rồi mở tab Kiểm tra
        void CheckEnums(SheetSource s)
        {
            issues = EnumCheck.Scan(s);
            issuesSource = s;
            detail = Detail.Check;
            GUIUtility.ExitGUI();
        }

        // danh sách giá trị lệch, mỗi giá trị chọn sửa sheet, thêm vào enum hoặc bỏ qua
        void DrawCheck(SheetSource s)
        {
            GUILayout.Label("Giá trị trên sheet không có trong enum của project. Chọn cách sửa cho từng giá trị rồi bấm Áp dụng.\n" +
                            "Sửa sheet chỉ sửa trong bảng của tool; muốn ghi lên sheet thật thì bấm Ghi đè lên Google ở cuối cửa sổ.", ui.Hint);
            GUILayout.Space(6);
            if (issues == null || issuesSource != s)
            {
                if (Primary(new GUIContent("Kiểm tra enum", "Quét mọi tab của sheet"), GUILayout.Width(140))) CheckEnums(s);
                return;
            }
            if (issues.Count == 0)
            {
                var old = GUI.contentColor;
                GUI.contentColor = Styles.Green;
                GUILayout.Label("✓ Mọi giá trị enum trên sheet đều khớp với code.", ui.ItemBold);
                GUI.contentColor = old;
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"{issues.Count} giá trị lệch", ui.ItemBold, GUILayout.ExpandWidth(false));
                GUILayout.FlexibleSpace();
                if (Small(new GUIContent("Tất cả: sửa sheet"))) SetAll(EnumFix.Sheet);
                if (Small(new GUIContent("Tất cả: thêm vào enum"))) SetAll(EnumFix.Enum);
                if (Small(new GUIContent("Kiểm tra lại"))) CheckEnums(s);
            }
            GUILayout.Space(6);

            Type group = null;
            foreach (var issue in issues)
            {
                if (issue.EnumType != group)
                {
                    group = issue.EnumType;
                    GUILayout.Space(6);
                    var file = issue.File == null ? "không tìm thấy file khai báo" : issue.File.Replace('\\', '/');
                    var cut = file.IndexOf("/Assets/", StringComparison.Ordinal);
                    Group($"ENUM {group.Name}   ·   {(cut >= 0 ? file.Substring(cut + 1) : file)}", Styles.Blue);
                }
                DrawIssue(issue);
            }

            GUILayout.Space(10);
            var sheetCount = issues.FindAll(i => i.Fix == EnumFix.Sheet || (i.Fix == EnumFix.Enum && i.CanAdd && i.RenameOnAdd)).Count;
            var enumCount = issues.FindAll(i => i.Fix == EnumFix.Enum && i.CanAdd).Count;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(sheetCount + enumCount == 0))
                    if (Primary(new GUIContent($"Áp dụng ({sheetCount} sửa sheet, {enumCount} thêm enum)"))) ApplyFixes(s);
            }
        }

        // một dòng: giá trị sai, vị trí, cách sửa
        void DrawIssue(EnumIssue issue)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(220)))
                {
                    GUILayout.Label(new GUIContent($"\"{issue.Value}\"", issue.Value), ui.ItemBold);
                    GUILayout.Label(new GUIContent($"{issue.Cells.Count} ô · {issue.Places}", issue.Places), ui.Hint);
                }
                using (new EditorGUILayout.VerticalScope())
                {
                    GUILayout.Space(3);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var fix = (EnumFix)Dropdown((int)issue.Fix, FixLabels, GUILayout.Width(130));
                        if (fix != issue.Fix && (fix != EnumFix.Sheet || issue.Names.Length > 0)) issue.Fix = fix;
                        if (issue.Fix == EnumFix.Sheet) issue.Pick = Dropdown(issue.Pick, issue.Names, GUILayout.MinWidth(120));
                        else if (issue.Fix == EnumFix.Enum)
                        {
                            var old = GUI.contentColor;
                            GUI.contentColor = issue.CanAdd ? Styles.Green : Styles.Red;
                            GUILayout.Label(issue.CanAdd ? $"+ {issue.AddName}" + (issue.RenameOnAdd ? "  (sửa cả ô trên sheet)" : "") : issue.AddProblem, ui.Item);
                            GUI.contentColor = old;
                        }
                        GUILayout.FlexibleSpace();
                    }
                }
            }
            GUILayout.Space(2);
        }

        // đặt cùng một cách sửa cho mọi giá trị làm được
        void SetAll(EnumFix fix)
        {
            foreach (var issue in issues)
                if (fix == EnumFix.Sheet ? issue.Names.Length > 0 : issue.CanAdd) issue.Fix = fix;
        }

        // ghi sửa đổi, báo kết quả rồi quét lại
        void ApplyFixes(SheetSource s)
        {
            try
            {
                EditorUtility.DisplayProgressBar("Sheet Importer", "Đang sửa sheet và enum...", 0.5f);
                var report = EnumCheck.Apply(s, issues);
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Kiểm tra enum", report, "OK");
                issues.RemoveAll(i => i.Fix != EnumFix.Skip && (i.Fix == EnumFix.Sheet || i.CanAdd));
            }
            catch (Exception e)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Sửa lỗi", e.Message, "OK");
            }
            SheetTypes.ClearCache();
            infos.Clear();
            GUIUtility.ExitGUI();
        }
    }
}
