using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow
    {
        // đọc lại tên các tab trên Google để biết tab nào chỉ có trong tool, lỗi thì chỉ ghi cảnh báo
        static void RefreshRemote(SheetSource s)
        {
            if (string.IsNullOrEmpty(s.SpreadsheetId)) return;
            try
            {
                s.SetRemoteTabs(GoogleSheetClient.TabNames(s.SpreadsheetId));
                EditorUtility.SetDirty(s);
                AssetDatabase.SaveAssetIfDirty(s);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Sheet Importer] Không đọc được danh sách tab của {s.name}: {e.Message}");
            }
        }

        // mô tả ngắn kích thước tab cho hộp thoại
        static string TabSize(SheetTab tab, SheetDraft draft) => $"{draft.Fields.Count} cột, {Mathf.Max(0, tab.Rows.Count - 2)} dòng dữ liệu";

        // nút tạo tab: xác nhận, tạo trên Google rồi tải lại sheet
        void CreateRemoteTab(SheetSource s, SheetTab tab)
        {
            if (editing) CommitCell(s);
            var draft = SheetBuilder.FromTab(tab);
            var message = $"Tạo tab \"{tab.Name}\" trên Google Sheet \"{s.name}\"?\n\n{TabSize(tab, draft)} (cộng ô A1 và dòng header).\n" +
                          "Mọi ô ghi dạng chữ, giữ nguyên như trong tool. Google từ chối nếu đã có tab trùng tên nên tab cũ không bị ghi đè.";
            if (!EditorUtility.DisplayDialog("Tạo tab trên Google", message, "Tạo tab", "Huỷ")) GUIUtility.ExitGUI();
            try
            {
                EditorUtility.DisplayProgressBar("Sheet Importer", $"Đang tạo tab {tab.Name} trên Google...", 0.5f);
                CreateOnGoogle(s, tab, draft);
            }
            catch (Exception e)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogException(e);
                RefreshRemote(s);
                EditorUtility.DisplayDialog("Tạo tab lỗi", e.Message + "\n\nTab trong tool giữ nguyên.", "OK");
                infos.Clear();
                GUIUtility.ExitGUI();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            Load(s);
        }

        // gửi tab lên Google bằng CreateTab, bỏ ô sửa của tab vì dữ liệu đã nằm trên Google; lỗi thì ném ra
        void CreateOnGoogle(SheetSource s, SheetTab tab, SheetDraft draft = null)
        {
            GoogleSheetClient.CreateTab(s.SpreadsheetId, draft ?? SheetBuilder.FromTab(tab));
            Undo.RecordObject(s, "Tạo tab trên Google");
            s.Edits.RemoveAll(e => e.Tab == tab.Name);
            var names = new List<string>(s.RemoteTabs) { tab.Name };
            s.SetRemoteTabs(names);
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssetIfDirty(s);
            infos.Remove(tab);
            Debug.Log($"[Sheet Importer] Đã tạo tab {tab.Name} trên {s.name}");
        }
    }
}
