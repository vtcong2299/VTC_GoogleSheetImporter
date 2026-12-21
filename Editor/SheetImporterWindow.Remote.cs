using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow
    {
        readonly HashSet<SheetSource> remoteChecked = new();

        // đọc lại tên các tab trên Google để biết tab nào chỉ có trong tool, trả lỗi hoặc null
        static string RefreshRemote(SheetSource s)
        {
            if (string.IsNullOrEmpty(s.SpreadsheetId)) return "Chưa có Spreadsheet ID.";
            try
            {
                if (!s.SetRemoteTabs(GoogleSheetClient.TabNames(s.SpreadsheetId))) return null;
                EditorUtility.SetDirty(s);
                AssetDatabase.SaveAssetIfDirty(s);
                return null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Sheet Importer] Không đọc được danh sách tab của {s.name}: {e.Message}");
                return e.Message;
            }
        }

        // tự kiểm tra một lần cho mỗi sheet từ lúc mở cửa sổ, để danh sách đã lưu không bị cũ
        void AutoCheckRemote(SheetSource s)
        {
            if (s.Tabs.Count > 0 && remoteChecked.Add(s)) RefreshRemote(s);
        }

        // nút Kiểm tra Google: hỏi lại Google rồi báo tab nào chưa có ở bên nào
        void CheckRemote(SheetSource s)
        {
            EditorUtility.DisplayProgressBar("Sheet Importer", "Đang đọc danh sách tab trên Google...", 0.5f);
            string error;
            try { error = RefreshRemote(s); }
            finally { EditorUtility.ClearProgressBar(); }
            if (error != null)
            {
                EditorUtility.DisplayDialog("Kiểm tra Google lỗi", error, "OK");
                GUIUtility.ExitGUI();
            }

            var local = s.Tabs.FindAll(s.IsLocalOnly).ConvertAll(t => "• " + t.Name);
            var remote = s.RemoteTabs.FindAll(n => s.FindTab(n) == null).ConvertAll(n => "• " + n);
            var message = local.Count == 0 ? "Mọi tab trong tool đều đã có trên Google." : $"{local.Count} tab chưa có trên Google:\n{string.Join("\n", local)}\n\nChọn tab rồi bấm Tạo tab này trên Google.";
            if (remote.Count > 0) message += $"\n\n{remote.Count} tab có trên Google nhưng chưa có trong tool:\n{string.Join("\n", remote)}\n\nBấm Tải sheet để lấy về.";
            EditorUtility.DisplayDialog("Kiểm tra Google", message, "OK");
            GUIUtility.ExitGUI();
        }

        // tab không có trong lần tải mới: hỏi giữ lại trong tool hay bỏ, tránh mất tab chưa đẩy lên Google
        static void KeepLocalTabs(SheetSource s, List<SheetTab> loaded)
        {
            var lost = s.Tabs.FindAll(t => !loaded.Exists(l => l.Name == t.Name));
            if (lost.Count == 0) return;
            EditorUtility.ClearProgressBar();
            var names = string.Join("\n", lost.ConvertAll(t => "• " + t.Name));
            if (!EditorUtility.DisplayDialog("Tải sheet", $"{lost.Count} tab có trong tool nhưng không có trên Google:\n{names}\n\nGiữ lại để còn tạo trên Google, hay bỏ khỏi tool?", "Giữ lại", "Bỏ khỏi tool")) return;
            foreach (var tab in lost) loaded.Insert(Mathf.Min(s.Tabs.IndexOf(tab), loaded.Count), tab);
        }

        // mô tả ngắn kích thước tab cho hộp thoại
        static string TabSize(SheetTab tab, SheetDraft draft) => $"{draft.Columns.Count} cột, {Mathf.Max(0, tab.Rows.Count - 2)} dòng dữ liệu";

        // nút tạo tab: xác nhận, tạo trên Google rồi tải lại sheet
        void CreateRemoteTab(SheetSource s, SheetTab tab)
        {
            if (editing) CommitCell(s);
            var draft = SheetDraft.FromTab(tab);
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
            GoogleSheetClient.CreateTab(s.SpreadsheetId, draft ?? SheetDraft.FromTab(tab));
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
