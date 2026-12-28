using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow
    {
        const string FindControl = "SheetImporterFind";
        const string FindCommand = "Find";

        readonly List<(int row, int column)> findHits = new();
        readonly HashSet<(int row, int column)> findSet = new();
        TabInfo findInfo;
        string findDone;
        string findText = string.Empty;
        bool findOpen;
        bool focusFind;
        bool findFocused;
        bool scrollToSel;

        // Ctrl+F mở thanh tìm, Enter / Shift+Enter tới ô sau / trước, Esc đóng
        void HandleFindKeys()
        {
            if (page != Page.Sheet || !current || current.Tabs.Count == 0) return;
            var e = Event.current;
            // menu Edit > Find của Unity có thể giữ phím Ctrl+F và gửi thành lệnh Find cho cửa sổ đang focus
            if (e.type == EventType.ValidateCommand && e.commandName == FindCommand)
            {
                e.Use();
                return;
            }
            if ((e.type == EventType.ExecuteCommand && e.commandName == FindCommand) || (e.type == EventType.KeyDown && e.keyCode == KeyCode.F && EditorGUI.actionKey && !e.shift && !e.alt))
            {
                OpenFind();
                e.Use();
                return;
            }
            if (!findOpen || detail != Detail.Data || e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.Escape && (findFocused || !editing))
            {
                CloseFind();
                e.Use();
                return;
            }
            if (!findFocused) return;
            var enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter;
            if (!enter && e.character != '\n') return;
            if (enter) StepFind(e.shift ? -1 : 1);
            e.Use();
        }

        // mở thanh tìm ở tab con Dữ liệu và đưa con trỏ vào ô nhập
        void OpenFind()
        {
            if (editing) CommitCell(current);
            detail = Detail.Data;
            findOpen = true;
            focusFind = true;
            Repaint();
        }

        // đóng thanh tìm, giữ ô đang chọn
        void CloseFind()
        {
            if (editing) CommitCell(current);
            findOpen = false;
            findFocused = false;
            GUI.FocusControl(null);
            Repaint();
        }

        // thanh tìm: ô nhập, số kết quả, nút lên/xuống/đóng
        void DrawFindBar(SheetTab tab, TabInfo info)
        {
            if (!findOpen) return;
            RefreshFind(tab, info);
            GUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                var at = selTab == tab ? findHits.IndexOf((selRow, selCol)) : -1;
                var none = findHits.Count == 0;
                var count = findText.Length == 0 ? "" : none ? "Không thấy" : at >= 0 ? $"{at + 1}/{findHits.Count}" : $"{findHits.Count} kết quả";
                GUILayout.Label(count, ui.Right, GUILayout.Width(80), GUILayout.Height(18));

                GUI.SetNextControlName(FindControl);
                var text = SearchField(findText, GUILayout.Width(220));
                if (Event.current.type == EventType.Repaint)
                {
                    findFocused = GUI.GetNameOfFocusedControl() == FindControl;
                    if (focusFind)
                    {
                        focusFind = false;
                        EditorGUI.FocusTextInControl(FindControl);
                        Repaint();
                    }
                }
                using (new EditorGUI.DisabledScope(none))
                {
                    if (Small(new GUIContent("▲", "Ô trước (Shift+Enter)"), GUILayout.Width(26))) StepFind(-1);
                    if (Small(new GUIContent("▼", "Ô sau (Enter)"), GUILayout.Width(26))) StepFind(1);
                }
                if (Small(new GUIContent("✕", "Đóng (Esc)"), GUILayout.Width(26))) CloseFind();
                GUILayout.Space(10);

                if (text != findText)
                {
                    findText = text;
                    StepFind(0);
                }
            }
            GUILayout.Space(4);
        }

        // tìm lại khi đổi chữ, đổi tab hoặc dữ liệu tab đổi; không phân biệt hoa thường
        void RefreshFind(SheetTab tab, TabInfo info)
        {
            if (findInfo == info && findDone == findText) return;
            findInfo = info;
            findDone = findText;
            findHits.Clear();
            findSet.Clear();
            if (findText.Length == 0) return;
            for (int r = 0; r < tab.Rows.Count; r++)
            {
                var cells = tab.Rows[r].Cells;
                for (int c = 0; c < cells.Count; c++)
                {
                    if (cells[c] == null || cells[c].IndexOf(findText, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    findHits.Add((r, c));
                    findSet.Add((r, c));
                }
            }
        }

        // chọn kết quả sau (1), trước (-1) hoặc từ chính ô đang chọn (0), hết thì vòng lại
        void StepFind(int direction)
        {
            var tab = current.Tabs[Mathf.Clamp(current.SelectedTab, 0, current.Tabs.Count - 1)];
            if (editing)
            {
                CommitCell(current);
                focusFind = true;
            }
            RefreshFind(tab, Info(current, tab));
            Repaint();
            if (findHits.Count == 0) return;

            var start = selTab == tab ? (selRow, selCol) : (-1, -1);
            var index = direction < 0 ? findHits.FindLastIndex(h => h.CompareTo(start) < 0) : findHits.FindIndex(h => h.CompareTo(start) >= direction);
            if (index < 0) index = direction < 0 ? findHits.Count - 1 : 0;
            selTab = tab;
            (selRow, selCol) = findHits[index];
            scrollToSel = true;
        }

        // cuộn lưới vừa đủ để thấy ô đang chọn, chỉ chạy lúc Repaint vì khi đó kích thước vùng vẽ mới đúng
        void ScrollToSelected(SheetTab tab, float[] widths, Rect body)
        {
            if (!scrollToSel || Event.current.type != EventType.Repaint) return;
            scrollToSel = false;
            if (selTab != tab || selCol < 0 || selCol >= widths.Length) return;
            var x = 0f;
            for (int c = 0; c < selCol; c++) x += widths[c];
            gridScroll.x = Reveal(gridScroll.x, x, widths[selCol], body.width - 16);
            // hai dòng đầu cố định, luôn thấy
            if (selRow >= 2) gridScroll.y = Reveal(gridScroll.y, (selRow - 2) * RowHeight, RowHeight, body.height - 16);
        }

        // vị trí cuộn mới để đoạn start..start+size nằm trong khung nhìn
        static float Reveal(float scroll, float start, float size, float view)
        {
            if (start < scroll || size > view) return start;
            return Mathf.Max(scroll, start + size - view);
        }

        // tô nền ô khớp, ô đang chọn đậm hơn
        void DrawFindHit(SheetTab tab, Rect cell, int row, int column)
        {
            if (!findOpen || !findSet.Contains((row, column))) return;
            var isSel = selTab == tab && selRow == row && selCol == column;
            EditorGUI.DrawRect(cell, new Color(Styles.Green.r, Styles.Green.g, Styles.Green.b, isSel ? 0.5f : 0.2f));
        }
    }
}
