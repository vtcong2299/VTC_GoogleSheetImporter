using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow
    {
        const string BackupFolder = "Library/SheetBackup";
        const string CellControl = "SheetImporterCell";

        SheetTab selTab;
        int selRow = -1;
        int selCol = -1;
        bool editing;
        bool focusCell;
        string editText;

        // bấm chọn ô, bấm đúp hoặc Enter để sửa, Enter lưu, Esc huỷ, bấm chỗ khác cũng lưu
        void GridCellInput(SheetSource s, SheetTab tab, Rect cell, int row, int column)
        {
            var e = Event.current;
            var isSel = selTab == tab && selRow == row && selCol == column;
            if (isSel && editing)
            {
                if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
                {
                    CommitCell(s);
                    e.Use();
                    return;
                }
                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                {
                    StopEdit();
                    e.Use();
                    return;
                }
                GUI.SetNextControlName(CellControl);
                editText = EditorGUI.TextField(cell, editText);
                if (focusCell && e.type == EventType.Repaint)
                {
                    focusCell = false;
                    EditorGUI.FocusTextInControl(CellControl);
                    Repaint();
                }
                return;
            }
            if (isSel)
            {
                if (e.type == EventType.Repaint) Outline(cell, Styles.Accent);
                if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.F2))
                {
                    StartEdit(tab, row, column);
                    e.Use();
                }
            }
            if (e.type != EventType.MouseDown || e.button != 0 || !cell.Contains(e.mousePosition)) return;
            if (editing) CommitCell(s);
            selTab = tab;
            selRow = row;
            selCol = column;
            if (e.clickCount >= 2) StartEdit(tab, row, column);
            GUI.FocusControl(null);
            e.Use();
            Repaint();
        }

        // viền 2px quanh ô
        static void Outline(Rect r, Color color)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 2), color);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 2, r.width, 2), color);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 2, r.height), color);
            EditorGUI.DrawRect(new Rect(r.xMax - 2, r.y, 2, r.height), color);
        }

        // mở ô nhập cho ô đang chọn
        void StartEdit(SheetTab tab, int row, int column)
        {
            editing = true;
            focusCell = true;
            editText = tab.Rows[row].Get(column);
        }

        // đóng ô nhập, không lưu
        void StopEdit()
        {
            editing = false;
            GUI.FocusControl(null);
            Repaint();
        }

        // lưu ô đang sửa vào bảng sửa của sheet
        void CommitCell(SheetSource s)
        {
            if (editing && selTab != null && s.Tabs.Contains(selTab) && selRow < selTab.Rows.Count)
            {
                Undo.RecordObject(s, "Sửa ô");
                s.SetCell(selTab, selRow, selCol, editText ?? string.Empty);
                EditorUtility.SetDirty(s);
                infos.Remove(selTab);
            }
            StopEdit();
        }

        // thanh báo ô đã sửa trong tool, chọn huỷ hoặc ghi đè lên Google
        void DrawEditBar(SheetSource s)
        {
            if (s.Edits.Count == 0) return;
            using (new EditorGUILayout.HorizontalScope(ui.Foot))
            {
                var old = GUI.contentColor;
                GUI.contentColor = Styles.Yellow;
                var tabs = new HashSet<string>();
                foreach (var e in s.Edits) tabs.Add(e.Tab);
                GUILayout.Label(new GUIContent($"✎ {s.Edits.Count} ô đã sửa trong tool · {tabs.Count} tab · chưa ghi lên Google", "Generate Asset dùng luôn dữ liệu đã sửa. Ô sửa tô vàng, rê chuột xem giá trị gốc."), ui.ItemBold, GUILayout.Height(26), GUILayout.MinWidth(0));
                GUI.contentColor = old;
                GUILayout.FlexibleSpace();
                if (Secondary(new GUIContent("Huỷ sửa", "Trả mọi ô về giá trị lúc tải")) && EditorUtility.DisplayDialog("Huỷ sửa", $"Trả {s.Edits.Count} ô về giá trị lúc tải?", "Huỷ sửa", "Không"))
                {
                    Undo.RecordObject(s, "Huỷ sửa");
                    s.RevertEdits();
                    EditorUtility.SetDirty(s);
                    AssetDatabase.SaveAssetIfDirty(s);
                    infos.Clear();
                    GUIUtility.ExitGUI();
                }
                if (Primary(new GUIContent("Ghi đè lên Google", "Ghi các ô đã sửa lên sheet thật, cần quyền Editor"))) PushEdits(s);
            }
        }

        // so ô trên Google với lúc tải, sao lưu tab rồi ghi đè; tab chưa có trên Google thì hỏi tạo hay bỏ qua; lỗi thì giữ nguyên bảng sửa
        void PushEdits(SheetSource s)
        {
            if (editing) CommitCell(s);
            if (MissingKey("Ghi đè lên Google")) GUIUtility.ExitGUI();
            try
            {
                EditorUtility.DisplayProgressBar("Sheet Importer", "Đang đọc sheet trên Google...", 0.3f);
                var remote = GoogleSheetClient.TabNames(s.SpreadsheetId);
                s.SetRemoteTabs(remote);
                EditorUtility.SetDirty(s);
                EditorUtility.ClearProgressBar();

                var skip = new HashSet<string>();
                var created = 0;
                var missing = new List<string>();
                foreach (var e in s.Edits)
                    if (!remote.Contains(e.Tab) && !missing.Contains(e.Tab)) missing.Add(e.Tab);
                if (missing.Count > 0)
                {
                    var lines = new List<string>();
                    foreach (var name in missing)
                    {
                        var tab = s.FindTab(name);
                        lines.Add(tab == null ? $"• {name} (không còn trong tool)" : $"• {name} ({TabSize(tab, SheetDraft.FromTab(tab))})");
                    }
                    var choice = EditorUtility.DisplayDialogComplex("Tab chưa có trên Google",
                        $"{missing.Count} tab có ô đã sửa nhưng chưa có trên Google:\n{string.Join("\n", lines)}\n\n" +
                        "Tạo tab: tạo các tab này trên Google với toàn bộ nội dung trong tool, rồi ghi các tab còn lại.\n" +
                        "Bỏ qua: giữ ô sửa của các tab này trong tool, chỉ ghi các tab đã có.", "Tạo tab", "Huỷ", "Bỏ qua");
                    if (choice == 1) GUIUtility.ExitGUI();
                    foreach (var name in missing)
                    {
                        var tab = s.FindTab(name);
                        if (choice == 2 || tab == null)
                        {
                            skip.Add(name);
                            continue;
                        }
                        EditorUtility.DisplayProgressBar("Sheet Importer", $"Đang tạo tab {name} trên Google...", 0.5f);
                        CreateOnGoogle(s, tab);
                        created++;
                    }
                    EditorUtility.ClearProgressBar();
                }

                var pending = s.Edits.FindAll(e => !skip.Contains(e.Tab));
                if (pending.Count == 0)
                {
                    ShowNotification(new GUIContent(created > 0 ? $"Đã tạo {created} tab trên Google" : "Không có ô nào để ghi"));
                    AssetDatabase.SaveAssetIfDirty(s);
                    infos.Clear();
                    GUIUtility.ExitGUI();
                }

                EditorUtility.DisplayProgressBar("Sheet Importer", "Đang đọc sheet trên Google...", 0.3f);
                var names = new List<string>();
                foreach (var e in pending)
                    if (!names.Contains(e.Tab)) names.Add(e.Tab);
                var live = GoogleSheetClient.LoadTabs(s.SpreadsheetId, names);
                EditorUtility.ClearProgressBar();

                var changed = new List<string>();
                foreach (var e in pending)
                {
                    var tab = live[names.IndexOf(e.Tab)];
                    var now = e.Row < tab.Rows.Count ? tab.Rows[e.Row].Get(e.Column) : string.Empty;
                    if (now != e.Old) changed.Add($"{e.Tab}!{EnumCheck.ColumnName(e.Column)}{e.Row + 1}: \"{now}\"");
                }
                var message = $"Ghi {pending.Count} ô lên Google Sheet \"{s.name}\"?\nBản sao các tab trước khi ghi lưu ở {BackupFolder}.";
                if (created > 0) message += $"\nĐã tạo {created} tab mới trên Google.";
                if (skip.Count > 0) message += $"\nBỏ qua tab chưa có trên Google: {string.Join(", ", skip)}.";
                if (changed.Count > 0) message += $"\n\n⚠ {changed.Count} ô đã bị người khác sửa trên Google sau lúc tải, ghi đè sẽ mất:\n" + string.Join("\n", changed.GetRange(0, Mathf.Min(8, changed.Count))) + (changed.Count > 8 ? "\n..." : "");
                if (!EditorUtility.DisplayDialog("Ghi đè lên Google", message, "Ghi đè", "Huỷ")) GUIUtility.ExitGUI();

                EditorUtility.DisplayProgressBar("Sheet Importer", "Đang ghi lên Google...", 0.7f);
                var folder = Backup(s, live);
                var writes = new List<(string, int, int, string)>();
                foreach (var e in pending) writes.Add((e.Tab, e.Row, e.Column, s.FindTab(e.Tab)?.Rows[e.Row].Get(e.Column) ?? string.Empty));
                GoogleSheetClient.WriteCells(s.SpreadsheetId, writes);
                Undo.RecordObject(s, "Ghi đè lên Google");
                s.Edits.RemoveAll(e => !skip.Contains(e.Tab));
                EditorUtility.SetDirty(s);
                AssetDatabase.SaveAssetIfDirty(s);
                ShowNotification(new GUIContent($"Đã ghi {pending.Count} ô lên Google" + (created > 0 ? $", tạo {created} tab" : "")));
                Debug.Log($"[Sheet Importer] Đã ghi {pending.Count} ô lên {s.name}, bản sao trước khi ghi: {folder}");
            }
            catch (ExitGUIException) { throw; }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Ghi đè lỗi", e.Message + "\n\nCác ô đã sửa vẫn giữ trong tool.", "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            infos.Clear();
            GUIUtility.ExitGUI();
        }

        // lưu nội dung Google của các tab sắp ghi thành file .tsv, trả thư mục
        static string Backup(SheetSource s, List<SheetTab> tabs)
        {
            var folder = $"{BackupFolder}/{SheetSource.ToIdentifier(s.name)}_{DateTime.Now:yyyyMMdd_HHmmss}";
            Directory.CreateDirectory(folder);
            foreach (var tab in tabs)
            {
                var sb = new StringBuilder();
                foreach (var row in tab.Rows)
                {
                    for (int c = 0; c < row.Cells.Count; c++) sb.Append(c > 0 ? "\t" : "").Append(row.Cells[c].Replace("\t", " ").Replace("\r", "").Replace("\n", "\\n"));
                    sb.Append('\n');
                }
                var name = string.Join("_", tab.Name.Split(Path.GetInvalidFileNameChars()));
                File.WriteAllText($"{folder}/{name}.tsv", sb.ToString(), new UTF8Encoding(false));
            }
            return folder;
        }
    }
}
