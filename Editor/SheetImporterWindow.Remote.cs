using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow
    {
        const string ReadOnlyMode = "Chế độ chỉ đọc, không cần key";
        readonly HashSet<SheetSource> remoteChecked = new();

        // chưa có key thì báo chức năng này cần key và trả true để dừng
        static bool MissingKey(string title)
        {
            if (GoogleSheetClient.HasKey) return false;
            EditorUtility.DisplayDialog(title, GoogleSheetClient.KeyRequired, "OK");
            return true;
        }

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

        // tự kiểm tra một lần cho mỗi sheet từ lúc mở cửa sổ, để danh sách đã lưu không bị cũ; không có key thì bỏ qua vì phải tải cả file
        void AutoCheckRemote(SheetSource s)
        {
            if (s.Tabs.Count > 0 && GoogleSheetClient.HasKey && remoteChecked.Add(s)) RefreshRemote(s);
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
            if (MissingKey("Tạo tab trên Google")) GUIUtility.ExitGUI();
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

        // nút xoá tab trên Google: lưu ô đang sửa rồi mở hộp xác nhận sau khi vẽ xong khung hình
        void AskDeleteRemoteTab(SheetSource s, SheetTab tab)
        {
            if (editing) CommitCell(s);
            EditorApplication.delayCall += () => DeleteRemoteTab(s, tab);
        }

        // xác nhận bằng tên, sao lưu rồi xoá tab trên Google; tab trong tool giữ lại thành tab chưa có trên Google
        void DeleteRemoteTab(SheetSource s, SheetTab tab)
        {
            if (!this || !s || MissingKey("Xoá tab trên Google")) return;
            try
            {
                EditorUtility.DisplayProgressBar("Sheet Importer", "Đang đọc danh sách tab trên Google...", 0.3f);
                var ids = GoogleSheetClient.TabIds(s.SpreadsheetId);
                EditorUtility.ClearProgressBar();
                if (!ids.TryGetValue(tab.Name, out var id))
                {
                    RefreshRemote(s);
                    EditorUtility.DisplayDialog("Xoá tab trên Google", $"Tab \"{tab.Name}\" không còn trên Google.", "OK");
                    return;
                }
                if (ids.Count == 1)
                {
                    EditorUtility.DisplayDialog("Xoá tab trên Google", $"\"{tab.Name}\" là tab duy nhất, Google không cho xoá tab cuối cùng.", "OK");
                    return;
                }
                if (!DeleteTabDialog.Confirm(this, s.name, tab.Name)) return;

                EditorUtility.DisplayProgressBar("Sheet Importer", $"Đang sao lưu và xoá tab {tab.Name} trên Google...", 0.7f);
                var folder = Backup(s, GoogleSheetClient.LoadTabs(s.SpreadsheetId, new List<string> { tab.Name }));
                GoogleSheetClient.DeleteTab(s.SpreadsheetId, id);

                // không ghi Undo vì Ctrl+Z không lấy lại được tab trên Google
                s.Edits.RemoveAll(e => e.Tab == tab.Name);
                ids.Remove(tab.Name);
                s.SetRemoteTabs(new List<string>(ids.Keys));
                SaveTabs(s);
                ShowNotification(new GUIContent($"Đã xoá tab {tab.Name} trên Google"));
                Debug.Log($"[Sheet Importer] Đã xoá tab {tab.Name} trên {s.name}, bản sao trước khi xoá: {folder}");
            }
            catch (Exception e)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogException(e);
                RefreshRemote(s);
                infos.Clear();
                EditorUtility.DisplayDialog("Xoá tab lỗi", e.Message + "\n\nTab trong tool giữ nguyên.", "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // hộp xác nhận xoá, nút xoá chỉ sáng khi gõ đúng tên tab
        sealed class DeleteTabDialog : EditorWindow
        {
            string sheetName;
            string tabName;
            string typed = string.Empty;
            bool confirmed;

            // mở hộp giữa cửa sổ cha và chờ, trả true khi đã xác nhận
            public static bool Confirm(EditorWindow owner, string sheetName, string tabName)
            {
                var dialog = CreateInstance<DeleteTabDialog>();
                dialog.titleContent = new GUIContent("Xoá tab trên Google");
                dialog.sheetName = sheetName;
                dialog.tabName = tabName;
                var size = new Vector2(460, 240);
                dialog.minSize = size;
                dialog.maxSize = size;
                dialog.position = new Rect(owner.position.center - size / 2, size);
                dialog.ShowModalUtility();
                return dialog.confirmed;
            }

            // vẽ cảnh báo, ô gõ tên và hai nút
            void OnGUI()
            {
                var e = Event.current;
                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                {
                    Close();
                    GUIUtility.ExitGUI();
                }
                GUILayout.Space(8);
                EditorGUILayout.HelpBox($"Xoá hẳn tab \"{tabName}\" khỏi Google Sheet \"{sheetName}\"?\n\n" +
                                        "• Mọi người dùng chung sheet đều mất tab này, công thức ở tab khác trỏ tới nó sẽ lỗi.\n" +
                                        "• Ctrl+Z trong Unity không lấy lại được, chỉ khôi phục bằng lịch sử phiên bản của Google.\n" +
                                        $"• Giá trị các ô được sao lưu ở {BackupFolder}, không gồm công thức và định dạng.\n" +
                                        "• Tab trong tool, script và asset đã sinh vẫn giữ nguyên.", MessageType.Warning);
                GUILayout.Space(4);
                GUILayout.Label("Gõ lại đúng tên tab để xác nhận:");
                typed = EditorGUILayout.TextField(typed);
                GUILayout.FlexibleSpace();
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Huỷ", GUILayout.Width(90)))
                    {
                        Close();
                        GUIUtility.ExitGUI();
                    }
                    using (new EditorGUI.DisabledScope(typed != tabName))
                    {
                        if (GUILayout.Button("Xoá trên Google", GUILayout.Width(130)))
                        {
                            confirmed = true;
                            Close();
                            GUIUtility.ExitGUI();
                        }
                    }
                }
                GUILayout.Space(8);
            }
        }
    }
}
