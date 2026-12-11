using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public class SheetImporterWindow : EditorWindow
    {
        const string SheetFolder = "Assets/Editor/VTCSheetImporter";
        const int PreviewRows = 60;
        const int PreviewCols = 30;
        const float CellWidth = 120f;
        const float RowHeight = 22f;

        enum Page { Guide, Settings, Sheet }
        enum TabState { Skipped, Problem, HeaderError, NoScript, Outdated, NoAsset, Ready }

        sealed class TabInfo
        {
            public TabState State;
            public string Message;
            public int DataRows;
            public List<SheetColumn> Columns;
        }

        readonly List<SheetSource> sources = new();
        readonly Dictionary<SheetTab, TabInfo> infos = new();
        Page page = Page.Guide;
        SheetSource current;
        string search = string.Empty;
        string guideSearch = string.Empty;
        bool configOpen;
        Vector2 leftScroll;
        Vector2 rightScroll;
        Vector2 previewScroll;
        Styles ui;

        // mở cửa sổ từ menu VTC
        [MenuItem("VTC/Sheet Importer &#g", priority = 70)]
        static void Open()
        {
            var w = GetWindow<SheetImporterWindow>();
            w.titleContent = new GUIContent("Sheet Importer", EditorGUIUtility.IconContent("d_Grid.Default").image);
            w.minSize = new Vector2(900, 520);
        }

        // nạp danh sách sheet, bật sự kiện rê chuột
        void OnEnable()
        {
            wantsMouseMove = true;
            Reload();
        }

        // giải phóng texture nền
        void OnDisable()
        {
            ui?.Dispose();
            ui = null;
        }

        // làm mới khi project đổi
        void OnProjectChange()
        {
            Reload();
            Repaint();
        }

        // tìm mọi SheetSource trong project
        void Reload()
        {
            sources.Clear();
            infos.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:SheetSource"))
            {
                var s = AssetDatabase.LoadAssetAtPath<SheetSource>(AssetDatabase.GUIDToAssetPath(guid));
                if (s) sources.Add(s);
            }
            sources.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            if (current && !sources.Contains(current)) current = null;
            if (!current && page == Page.Sheet) page = Page.Guide;
        }

        // vẽ toàn bộ cửa sổ
        void OnGUI()
        {
            ui ??= new Styles();
            DrawToolbar();
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawSidebar();
                using (new EditorGUILayout.VerticalScope())
                {
                    rightScroll = EditorGUILayout.BeginScrollView(rightScroll, GUIStyle.none, GUI.skin.verticalScrollbar);
                    GUILayout.Space(8);
                    if (page == Page.Guide) DrawGuide();
                    else if (page == Page.Settings) DrawSettings();
                    else if (current) DrawSheet(current);
                    GUILayout.Space(12);
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        #region Toolbar & sidebar

        // thanh trên cùng: tên tool, trạng thái credential, các trang chung
        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("VTC Sheet Importer", ui.ToolbarTitle);
                GUILayout.FlexibleSpace();
                var email = GoogleSheetClient.ServiceEmail;
                var credential = email != null ? new GUIContent("  ● " + email, "Service account đang dùng, bấm để mở Cài đặt") : new GUIContent("  ● Chưa có credential", "Bấm để chọn file .json");
                var old = GUI.contentColor;
                GUI.contentColor = email != null ? Styles.Green : Styles.Orange;
                if (GUILayout.Button(credential, EditorStyles.toolbarButton)) page = Page.Settings;
                GUI.contentColor = old;
                if (GUILayout.Toggle(page == Page.Guide, "Hướng dẫn", EditorStyles.toolbarButton, GUILayout.Width(80)) && page != Page.Guide) page = Page.Guide;
                if (GUILayout.Toggle(page == Page.Settings, "Cài đặt", EditorStyles.toolbarButton, GUILayout.Width(64)) && page != Page.Settings) page = Page.Settings;
            }
        }

        // cột trái: tìm kiếm, danh sách sheet, nút thêm
        void DrawSidebar()
        {
            using (new EditorGUILayout.VerticalScope(ui.Sidebar, GUILayout.Width(230)))
            {
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                GUILayout.Space(4);
                GUILayout.Label($"SHEETS  ({sources.Count})", ui.Caption);
                leftScroll = EditorGUILayout.BeginScrollView(leftScroll);
                foreach (var s in sources)
                    if (string.IsNullOrEmpty(search) || s.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) DrawSheetItem(s);
                if (sources.Count == 0) GUILayout.Label("Chưa có sheet nào.\nBấm + Thêm sheet bên dưới.", ui.Hint);
                EditorGUILayout.EndScrollView();
                if (Button("+  Thêm sheet", Styles.Blue, 28)) CreateSheet("New Sheet");
                if (GUILayout.Button("Nhập cấu hình từ Naba", ui.FlatButton)) ImportFromNaba();
            }
        }

        // một dòng sheet trong danh sách, chuột phải để có thêm lệnh
        void DrawSheetItem(SheetSource s)
        {
            var rect = GUILayoutUtility.GetRect(10, 40, GUILayout.ExpandWidth(true));
            var selected = page == Page.Sheet && current == s;
            if (selected) EditorGUI.DrawRect(rect, Styles.Selection);
            else if (rect.Contains(Event.current.mousePosition)) EditorGUI.DrawRect(rect, Styles.Hover);
            if (selected) EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, rect.height), Styles.Blue);

            GUI.Label(new Rect(rect.x + 10, rect.y + 3, rect.width - 14, 18), s.name, ui.ItemTitle);
            var sub = s.Tabs.Count == 0 ? "chưa tải" : $"{s.Tabs.Count} tab · {s.LoadedAt}";
            GUI.Label(new Rect(rect.x + 10, rect.y + 20, rect.width - 14, 16), sub, ui.Hint);

            var e = Event.current;
            if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
            {
                if (e.button == 1) SheetMenu(s);
                else Select(s);
                e.Use();
            }
            if (e.type == EventType.MouseMove) Repaint();
        }

        // chọn sheet để xem
        void Select(SheetSource s)
        {
            current = s;
            page = Page.Sheet;
            previewScroll = Vector2.zero;
            configOpen = string.IsNullOrEmpty(s.SpreadsheetId) || !AssetDatabase.IsValidFolder(s.ScriptFolder) || !AssetDatabase.IsValidFolder(s.AssetFolder);
            GUI.FocusControl(null);
        }

        // menu chuột phải của một sheet
        void SheetMenu(SheetSource s)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Hiện asset cấu hình"), false, () => EditorGUIUtility.PingObject(s));
            menu.AddItem(new GUIContent("Mở trên Google Sheet"), false, () => Application.OpenURL(s.Url));
            menu.AddItem(new GUIContent("Nhân bản"), false, () => Duplicate(s));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Xoá"), false, () => Delete(s));
            menu.ShowAsContext();
        }

        // nhân bản cấu hình sheet
        void Duplicate(SheetSource s)
        {
            var path = AssetDatabase.GetAssetPath(s);
            var copy = AssetDatabase.GenerateUniqueAssetPath(path);
            AssetDatabase.CopyAsset(path, copy);
            Reload();
            Select(AssetDatabase.LoadAssetAtPath<SheetSource>(copy));
        }

        // xoá cấu hình sheet, không đụng tới script và asset đã sinh
        void Delete(SheetSource s)
        {
            if (!EditorUtility.DisplayDialog("Xoá sheet", $"Xoá cấu hình '{s.name}'?\nScript và asset dữ liệu đã sinh vẫn giữ nguyên.", "Xoá", "Huỷ")) return;
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(s));
            Reload();
        }

        // tạo asset SheetSource mới
        SheetSource CreateSheet(string name)
        {
            CreateFolder(SheetFolder);
            var source = CreateInstance<SheetSource>();
            AssetDatabase.CreateAsset(source, AssetDatabase.GenerateUniqueAssetPath($"{SheetFolder}/{name}.asset"));
            AssetDatabase.SaveAssets();
            Reload();
            Select(source);
            return source;
        }

        // tạo thư mục nhiều cấp trong Assets
        static void CreateFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            CreateFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        #endregion

        #region Sheet page

        // trang một sheet: đầu trang, cấu hình, danh sách tab, chi tiết tab
        void DrawSheet(SheetSource s)
        {
            DrawSheetHeader(s);
            DrawConfig(s);
            if (s.Tabs.Count == 0)
            {
                Card(() => GUILayout.Label("Chưa có dữ liệu. Điền Spreadsheet ID rồi bấm <b>Tải sheet</b>.", ui.Body));
                return;
            }
            DrawTabTable(s);
            s.SelectedTab = Mathf.Clamp(s.SelectedTab, 0, s.Tabs.Count - 1);
            DrawTabDetail(s, s.Tabs[s.SelectedTab]);
        }

        // tên sheet, link và nút tải
        void DrawSheetHeader(SheetSource s)
        {
            Card(() =>
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUILayout.VerticalScope())
                    {
                        EditorGUI.BeginChangeCheck();
                        var newName = EditorGUILayout.DelayedTextField(s.name, ui.Title, GUILayout.Height(26), GUILayout.MaxWidth(420));
                        if (EditorGUI.EndChangeCheck() && !string.IsNullOrWhiteSpace(newName))
                        {
                            AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(s), newName.Trim());
                            Reload();
                        }
                        var status = s.Tabs.Count == 0 ? "Chưa tải dữ liệu" : $"{s.Tabs.Count} tab  ·  tải lúc {s.LoadedAt}";
                        GUILayout.Label(status, ui.Hint);
                    }
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(s.SpreadsheetId)))
                    {
                        if (GUILayout.Button(new GUIContent(" Mở sheet", EditorGUIUtility.IconContent("d_BuildSettings.Web.Small").image), GUILayout.Height(30), GUILayout.Width(100))) Application.OpenURL(s.Url);
                        if (Button(new GUIContent(" Tải sheet", EditorGUIUtility.IconContent("d_Refresh").image), Styles.Yellow, 30, 120)) Load(s);
                    }
                }
            });
        }

        // khối cấu hình gập được
        void DrawConfig(SheetSource s)
        {
            Card(() =>
            {
                var valid = !string.IsNullOrEmpty(s.SpreadsheetId) && AssetDatabase.IsValidFolder(s.ScriptFolder) && AssetDatabase.IsValidFolder(s.AssetFolder);
                var summary = valid ? $"   <color=#8a8a8a>{s.ScriptFolder}  →  {s.AssetFolder}</color>" : "   <color=#f0a040>chưa đủ thông tin</color>";
                configOpen = EditorGUILayout.Foldout(configOpen, "Cấu hình" + summary, true, ui.Foldout);
                if (!configOpen) return;

                GUILayout.Space(4);
                EditorGUI.BeginChangeCheck();
                Undo.RecordObject(s, "Sheet Importer");
                s.SpreadsheetId = SheetSource.ExtractId(EditorGUILayout.DelayedTextField(new GUIContent("Spreadsheet ID", "Dán cả link Google Sheet cũng được"), s.SpreadsheetId));
                s.Namespace = EditorGUILayout.TextField(new GUIContent("Namespace", "Để trống: class ở global như tool cũ"), s.Namespace);
                GUILayout.Space(4);
                GUILayout.Label("Thư mục sinh ra", ui.Caption);
                s.ScriptFolder = FolderField(new GUIContent("Script *", "Nơi đặt file XData.cs"), s.ScriptFolder);
                s.AssetFolder = FolderField(new GUIContent("Asset *", "Nơi đặt Raw<Tab>.asset"), s.AssetFolder);
                GUILayout.Space(4);
                GUILayout.Label("Tìm asset theo tên (để trống: cả Assets)", ui.Caption);
                s.SpriteFolder = FolderField(new GUIContent("Sprite"), s.SpriteFolder);
                s.PrefabFolder = FolderField(new GUIContent("Prefab"), s.PrefabFolder);
                s.SearchFolder = FolderField(new GUIContent("Asset khác", "AudioClip, Material, SkeletonData..."), s.SearchFolder);
                s.DefaultSprite = (Sprite)EditorGUILayout.ObjectField(new GUIContent("Sprite mặc định", "Dùng khi không tìm thấy sprite"), s.DefaultSprite, typeof(Sprite), false, GUILayout.Height(18));
                GUILayout.Space(4);
                s.FillEmptyFromAbove = EditorGUILayout.ToggleLeft(new GUIContent("Ô trống lấy giá trị dòng trên (giống tool cũ)"), s.FillEmptyFromAbove);
                if (!EditorGUI.EndChangeCheck()) return;
                EditorUtility.SetDirty(s);
                infos.Clear();
            });
        }

        // bảng các tab: trạng thái, số dòng, nút sinh
        void DrawTabTable(SheetSource s)
        {
            Card(() =>
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Các tab", ui.Section);
                    GUILayout.FlexibleSpace();
                    if (Button(new GUIContent(" Generate All Script", EditorGUIUtility.IconContent("cs Script Icon").image), Styles.Blue, 28, 170)) Run(() => SheetGenerator.GenerateScripts(s, s.Tabs).Show("Generate All Script"));
                    if (Button(new GUIContent(" Generate All Asset", EditorGUIUtility.IconContent("ScriptableObject Icon").image), Styles.Green, 28, 170)) Run(() => SheetGenerator.GenerateAssets(s, s.Tabs).Show("Generate All Asset"));
                }
                GUILayout.Space(6);

                var head = GUILayoutUtility.GetRect(10, 18, GUILayout.ExpandWidth(true));
                var cols = TableColumns(head);
                GUI.Label(cols[0], "Tab", ui.Caption);
                GUI.Label(cols[1], "Class", ui.Caption);
                GUI.Label(cols[2], "Dòng", ui.Caption);
                GUI.Label(cols[3], "Trạng thái", ui.Caption);
                EditorGUI.DrawRect(new Rect(head.x, head.yMax, head.width, 1), Styles.Line);

                for (int i = 0; i < s.Tabs.Count; i++) DrawTabRow(s, i);
            });
        }

        // một dòng trong bảng tab
        void DrawTabRow(SheetSource s, int index)
        {
            var tab = s.Tabs[index];
            var info = Info(s, tab);
            var rect = GUILayoutUtility.GetRect(10, RowHeight + 4, GUILayout.ExpandWidth(true));
            var selected = s.SelectedTab == index;
            if (selected) EditorGUI.DrawRect(rect, Styles.Selection);
            else if (index % 2 == 1) EditorGUI.DrawRect(rect, Styles.Stripe);

            var cols = TableColumns(rect);
            var dim = info.State == TabState.Skipped;
            GUI.Label(cols[0], tab.Name, dim ? ui.Hint : ui.ItemTitle);
            GUI.Label(cols[1], string.IsNullOrEmpty(tab.ClassName) ? "-" : tab.ClassName, dim ? ui.Hint : ui.Body);
            GUI.Label(cols[2], info.DataRows.ToString(), ui.Hint);
            Badge(cols[3], info);

            var canGen = info.State != TabState.Skipped && info.State != TabState.Problem && info.State != TabState.HeaderError;
            using (new EditorGUI.DisabledScope(!canGen))
            {
                if (GUI.Button(cols[4], new GUIContent("Script", "Generate Script cho tab này"), EditorStyles.miniButtonLeft)) Run(() => SheetGenerator.GenerateScripts(s, new[] { tab }).Show("Generate Script"));
                using (new EditorGUI.DisabledScope(info.State == TabState.NoScript || info.State == TabState.Outdated))
                    if (GUI.Button(cols[5], new GUIContent("Asset", "Generate Asset cho tab này"), EditorStyles.miniButtonRight)) Run(() => SheetGenerator.GenerateAssets(s, new[] { tab }).Show("Generate Asset"));
            }

            var e = Event.current;
            if (e.type != EventType.MouseDown || !rect.Contains(e.mousePosition) || cols[4].Contains(e.mousePosition) || cols[5].Contains(e.mousePosition)) return;
            s.SelectedTab = index;
            previewScroll = Vector2.zero;
            e.Use();
        }

        // chia một dòng thành các cột của bảng tab
        static Rect[] TableColumns(Rect r)
        {
            var x = r.x + 8;
            var y = r.y + (r.height - 18) / 2;
            var w = r.width - 16;
            var name = Mathf.Max(120, w * 0.28f);
            var cls = Mathf.Max(100, w * 0.2f);
            var rows = 50f;
            var btn = 54f;
            var status = w - name - cls - rows - btn * 2 - 16;
            return new[]
            {
                new Rect(x, y, name - 6, 18),
                new Rect(x + name, y, cls - 6, 18),
                new Rect(x + name + cls, y, rows, 18),
                new Rect(x + name + cls + rows, y, status - 6, 18),
                new Rect(r.xMax - 8 - btn * 2, y, btn, 18),
                new Rect(r.xMax - 8 - btn, y, btn, 18)
            };
        }

        // nhãn trạng thái có màu
        void Badge(Rect rect, TabInfo info)
        {
            var (text, color) = info.State switch
            {
                TabState.Skipped => ("bỏ qua", Styles.Gray),
                TabState.Problem => ("thiếu thông tin", Styles.Orange),
                TabState.HeaderError => ("lỗi header", Styles.Red),
                TabState.NoScript => ("chưa có script", Styles.Blue),
                TabState.Outdated => ("script cũ, sinh lại", Styles.Orange),
                TabState.NoAsset => ("chưa có asset", Styles.Yellow),
                _ => ("đã sinh", Styles.Green)
            };
            var content = new GUIContent(text, info.Message);
            var size = ui.Badge.CalcSize(content);
            var r = new Rect(rect.x, rect.y + 1, Mathf.Min(size.x + 12, rect.width), 16);
            EditorGUI.DrawRect(r, new Color(color.r, color.g, color.b, 0.22f));
            EditorGUI.DrawRect(new Rect(r.x, r.y, 3, r.height), color);
            var old = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(new Rect(r.x + 6, r.y, r.width - 6, r.height), content, ui.Badge);
            GUI.contentColor = old;
        }

        // chi tiết tab đang chọn: lỗi, cột, bảng dữ liệu
        void DrawTabDetail(SheetSource s, SheetTab tab)
        {
            var info = Info(s, tab);
            Card(() =>
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(tab.Name, ui.Section);
                    GUILayout.FlexibleSpace();
                    if (!string.IsNullOrEmpty(tab.ClassName)) GUILayout.Label($"{tab.ClassName}Data.cs   ·   {tab.AssetName}.asset", ui.Hint);
                }
                if (!string.IsNullOrEmpty(info.Message)) EditorGUILayout.HelpBox(info.Message, info.State == TabState.Ready || info.State == TabState.NoAsset || info.State == TabState.NoScript ? MessageType.Info : MessageType.Warning);
                if (info.Columns == null) return;

                GUILayout.Space(4);
                GUILayout.Label("CỘT", ui.Caption);
                foreach (var col in info.Columns) DrawColumn(col);
            });

            Card(() =>
            {
                GUILayout.Label($"DỮ LIỆU  ·  {info.DataRows} dòng" + (tab.Rows.Count > PreviewRows ? $" (hiện {PreviewRows} dòng đầu)" : ""), ui.Caption);
                DrawPreview(tab);
            });
        }

        // một dòng mô tả cột: chữ cột, header, kiểu C# hoặc lỗi
        void DrawColumn(SheetColumn col)
        {
            var rect = GUILayoutUtility.GetRect(10, 20, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y + 2, 26, 16), Styles.Hover);
            GUI.Label(new Rect(rect.x, rect.y + 2, 26, 16), SheetGenerator.Letter(col.Index), ui.Center);
            GUI.Label(new Rect(rect.x + 34, rect.y, 200, 20), col.Header, ui.Mono);
            var old = GUI.contentColor;
            GUI.contentColor = col.Valid ? Styles.Green : Styles.Red;
            GUI.Label(new Rect(rect.x + 240, rect.y, rect.width - 240, 20), col.Valid ? $"{col.Describe}  {col.Field}" : "✗ " + col.Error, ui.Mono);
            GUI.contentColor = old;
        }

        // bảng xem trước có lưới và tên cột A B C
        void DrawPreview(SheetTab tab)
        {
            var cols = 0;
            foreach (var r in tab.Rows) cols = Mathf.Max(cols, r.Cells.Count);
            cols = Mathf.Min(cols, PreviewCols);
            var rows = Mathf.Min(tab.Rows.Count, PreviewRows);
            var width = 36 + cols * CellWidth;
            var height = (rows + 1) * RowHeight;
            previewScroll = EditorGUILayout.BeginScrollView(previewScroll, GUILayout.Height(Mathf.Min(height + 18, 420)));
            var area = GUILayoutUtility.GetRect(width, height);
            for (int c = 0; c < cols; c++) GUI.Label(new Rect(area.x + 36 + c * CellWidth, area.y, CellWidth, RowHeight), SheetGenerator.Letter(c), ui.Center);
            for (int r = 0; r < rows; r++)
            {
                var y = area.y + (r + 1) * RowHeight;
                var row = tab.Rows[r];
                var isMeta = r < 2;
                var skipped = !isMeta && row.Get(0).TrimStart().StartsWith("#");
                if (isMeta) EditorGUI.DrawRect(new Rect(area.x, y, width, RowHeight), Styles.Header);
                else if (r % 2 == 1) EditorGUI.DrawRect(new Rect(area.x, y, width, RowHeight), Styles.Stripe);
                GUI.Label(new Rect(area.x, y, 32, RowHeight), (r + 1).ToString(), ui.Center);
                for (int c = 0; c < cols; c++)
                {
                    var style = isMeta ? ui.CellBold : skipped ? ui.CellDim : ui.Cell;
                    GUI.Label(new Rect(area.x + 36 + c * CellWidth, y, CellWidth - 1, RowHeight), new GUIContent(row.Get(c), row.Get(c)), style);
                }
                EditorGUI.DrawRect(new Rect(area.x, y + RowHeight - 1, width, 1), Styles.Line);
            }
            for (int c = 0; c <= cols; c++) EditorGUI.DrawRect(new Rect(area.x + 35 + c * CellWidth, area.y + RowHeight, 1, rows * RowHeight), Styles.Line);
            EditorGUILayout.EndScrollView();
        }

        // tính trạng thái tab, cache tới khi dữ liệu đổi
        TabInfo Info(SheetSource s, SheetTab tab)
        {
            if (infos.TryGetValue(tab, out var info)) return info;
            info = new TabInfo();
            infos[tab] = info;
            for (int r = 2; r < tab.Rows.Count; r++)
                if (tab.Rows[r].Cells.Exists(c => !string.IsNullOrWhiteSpace(c)) && !tab.Rows[r].Get(0).TrimStart().StartsWith("#")) info.DataRows++;

            var problem = tab.Problem;
            if (problem != null)
            {
                info.State = tab.Skipped ? TabState.Skipped : TabState.Problem;
                info.Message = problem;
                return info;
            }
            info.Columns = SheetColumn.ParseRow(tab.Header.Cells);
            var errors = info.Columns.FindAll(c => !c.Valid);
            if (errors.Count > 0 || info.Columns.Count == 0)
            {
                info.State = TabState.HeaderError;
                info.Message = info.Columns.Count == 0 ? "Dòng 2 chưa có header" : $"{errors.Count} cột lỗi, xem danh sách cột bên dưới";
                return info;
            }

            var ns = s.Namespace?.Trim();
            var rowType = (string.IsNullOrEmpty(ns) ? null : SheetTypes.FindType($"{ns}.{tab.ClassName}")) ?? SheetTypes.FindType(tab.ClassName);
            if (rowType == null)
            {
                info.State = TabState.NoScript;
                info.Message = $"Chưa có class {tab.ClassName}. Bấm Script.";
                return info;
            }
            foreach (var col in info.Columns)
            {
                var field = rowType.GetField(col.Field);
                if (field != null && field.FieldType == col.FieldType) continue;
                info.State = TabState.Outdated;
                info.Message = $"Class {tab.ClassName} chưa khớp header (cột {col.Header}). Bấm Script để sinh lại.";
                return info;
            }
            var exists = AssetDatabase.LoadAssetAtPath<ScriptableObject>($"{s.AssetFolder}/{tab.AssetName}.asset");
            info.State = exists ? TabState.Ready : TabState.NoAsset;
            info.Message = exists ? null : "Script đã có. Bấm Asset để đổ dữ liệu.";
            return info;
        }

        // chạy một lệnh sinh rồi tính lại trạng thái
        void Run(Action action)
        {
            action();
            SheetTypes.ClearCache();
            infos.Clear();
            GUIUtility.ExitGUI();
        }

        // ô chọn thư mục trong Assets, viền đỏ khi sai
        static string FolderField(GUIContent label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var invalid = !string.IsNullOrEmpty(value) && !AssetDatabase.IsValidFolder(value);
                var old = GUI.color;
                if (invalid) GUI.color = new Color(1f, 0.6f, 0.6f);
                value = EditorGUILayout.TextField(label, value);
                GUI.color = old;
                if (GUILayout.Button(EditorGUIUtility.IconContent("d_Folder Icon"), GUILayout.Width(28), GUILayout.Height(18)))
                {
                    var picked = EditorUtility.OpenFolderPanel(label.text, string.IsNullOrEmpty(value) ? "Assets" : value, "").Replace('\\', '/');
                    var root = Path.GetFullPath("Assets").Replace('\\', '/');
                    if (picked.StartsWith(root)) value = "Assets" + picked.Substring(root.Length);
                    else if (!string.IsNullOrEmpty(picked)) EditorUtility.DisplayDialog("Chọn thư mục", "Thư mục phải nằm trong Assets của project.", "OK");
                    GUI.FocusControl(null);
                }
            }
            return value;
        }

        // tải mọi tab của sheet về và lưu vào asset
        void Load(SheetSource s)
        {
            try
            {
                EditorUtility.DisplayProgressBar("Sheet Importer", "Đang tải Google Sheet...", 0.5f);
                var tabs = GoogleSheetClient.LoadAll(s.SpreadsheetId);
                Undo.RecordObject(s, "Load Sheet");
                s.Tabs = tabs;
                s.LoadedAt = DateTime.Now.ToString("HH:mm dd/MM");
                s.SelectedTab = Mathf.Clamp(s.SelectedTab, 0, Mathf.Max(0, tabs.Count - 1));
                EditorUtility.SetDirty(s);
                AssetDatabase.SaveAssetIfDirty(s);
                infos.Clear();
                ShowNotification(new GUIContent($"Đã tải {tabs.Count} tab"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Tải sheet lỗi", e.Message, "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            GUIUtility.ExitGUI();
        }

        #endregion

        #region Settings page

        // trang credential service account
        void DrawSettings()
        {
            Card(() =>
            {
                GUILayout.Label("Service account", ui.Section);
                GUILayout.Label("Tool đọc sheet bằng service account của Google. File .json chứa private key nên <b>không đặt trong package hay commit lên git</b>.", ui.Body);
                GUILayout.Space(6);

                var path = GoogleSheetClient.CredentialPath;
                var email = GoogleSheetClient.ServiceEmail;
                var old = GUI.contentColor;
                GUI.contentColor = path != null ? Styles.Green : Styles.Orange;
                GUILayout.Label(path != null ? "●  Đã có credential" : "●  Chưa có credential, chọn file .json bên dưới", ui.ItemTitle);
                GUI.contentColor = old;
                EditorGUILayout.LabelField("File đang dùng", path ?? "-", ui.Mono);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Email cần share", email ?? "-", ui.Mono);
                    using (new EditorGUI.DisabledScope(email == null))
                    {
                        if (GUILayout.Button("Copy", GUILayout.Width(60)))
                        {
                            EditorGUIUtility.systemCopyBuffer = email;
                            ShowNotification(new GUIContent("Đã copy email"));
                        }
                    }
                }
                GUILayout.Space(6);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (Button("Chọn file .json cho máy này", Styles.Blue, 26)) PickCredential(false);
                    if (GUILayout.Button("Chép vào UserSettings của project", GUILayout.Height(26))) PickCredential(true);
                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(GoogleSheetClient.CustomPath)))
                        if (GUILayout.Button("Bỏ đường dẫn riêng", GUILayout.Height(26))) GoogleSheetClient.CustomPath = string.Empty;
                }
            });

            Card(() =>
            {
                GUILayout.Label("Thứ tự tìm credential", ui.Section);
                GUILayout.Label("1. File chọn cho máy này (lưu trong EditorPrefs, dùng cho mọi project).\n2. <b>UserSettings/VTCSheetImporter/credential.json</b> của project (UserSettings không lên git).\n3. File trong package Naba, nếu project còn cài package đó.", ui.Body);
            });

            Card(() =>
            {
                GUILayout.Label("Share sheet", ui.Section);
                GUILayout.Label("Mở Google Sheet → <b>Share</b> → thêm email ở trên với quyền <b>Viewer</b>. Sheet đặt <b>Anyone with the link</b> cũng đọc được mà không cần share.", ui.Body);
            });
        }

        // chọn file credential, lưu đường dẫn hoặc chép vào UserSettings
        void PickCredential(bool copy)
        {
            var file = EditorUtility.OpenFilePanel("Credential service account", "", "json");
            if (string.IsNullOrEmpty(file)) return;
            if (!copy) GoogleSheetClient.CustomPath = file;
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(GoogleSheetClient.UserSettingsPath));
                File.Copy(file, GoogleSheetClient.UserSettingsPath, true);
            }
            ShowNotification(new GUIContent("Đã lưu credential"));
        }

        #endregion

        #region Guide page

        // trang hướng dẫn ký hiệu trên Google Sheet
        void DrawGuide()
        {
            Card(() =>
            {
                GUILayout.Label("Bố cục một tab", ui.Section);
                GUILayout.Label("Ô <b>A1</b> là tên class.  <b>Dòng 2</b> là header <b>kiểu_TenField</b>.  Từ <b>dòng 3</b> là dữ liệu, mỗi dòng một phần tử.\nTool sinh <b>Weapon</b> + <b>WeaponData : ScriptableObject</b> chứa <b>List<Weapon> weapons</b>, asset <b>Raw<TênTab>.asset</b>.", ui.Body);
                GUILayout.Space(6);
                ExampleGrid(new[] { "Weapon", "", "", "", "" }, new[] { "n_Id", "s_Name", "f_Damage", "s_Kind:WeaponKind", "li.n_Upgrades" }, new[] { "1", "Kiếm gỗ", "12.5", "Sword", "10,20,40" }, new[] { "2", "Cung", "8", "Bow", "5,15" });
            });

            Card(() =>
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Ký hiệu kiểu", ui.Section);
                    GUILayout.FlexibleSpace();
                    guideSearch = EditorGUILayout.TextField(guideSearch, EditorStyles.toolbarSearchField, GUILayout.Width(220));
                }
                GUILayout.Label("Bấm vào một dòng để copy header mẫu. Viết tắt hay viết đầy đủ đều được, không phân biệt hoa thường.", ui.Hint);
                TypeGroup(SheetTypeGroup.Number, "SỐ");
                TypeGroup(SheetTypeGroup.Text, "CHỮ VÀ BOOL");
                TypeGroup(SheetTypeGroup.Unity, "KIỂU UNITY · các số cách nhau dấu phẩy");
                TypeGroup(SheetTypeGroup.Asset, "ASSET · ghi tên asset hoặc đường dẫn Assets/...");
            });

            Card(() =>
            {
                GUILayout.Label("Danh sách, mảng, enum, cặp", ui.Section);
                GUILayout.Label("<b>li.<kiểu>_Ten</b> → List<T>    <b>ar.<kiểu>_Ten</b> → T[]    Phần tử cách nhau <b>,</b> ; ô có <b>;</b> thì tách theo <b>;</b> (cho vector, màu, chuỗi có dấu phẩy).", ui.Body);
                GUILayout.Space(4);
                GuideRows(new[]
                {
                    ("li.n_Ids", "1,2,3", "List<int>"),
                    ("li.f_Rates", "0.5,1.25,2", "List<float>"),
                    ("li.d_Values", "0.001,2.5", "List<double>"),
                    ("li.b_Flags", "true,false,1", "List<bool>"),
                    ("li.s_Names", "Gỗ,Sắt,Vàng", "List<string>"),
                    ("li.s_Lines", "Xin chào, bạn;Tạm biệt", "List<string>, tách bằng ;"),
                    ("li.c_Keys", "A,B,C", "List<char>"),
                    ("ar.n_Levels", "1,5,10", "int[]"),
                    ("li.v3_Points", "0,0,0;1,2,3", "List<Vector3>, tách bằng ;"),
                    ("li.col_Tints", "#FF0000;#00FF00", "List<Color>"),
                    ("li.sp_Icons", "icon_a,icon_b", "List<Sprite>"),
                    ("s_Kind:WeaponKind", "Sword", "enum có sẵn (viết e_Kind:WeaponKind cũng được)"),
                    ("li.e_Tags:Element", "Fire,Ice", "List<Element>"),
                    ("e_Mask:Element", "Fire|Ice", "enum [Flags]"),
                    ("p<n,s>_Reward", "5:Gold", "SheetPair<int,string>  (Key, Value)"),
                    ("li.p<s,n>_Costs", "Gold:100,Gem:5", "List<SheetPair<string,int>>"),
                });
            });

            Card(() =>
            {
                GUILayout.Label("Quy tắc", ui.Section);
                GUILayout.Label("• Số thực dùng <b>dấu chấm</b> (1.5), không phụ thuộc ngôn ngữ máy.\n" +
                                "• Header trống hoặc bắt đầu <b>#</b>: cột ghi chú, bỏ qua.\n" +
                                "• Dòng có ô đầu bắt đầu <b>#</b>, hoặc dòng trống: bỏ qua.\n" +
                                "• Tab tên bắt đầu <b>#</b> hoặc <b>_</b>: không sinh (tab nháp, tab tính toán).\n" +
                                "• Ô trống: lấy giá trị dòng trên (tuỳ chọn) hoặc giá trị mặc định.\n" +
                                "• Lỗi báo theo ô, ví dụ <b>ô C7 'abc' (f_Damage)</b>. Tab lỗi không ghi đè asset cũ.\n" +
                                "• Không có decimal vì Unity không lưu được kiểu này.", ui.Body);
            });

            Card(() =>
            {
                GUILayout.Label("Quy trình", ui.Section);
                GUILayout.Label("1. <b>Cài đặt</b>: chọn file credential, share sheet cho email service account.\n" +
                                "2. <b>+ Thêm sheet</b>: dán link sheet, chọn thư mục Script và Asset, bấm <b>Tải sheet</b>.\n" +
                                "3. <b>Generate All Script</b>, chờ Unity biên dịch, rồi <b>Generate All Asset</b>.\n" +
                                "4. Chỉ sửa số liệu: Tải sheet + Generate All Asset. Thêm hoặc đổi cột: chạy lại cả hai.", ui.Body);
            });
        }

        // nhóm kiểu đơn sinh từ SheetTypes.All
        void TypeGroup(SheetTypeGroup group, string title)
        {
            var rows = new List<(string, string, string)>();
            foreach (var t in SheetTypes.All)
            {
                if (t.Group != group) continue;
                var header = $"{t.Prefixes[0]}_Ten";
                var line = $"{string.Join(" / ", t.Prefixes)} {t.TypeName} {t.Note}";
                if (!string.IsNullOrEmpty(guideSearch) && line.IndexOf(guideSearch, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var alias = t.Prefixes.Length > 1 ? $"  (= {string.Join(", ", t.Prefixes, 1, t.Prefixes.Length - 1)})" : "";
                rows.Add((header, t.Example, $"{t.TypeName.Substring(t.TypeName.LastIndexOf('.') + 1)}{alias}  ·  {t.Note}"));
            }
            if (rows.Count == 0) return;
            GUILayout.Space(6);
            GUILayout.Label(title, ui.Caption);
            GuideRows(rows);
        }

        // bảng 3 cột header | ví dụ | kết quả, bấm để copy header
        void GuideRows(IEnumerable<(string header, string example, string result)> rows)
        {
            var i = 0;
            foreach (var (header, example, result) in rows)
            {
                var rect = GUILayoutUtility.GetRect(10, RowHeight, GUILayout.ExpandWidth(true));
                if (rect.Contains(Event.current.mousePosition)) EditorGUI.DrawRect(rect, Styles.Hover);
                else if (i % 2 == 1) EditorGUI.DrawRect(rect, Styles.Stripe);
                GUI.Label(new Rect(rect.x + 8, rect.y + 2, 170, 18), header, ui.MonoBold);
                GUI.Label(new Rect(rect.x + 184, rect.y + 2, 150, 18), example, ui.Mono);
                GUI.Label(new Rect(rect.x + 340, rect.y + 2, rect.width - 344, 18), result, ui.Hint);
                if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
                {
                    EditorGUIUtility.systemCopyBuffer = header;
                    ShowNotification(new GUIContent($"Đã copy {header}"));
                    Event.current.Use();
                }
                i++;
            }
            if (Event.current.type == EventType.MouseMove) Repaint();
        }

        // lưới ví dụ một tab giống Google Sheet
        void ExampleGrid(params string[][] rows)
        {
            const float w = 130f;
            var area = GUILayoutUtility.GetRect(36 + w * rows[0].Length, (rows.Length + 1) * RowHeight, GUILayout.ExpandWidth(false));
            for (int c = 0; c < rows[0].Length; c++) GUI.Label(new Rect(area.x + 36 + c * w, area.y, w, RowHeight), SheetGenerator.Letter(c), ui.Center);
            for (int r = 0; r < rows.Length; r++)
            {
                var y = area.y + (r + 1) * RowHeight;
                if (r < 2) EditorGUI.DrawRect(new Rect(area.x, y, 36 + w * rows[r].Length, RowHeight), Styles.Header);
                GUI.Label(new Rect(area.x, y, 32, RowHeight), (r + 1).ToString(), ui.Center);
                for (int c = 0; c < rows[r].Length; c++) GUI.Label(new Rect(area.x + 36 + c * w, y, w - 1, RowHeight), rows[r][c], r < 2 ? ui.CellBold : ui.Cell);
                EditorGUI.DrawRect(new Rect(area.x, y + RowHeight - 1, 36 + w * rows[r].Length, 1), Styles.Line);
            }
        }

        #endregion

        #region Naba import

        // đọc các SheetInfo của tool Naba và tạo SheetSource tương ứng
        void ImportFromNaba()
        {
            var created = 0;
            foreach (var file in Directory.GetFiles("Assets", "*.asset", SearchOption.AllDirectories))
            {
                var text = File.ReadAllText(file);
                if (!text.Contains("Googlesheet.Importer.Editor.SheetInfo") && !text.Contains("guid: f698f1ec9a9a4d349097ff766893e6ad")) continue;
                var id = Yaml(text, "SpreadsheetID");
                var name = Yaml(text, "sheetName");
                if (string.IsNullOrEmpty(name)) name = Path.GetFileNameWithoutExtension(file);
                if (sources.Exists(x => x.name == name || !string.IsNullOrEmpty(id) && x.SpreadsheetId == id)) continue;

                var s = CreateSheet(name);
                s.SpreadsheetId = id;
                s.ScriptFolder = NabaFolder(Yaml(text, "ScriptFolder")) ?? "Assets";
                s.AssetFolder = NabaFolder(Yaml(text, "AssetFolder")) ?? "Assets";
                s.SpriteFolder = NabaFolder(Yaml(text, "SpriteAssetFolder"));
                s.PrefabFolder = NabaFolder(Yaml(text, "PrefabFolder"));
                s.SearchFolder = NabaFolder(Yaml(text, "SkeletonDataFolder"));
                EditorUtility.SetDirty(s);
                created++;
            }
            AssetDatabase.SaveAssets();
            Reload();
            EditorUtility.DisplayDialog("Nhập từ Naba", created > 0 ? $"Đã tạo {created} sheet từ cấu hình Naba. Bấm Tải sheet ở từng sheet." : "Không tìm thấy SheetInfo mới nào của tool Naba trong Assets.", "OK");
        }

        // đọc giá trị một khoá YAML cấp 1 của asset
        static string Yaml(string text, string key)
        {
            var match = System.Text.RegularExpressions.Regex.Match(text, $@"^  {key}: ?(.*)$", System.Text.RegularExpressions.RegexOptions.Multiline);
            return match.Success ? match.Groups[1].Value.Trim().Trim('\'', '"') : null;
        }

        // đổi đường dẫn tương đối Assets của Naba thành Assets/...
        static string NabaFolder(string path) => string.IsNullOrEmpty(path) ? null : path.StartsWith("Assets") ? path : "Assets/" + path.TrimStart('/');

        #endregion

        #region Drawing helpers

        // khối nền bo viền chứa nội dung
        void Card(Action draw)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8);
                using (new EditorGUILayout.VerticalScope(ui.Card)) draw();
                GUILayout.Space(8);
            }
            GUILayout.Space(8);
        }

        // nút có màu nền
        static bool Button(string label, Color color, float height, float width = -1) => Button(new GUIContent(label), color, height, width);

        // nút có màu nền và icon
        static bool Button(GUIContent content, Color color, float height, float width = -1)
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            var clicked = width > 0 ? GUILayout.Button(content, GUILayout.Height(height), GUILayout.Width(width)) : GUILayout.Button(content, GUILayout.Height(height));
            GUI.backgroundColor = old;
            return clicked;
        }

        sealed class Styles : IDisposable
        {
            public static readonly Color Blue = new(0.35f, 0.65f, 1f);
            public static readonly Color Green = new(0.4f, 0.85f, 0.5f);
            public static readonly Color Yellow = new(0.95f, 0.85f, 0.35f);
            public static readonly Color Orange = new(1f, 0.65f, 0.25f);
            public static readonly Color Red = new(1f, 0.42f, 0.42f);
            public static readonly Color Gray = new(0.6f, 0.6f, 0.6f);
            public static readonly Color Selection = EditorGUIUtility.isProSkin ? new Color(0.24f, 0.37f, 0.55f, 0.55f) : new Color(0.55f, 0.7f, 0.95f, 0.5f);
            public static readonly Color Hover = EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.06f) : new Color(0f, 0f, 0f, 0.06f);
            public static readonly Color Stripe = EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.025f) : new Color(0f, 0f, 0f, 0.03f);
            public static readonly Color Header = EditorGUIUtility.isProSkin ? new Color(0.35f, 0.55f, 0.9f, 0.14f) : new Color(0.35f, 0.55f, 0.9f, 0.12f);
            public static readonly Color Line = EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.07f) : new Color(0f, 0f, 0f, 0.1f);

            readonly List<Texture2D> textures = new();
            public readonly GUIStyle Card;
            public readonly GUIStyle Sidebar;
            public readonly GUIStyle Title;
            public readonly GUIStyle Section;
            public readonly GUIStyle Caption;
            public readonly GUIStyle Body;
            public readonly GUIStyle Hint;
            public readonly GUIStyle ItemTitle;
            public readonly GUIStyle Badge;
            public readonly GUIStyle Mono;
            public readonly GUIStyle MonoBold;
            public readonly GUIStyle Cell;
            public readonly GUIStyle CellBold;
            public readonly GUIStyle CellDim;
            public readonly GUIStyle Center;
            public readonly GUIStyle Foldout;
            public readonly GUIStyle FlatButton;
            public readonly GUIStyle ToolbarTitle;

            // tạo style một lần cho cửa sổ
            public Styles()
            {
                var pro = EditorGUIUtility.isProSkin;
                Card = new GUIStyle { padding = new RectOffset(12, 12, 10, 10), normal = { background = Tex(pro ? new Color(0.25f, 0.25f, 0.25f) : new Color(0.9f, 0.9f, 0.9f)) } };
                Sidebar = new GUIStyle { padding = new RectOffset(8, 8, 8, 8), normal = { background = Tex(pro ? new Color(0.17f, 0.17f, 0.17f) : new Color(0.8f, 0.8f, 0.8f)) } };
                Title = new GUIStyle(EditorStyles.textField) { fontSize = 16, fontStyle = FontStyle.Bold, fixedHeight = 26, normal = { background = null }, focused = { background = Tex(pro ? new Color(0.18f, 0.18f, 0.18f) : Color.white) } };
                Section = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
                Caption = new GUIStyle(EditorStyles.miniBoldLabel) { normal = { textColor = Gray } };
                Body = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true };
                Hint = new GUIStyle(EditorStyles.miniLabel) { wordWrap = false, clipping = TextClipping.Clip, normal = { textColor = Gray } };
                ItemTitle = new GUIStyle(EditorStyles.boldLabel) { clipping = TextClipping.Clip };
                Badge = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } };
                Mono = new GUIStyle(EditorStyles.label) { clipping = TextClipping.Clip };
                MonoBold = new GUIStyle(Mono) { fontStyle = FontStyle.Bold };
                Cell = new GUIStyle(EditorStyles.label) { clipping = TextClipping.Clip, padding = new RectOffset(6, 4, 2, 2), alignment = TextAnchor.MiddleLeft };
                CellBold = new GUIStyle(Cell) { fontStyle = FontStyle.Bold };
                CellDim = new GUIStyle(Cell) { normal = { textColor = Gray }, fontStyle = FontStyle.Italic };
                Center = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Gray } };
                Foldout = new GUIStyle(EditorStyles.foldout) { richText = true, fontStyle = FontStyle.Bold };
                FlatButton = new GUIStyle(EditorStyles.miniButton) { fixedHeight = 22 };
                ToolbarTitle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft };
            }

            // texture 1x1 làm nền
            Texture2D Tex(Color color)
            {
                var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                t.SetPixel(0, 0, color);
                t.Apply();
                textures.Add(t);
                return t;
            }

            // huỷ texture đã tạo
            public void Dispose()
            {
                foreach (var t in textures)
                    if (t) DestroyImmediate(t);
                textures.Clear();
            }
        }

        #endregion
    }
}
