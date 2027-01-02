using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow : EditorWindow
    {
        const string SheetFolder = "Assets/Editor/VTCSheetImporter";
        const float RowHeight = 22f;
        const float SheetsWidth = 190f;
        const float SheetsRailWidth = 66f;
        const float TabsWidth = 210f;
        const float TabsNarrowWidth = 170f;
        const float NarrowWidth = 900f;
        const float NumberWidth = 40f;
        const int WidthSample = 200;

        enum Page { Guide, Settings, Sheet }
        enum Detail { Data, Columns, Config, Check }
        enum TabState { Skipped, Problem, HeaderError, NoScript, Outdated, NoAsset, AssetOutdated, Ready }

        sealed class TabInfo
        {
            public TabState State;
            public string Message;
            public int DataRows;
            public List<SheetColumn> Columns;
            public float[] Widths;
            public AssetDiff Diff;
        }

        readonly List<SheetSource> sources = new();
        readonly Dictionary<SheetTab, TabInfo> infos = new();
        Page page = Page.Guide;
        Detail detail = Detail.Data;
        SheetSource current;
        string search = string.Empty;
        string guideSearch = string.Empty;
        Vector2 sheetsScroll;
        Vector2 tabsScroll;
        Vector2 pageScroll;
        Vector2 gridScroll;
        Vector2 detailScroll;
        Styles ui;

        bool Narrow => position.width < NarrowWidth;

        // mở cửa sổ từ menu VTC
        [MenuItem("VTC/Sheet Importer &#g", priority = 70)]
        static void Open() => GetWindow<SheetImporterWindow>().minSize = new Vector2(640, 420);

        // nạp danh sách sheet, bật sự kiện rê chuột
        void OnEnable()
        {
            titleContent = new GUIContent("Sheet Importer", EditorGUIUtility.IconContent("d_Grid.Default").image);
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
            if (Event.current.type == EventType.MouseMove) Repaint();
            HandleFindKeys();
            DrawToolbar();
            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                DrawSheetsPane();
                if (page == Page.Sheet && current) DrawSheetPage(current);
                else DrawStaticPage();
            }
        }

        // trang Hướng dẫn hoặc Cài đặt chiếm hai cột phải
        void DrawStaticPage()
        {
            using (new EditorGUILayout.VerticalScope(ui.Pane3, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                pageScroll = EditorGUILayout.BeginScrollView(pageScroll);
                GUILayout.Space(10);
                if (page == Page.Settings) DrawSettings();
                else DrawGuide();
                EditorGUILayout.EndScrollView();
            }
        }

        #region Toolbar & sheets pane

        // thanh trên cùng: tên tool, trạng thái credential, trang chung
        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(ui.Toolbar))
            {
                GUILayout.Label("VTC Sheet Importer", ui.ToolbarTitle);
                GUILayout.FlexibleSpace();
                var email = GoogleSheetClient.ServiceEmail;
                var old = GUI.contentColor;
                var broken = email == null && GoogleSheetClient.HasKey;
                GUI.contentColor = broken ? Styles.Orange : Styles.Green;
                var content = email != null ? new GUIContent(Narrow ? "● credential OK" : "● " + email, "Service account đang dùng: " + email)
                    : broken ? new GUIContent("● File key lỗi", "Không đọc được file key, bấm để chọn file khác")
                    : new GUIContent(Narrow ? "● Chỉ đọc" : "● " + ReadOnlyMode, "Tải được sheet mở \"Anyone with the link: Viewer\". Bấm để chọn key nếu muốn ghi lên Google hoặc đọc sheet riêng tư");
                if (Small(content)) page = Page.Settings;
                GUI.contentColor = old;
                if (Nav(page == Page.Guide, new GUIContent("Hướng dẫn"), GUILayout.Width(78))) page = Page.Guide;
                if (Nav(page == Page.Settings, new GUIContent("Cài đặt"), GUILayout.Width(62))) page = Page.Settings;
            }
        }

        // cột 1: danh sách sheet
        void DrawSheetsPane()
        {
            var narrow = Narrow;
            using (new EditorGUILayout.VerticalScope(ui.Pane1, GUILayout.Width(narrow ? SheetsRailWidth : SheetsWidth), GUILayout.ExpandHeight(true)))
            {
                GUILayout.Space(8);
                if (!narrow)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Space(8);
                        search = SearchField(search);
                        GUILayout.Space(8);
                    }
                    GUILayout.Space(6);
                    GUILayout.Label($"   SHEETS · {sources.Count}", ui.Caption);
                }
                sheetsScroll = EditorGUILayout.BeginScrollView(sheetsScroll, GUIStyle.none, narrow ? GUIStyle.none : GUI.skin.verticalScrollbar);
                foreach (var s in sources)
                    if (narrow || string.IsNullOrEmpty(search) || s.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) DrawSheetItem(s, narrow);
                if (sources.Count == 0 && !narrow) GUILayout.Label("   Chưa có sheet nào.", ui.Hint);
                EditorGUILayout.EndScrollView();
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(narrow ? 4 : 8);
                    using (new EditorGUILayout.VerticalScope())
                    {
                        if (Secondary(new GUIContent(narrow ? "+" : "+  Thêm sheet", "Thêm sheet"))) CreateSheet("New Sheet");
                        if (Small(new GUIContent(narrow ? "N" : "Nhập cấu hình từ Naba", "Nhập cấu hình từ Naba"))) ImportFromNaba();
                    }
                    GUILayout.Space(narrow ? 4 : 8);
                }
                GUILayout.Space(8);
            }
            VLine(GUILayoutUtility.GetLastRect());
        }

        // một sheet trong danh sách, chuột phải để có thêm lệnh
        void DrawSheetItem(SheetSource s, bool narrow)
        {
            var rect = GUILayoutUtility.GetRect(10, narrow ? 34 : 38, GUILayout.ExpandWidth(true));
            var selected = page == Page.Sheet && current == s;
            RowBack(rect, selected);

            var info = s.Tabs.Count == 0 ? "chưa tải" : $"{s.Tabs.Count} tab · {s.LoadedAt}";
            if (narrow) GUI.Label(rect, new GUIContent(s.name.Substring(0, Mathf.Min(4, s.name.Length)), $"{s.name}\n{info}"), selected ? ui.CenterBold : ui.CenterItem);
            else
            {
                GUI.Label(new Rect(rect.x + 12, rect.y + 3, rect.width - 16, 18), s.name, selected ? ui.ItemBold : ui.Item);
                GUI.Label(new Rect(rect.x + 12, rect.y + 19, rect.width - 16, 15), info, ui.Hint);
            }

            var e = Event.current;
            if (e.type != EventType.MouseDown || !rect.Contains(e.mousePosition)) return;
            if (e.button == 1) SheetMenu(s);
            else Select(s);
            e.Use();
        }

        // chọn sheet để xem
        void Select(SheetSource s)
        {
            if (!s) return;
            current = s;
            page = Page.Sheet;
            gridScroll = Vector2.zero;
            detailScroll = Vector2.zero;
            var configured = !string.IsNullOrEmpty(s.SpreadsheetId) && AssetDatabase.IsValidFolder(s.ScriptFolder) && AssetDatabase.IsValidFolder(s.AssetFolder);
            if (!configured || s.Tabs.Count == 0) detail = Detail.Config;
            else if (detail == Detail.Config) detail = Detail.Data;
            AutoCheckRemote(s);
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

        // xoá cấu hình sheet, giữ script và asset đã sinh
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

        // thanh sheet phía trên, bên dưới là cột tab và cột chi tiết
        void DrawSheetPage(SheetSource s)
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                DrawSheetBar(s);
                using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
                {
                    DrawTabsPane(s);
                    DrawDetailPane(s);
                }
            }
        }

        // tên sheet, thông tin tải và các nút chạy cho cả sheet
        void DrawSheetBar(SheetSource s)
        {
            using (new EditorGUILayout.HorizontalScope(ui.Bar))
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.MinWidth(120), GUILayout.MaxWidth(300)))
                {
                    EditorGUI.BeginChangeCheck();
                    var newName = EditorGUILayout.DelayedTextField(s.name, ui.Title, GUILayout.Height(22));
                    if (EditorGUI.EndChangeCheck() && !string.IsNullOrWhiteSpace(newName))
                    {
                        AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(s), newName.Trim());
                        Reload();
                    }
                    GUILayout.Label(s.Tabs.Count == 0 ? "  Chưa tải dữ liệu" : $"  {s.Tabs.Count} tab · tải lúc {s.LoadedAt}", ui.Hint, GUILayout.MinWidth(0));
                }
                GUILayout.FlexibleSpace();
                var hasId = !string.IsNullOrEmpty(s.SpreadsheetId);
                using (new EditorGUI.DisabledScope(!hasId))
                {
                    if (Secondary(new GUIContent(EditorGUIUtility.IconContent("d_BuildSettings.Web.Small").image, "Mở sheet trên trình duyệt"), GUILayout.Width(34))) Application.OpenURL(s.Url);
                    if (Secondary(new GUIContent(" Tải sheet", EditorGUIUtility.IconContent("d_Refresh").image, "Tải mọi tab từ Google"))) Load(s);
                }
                using (new EditorGUI.DisabledScope(!hasId || s.Tabs.Count == 0))
                    if (Secondary(new GUIContent("Kiểm tra Google", "Hỏi lại Google xem tab nào đã có, tab nào chưa được tạo"))) CheckRemote(s);
                using (new EditorGUI.DisabledScope(s.Tabs.Count == 0))
                    if (Secondary(new GUIContent("Kiểm tra enum", "Tìm giá trị enum trên sheet không có trong code, chọn sửa sheet hoặc sửa enum"))) CheckEnums(s);
            }
            var bar = GUILayoutUtility.GetLastRect();
            EditorGUI.DrawRect(new Rect(bar.x, bar.yMax - 1, bar.width, 1), Styles.Line);
        }

        // thanh đáy: xoá tab đang chọn ở góc trái, nút chạy cho cả sheet ở bên phải
        void DrawSheetFoot(SheetSource s, SheetTab tab)
        {
            using (new EditorGUILayout.HorizontalScope(ui.Foot))
            {
                // để xa các nút hay bấm vì đây là lệnh xoá trên Google thật
                if (tab != null && s.RemoteKnown && !s.IsLocalOnly(tab))
                    if (Secondary(new GUIContent("Xoá tab trên Google", $"Xoá hẳn tab \"{tab.Name}\" trên Google Sheet thật, phải gõ lại tên tab để xác nhận"))) AskDeleteRemoteTab(s, tab);
                GUILayout.FlexibleSpace();
                if (!Narrow) GUILayout.Label("Áp dụng cho mọi tab", ui.Hint, GUILayout.Height(26));
                using (new EditorGUI.DisabledScope(s.Tabs.Count == 0))
                {
                    if (Secondary(new GUIContent("Generate All Script", "Sinh class cho mọi tab"))) Run(() => SheetGenerator.GenerateScripts(s, s.Tabs).Show("Generate All Script"));
                    if (Primary(new GUIContent("Generate All Asset", "Đổ dữ liệu mọi tab vào ScriptableObject"))) Run(() => SheetGenerator.GenerateAssets(s, s.Tabs).Show("Generate All Asset"));
                }
            }
            var foot = GUILayoutUtility.GetLastRect();
            EditorGUI.DrawRect(new Rect(foot.x, foot.y, foot.width, 1), Styles.Line);
        }

        // cột 2: các tab của sheet kèm chấm trạng thái
        void DrawTabsPane(SheetSource s)
        {
            using (new EditorGUILayout.VerticalScope(ui.Pane2, GUILayout.Width(Narrow ? TabsNarrowWidth : TabsWidth), GUILayout.ExpandHeight(true)))
            {
                GUILayout.Space(8);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("   TABS", ui.Caption);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label("DÒNG   ", ui.Caption);
                }
                tabsScroll = EditorGUILayout.BeginScrollView(tabsScroll, GUIStyle.none, GUI.skin.verticalScrollbar);
                if (s.Tabs.Count == 0) GUILayout.Label("   Bấm Tải sheet hoặc\n   + Thêm tab.", ui.Hint, GUILayout.Height(34));
                for (int i = 0; i < s.Tabs.Count; i++) DrawTabItem(s, i);
                EditorGUILayout.EndScrollView();
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(8);
                    if (Secondary(new GUIContent("+  Thêm tab", "Tạo tab mới trong tool, sửa xong thì đẩy lên Google"))) AddTab(s);
                    GUILayout.Space(8);
                }
                DrawLegend();
            }
            VLine(GUILayoutUtility.GetLastRect());
            HandleTabKeys(s);
        }

        // một tab trong cột 2
        void DrawTabItem(SheetSource s, int index)
        {
            var tab = s.Tabs[index];
            var info = Info(s, tab);
            var rect = GUILayoutUtility.GetRect(10, 28, GUILayout.ExpandWidth(true));
            var selected = s.SelectedTab == index;
            RowBack(rect, selected);

            Dot(new Rect(rect.x + 8, rect.y, 16, rect.height), StateColor(info.State));
            var style = info.State == TabState.Skipped ? ui.CellDim : selected ? ui.ItemBold : ui.Item;
            var localOnly = s.IsLocalOnly(tab);
            var old = GUI.contentColor;
            if (localOnly) GUI.contentColor = Styles.Orange;
            GUI.Label(new Rect(rect.x + 26, rect.y, rect.width - 70, rect.height), new GUIContent(localOnly ? "+ " + tab.Name : tab.Name, localOnly ? $"Chưa có trên Google · {StateText(info.State)}" : StateText(info.State)), style);
            GUI.contentColor = old;
            GUI.Label(new Rect(rect.xMax - 46, rect.y, 36, rect.height), info.DataRows.ToString(), ui.Right);

            var e = Event.current;
            if (e.type != EventType.MouseDown || !rect.Contains(e.mousePosition)) return;
            if (e.button == 1) TabMenu(s, tab, info);
            else SelectTab(s, index);
            e.Use();
        }

        // chú thích màu chấm ở cuối cột tab
        void DrawLegend()
        {
            GUILayout.Space(4);
            foreach (var state in new[] { TabState.Ready, TabState.AssetOutdated, TabState.NoAsset, TabState.NoScript, TabState.Outdated, TabState.HeaderError })
            {
                var r = GUILayoutUtility.GetRect(10, 15, GUILayout.ExpandWidth(true));
                Dot(new Rect(r.x + 8, r.y, 16, r.height), StateColor(state));
                GUI.Label(new Rect(r.x + 26, r.y, r.width - 26, r.height), StateText(state), ui.Hint);
            }
            var last = GUILayoutUtility.GetRect(10, 15, GUILayout.ExpandWidth(true));
            var old = GUI.contentColor;
            GUI.contentColor = Styles.Orange;
            GUI.Label(new Rect(last.x + 10, last.y, last.width - 10, last.height), "+ chưa có trên Google", ui.Hint);
            GUI.contentColor = old;
            GUILayout.Space(8);
        }

        // chọn tab và đưa lưới về đầu
        void SelectTab(SheetSource s, int index)
        {
            s.SelectedTab = index;
            gridScroll = Vector2.zero;
            detailScroll = Vector2.zero;
            if (detail == Detail.Config && s.Tabs.Count > 0) detail = Detail.Data;
            GUI.FocusControl(null);
        }

        // phím lên/xuống để đổi tab khi không gõ chữ
        void HandleTabKeys(SheetSource s)
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown || GUIUtility.keyboardControl != 0 || s.Tabs.Count == 0) return;
            if (e.keyCode != KeyCode.UpArrow && e.keyCode != KeyCode.DownArrow) return;
            SelectTab(s, Mathf.Clamp(s.SelectedTab + (e.keyCode == KeyCode.UpArrow ? -1 : 1), 0, s.Tabs.Count - 1));
            e.Use();
        }

        // menu chuột phải của một tab
        void TabMenu(SheetSource s, SheetTab tab, TabInfo info)
        {
            var menu = new GenericMenu();
            var canScript = info.State >= TabState.NoScript;
            var canAsset = info.State >= TabState.NoAsset;
            AddItem(menu, "Generate Script", canScript, () => Run(() => SheetGenerator.GenerateScripts(s, new[] { tab }).Show("Generate Script")));
            AddItem(menu, "Generate Asset", canAsset, () => Run(() => SheetGenerator.GenerateAssets(s, new[] { tab }).Show("Generate Asset")));
            menu.AddSeparator("");
            AddItem(menu, "Hiện script", canAsset, () => Ping($"{s.ScriptFolder}/{tab.ClassName}Data.cs"));
            AddItem(menu, "Hiện asset", info.State >= TabState.AssetOutdated, () => Ping($"{s.AssetFolder}/{tab.AssetName}.asset"));
            AddItem(menu, "Copy tên class", !string.IsNullOrEmpty(tab.ClassName), () => EditorGUIUtility.systemCopyBuffer = tab.ClassName + "Data");
            menu.ShowAsContext();
        }

        // thêm mục menu, mờ đi khi không dùng được
        static void AddItem(GenericMenu menu, string label, bool enabled, GenericMenu.MenuFunction action)
        {
            if (enabled) menu.AddItem(new GUIContent(label), false, action);
            else menu.AddDisabledItem(new GUIContent(label));
        }

        // nháy asset trong Project
        static void Ping(string path) => EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));

        // cột 3: tiêu đề tab, các tab con và nội dung
        void DrawDetailPane(SheetSource s)
        {
            using (new EditorGUILayout.VerticalScope(ui.Pane3, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                var hasTab = s.Tabs.Count > 0;
                if (!hasTab) detail = Detail.Config;
                var tab = hasTab ? s.Tabs[s.SelectedTab = Mathf.Clamp(s.SelectedTab, 0, s.Tabs.Count - 1)] : null;
                var info = hasTab ? Info(s, tab) : null;

                GUILayout.Space(8);
                if (hasTab) DrawTabHeader(s, tab, info);
                DrawSubTabs(info);

                if (detail == Detail.Data && hasTab)
                {
                    DrawFindBar(tab, info);
                    DrawGrid(s, tab, info);
                }
                else
                {
                    detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
                    GUILayout.Space(8);
                    if (detail == Detail.Columns && hasTab) DrawColumns(s, tab, info);
                    else if (detail == Detail.Check && hasTab) DrawCheck(s);
                    else DrawConfig(s);
                    GUILayout.Space(8);
                    EditorGUILayout.EndScrollView();
                }
                DrawEditBar(s);
                DrawSheetFoot(s, tab);
            }
        }

        // tên tab, nhãn trạng thái, lời nhắc và nút Script/Asset
        void DrawTabHeader(SheetSource s, SheetTab tab, TabInfo info)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12);
                GUILayout.Label(tab.Name, ui.Section, GUILayout.ExpandWidth(false));
                var pill = GUILayoutUtility.GetRect(new GUIContent(StateText(info.State)), ui.Pill, GUILayout.Width(150), GUILayout.Height(20));
                Pill(pill, StateText(info.State), StateColor(info.State));
                GUILayout.FlexibleSpace();
                var canScript = info.State >= TabState.NoScript;
                var canAsset = info.State >= TabState.NoAsset;
                var scriptFirst = info.State == TabState.NoScript || info.State == TabState.Outdated;
                using (new EditorGUI.DisabledScope(!canScript))
                {
                    var script = new GUIContent("Script", "Generate Script cho tab này");
                    if (scriptFirst ? Primary(script, GUILayout.Width(80)) : Secondary(script, GUILayout.Width(80))) Run(() => SheetGenerator.GenerateScripts(s, new[] { tab }).Show("Generate Script"));
                }
                using (new EditorGUI.DisabledScope(!canAsset))
                {
                    var asset = new GUIContent("Asset", "Generate Asset cho tab này");
                    var assetFirst = info.State == TabState.NoAsset || info.State == TabState.AssetOutdated;
                    if (assetFirst ? Primary(asset, GUILayout.Width(80)) : Secondary(asset, GUILayout.Width(80))) Run(() => SheetGenerator.GenerateAssets(s, new[] { tab }).Show("Generate Asset"));
                }
                GUILayout.Space(10);
            }
            var line = string.IsNullOrEmpty(tab.ClassName) ? "" : $"{tab.ClassName}Data.cs  →  {tab.AssetName}.asset";
            if (!string.IsNullOrEmpty(info.Message)) line += (line.Length > 0 ? "     " : "") + $"<color=#{ColorUtility.ToHtmlStringRGB(StateColor(info.State))}>{info.Message}</color>";
            var autoCount = info.Columns?.FindAll(c => c.AutoRule != null).Count ?? 0;
            if (autoCount > 0) line += (line.Length > 0 ? "     " : "") + $"<color=#{ColorUtility.ToHtmlStringRGB(Styles.Accent)}>{autoCount} cột enum trùng tên, tool đã tự chọn</color>";
            if (s.RemoteKnown)
            {
                var localOnly = s.IsLocalOnly(tab);
                line += (line.Length > 0 ? "     " : "") + $"<color=#{ColorUtility.ToHtmlStringRGB(localOnly ? Styles.Orange : Styles.Green)}>{(localOnly ? "chưa có trên Google" : "đã có trên Google")}</color>";
                if (s.RemoteCheckedAt != null) line += $" (kiểm tra {s.RemoteCheckedAt})";
            }
            // MinWidth(0): chữ dài bị cắt bớt thay vì đẩy cột rộng ra ngoài cửa sổ và che các nút căn phải
            GUILayout.Label(new GUIContent("    " + line, line), ui.Hint, GUILayout.MinWidth(0), GUILayout.ExpandWidth(true));
            GUILayout.Space(4);
            if (s.IsLocalOnly(tab)) DrawLocalTabBar(s, tab);
        }

        // thanh tab con Dữ liệu / Cột / Cấu hình
        void DrawSubTabs(TabInfo info)
        {
            var rect = GUILayoutUtility.GetRect(10, 26, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1, rect.width, 1), Styles.Line);
            var x = rect.x + 8;
            var columns = info?.Columns?.Count ?? 0;
            var labels = new[] { ("Dữ liệu", Detail.Data, info != null), ($"Cột ({columns})", Detail.Columns, info != null), ("Cấu hình", Detail.Config, true), (issues != null && issuesSource == current && issues.Count > 0 ? $"Kiểm tra ({issues.Count})" : "Kiểm tra", Detail.Check, info != null) };
            foreach (var (label, value, enabled) in labels)
            {
                var style = detail == value ? ui.SubTabOn : ui.SubTab;
                var w = style.CalcSize(new GUIContent(label)).x;
                var r = new Rect(x, rect.y, w, rect.height - 1);
                using (new EditorGUI.DisabledScope(!enabled))
                    if (GUI.Button(r, label, style)) detail = value;
                if (detail == value) EditorGUI.DrawRect(new Rect(r.x + 6, r.yMax - 2, r.width - 12, 2), Styles.Accent);
                x += w + 4;
            }
            if (detail != Detail.Data || info == null) return;
            var find = new Rect(rect.xMax - 60, rect.y + 3, 50, 18);
            if (GUI.Button(find, new GUIContent("Tìm", "Tìm trong bảng của tab này (Ctrl+F)"), ui.Mini)) OpenFind();
            var hint = new Rect(x + 8, rect.y, Mathf.Max(0, find.x - x - 16), rect.height - 1);
            if (info.Diff != null) GUI.Label(hint, new GUIContent($"<color=#{ColorUtility.ToHtmlStringRGB(Styles.Yellow)}>{info.Diff.Summary}</color> · giá trị asset → giá trị mới", "So với asset đã sinh. Ô đổi có viền vàng, dòng mới nền xanh. Bấm Asset để cập nhật."), ui.Hint);
            else if (!Narrow) GUI.Label(hint, "Bấm đúp hoặc Enter để sửa ô", ui.Hint);
        }

        // bảng dữ liệu toàn sheet, cố định 2 dòng đầu và cột số dòng, chỉ vẽ phần đang thấy
        void DrawGrid(SheetSource s, SheetTab tab, TabInfo info)
        {
            var area = GUILayoutUtility.GetRect(10, 10, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Layout) return;
            var widths = Widths(tab, info);
            var total = 0f;
            foreach (var w in widths) total += w;
            var headH = RowHeight * 3;
            var bodyRows = Mathf.Max(0, tab.Rows.Count - 2);
            var body = new Rect(area.x + NumberWidth, area.y + headH, area.width - NumberWidth, area.height - headH);
            var content = new Rect(0, 0, Mathf.Max(total, body.width - 16), bodyRows * RowHeight);
            if (scrollToEnd) gridScroll.x = Mathf.Max(0, total - body.width + 16);
            scrollToEnd = false;
            ScrollToSelected(tab, widths, body);

            EditorGUI.DrawRect(new Rect(area.x, area.y, area.width, headH), Styles.Header);
            GUI.BeginClip(new Rect(body.x, area.y, body.width - 14, headH));
            var x = -gridScroll.x;
            for (int c = 0; c < widths.Length; c++)
            {
                if (x + widths[c] >= 0 && x <= body.width)
                {
                    GUI.Label(new Rect(x, 0, widths[c], RowHeight), SheetGenerator.Letter(c), ui.Center);
                    var col = info.Columns?.Find(k => k.Index == c);
                    var header = tab.Rows.Count > 1 ? tab.Rows[1].Get(c) : string.Empty;
                    DrawFindHit(tab, new Rect(x, RowHeight, widths[c] - 1, RowHeight), 0, c);
                    GUI.Label(new Rect(x, RowHeight, widths[c], RowHeight), tab.Rows[0].Get(c), ui.CellBold);
                    var headerEdit = s.Edits.Count > 0 ? s.FindEdit(tab, 1, c) : null;
                    if (headerEdit != null) EditorGUI.DrawRect(new Rect(x, RowHeight * 2, widths[c] - 1, RowHeight), new Color(Styles.Yellow.r, Styles.Yellow.g, Styles.Yellow.b, 0.22f));
                    DrawFindHit(tab, new Rect(x, RowHeight * 2, widths[c] - 1, RowHeight), 1, c);
                    var oldColor = GUI.contentColor;
                    if (col != null) GUI.contentColor = col.Valid ? Color.white : Styles.Red;
                    GUI.Label(new Rect(x, RowHeight * 2, widths[c], RowHeight), new GUIContent(header, (headerEdit != null ? $"Gốc: {headerEdit.Old}\n" : "") + (col == null ? "cột ghi chú, bỏ qua" : col.Valid ? col.Describe : col.Error)), col == null ? ui.CellDim : ui.CellBold);
                    GUI.contentColor = oldColor;
                    EditorGUI.DrawRect(new Rect(x + widths[c] - 1, RowHeight, 1, RowHeight * 2), Styles.GridLine);
                    if (c == 0) GridCellInput(s, tab, new Rect(x, RowHeight, widths[c] - 1, RowHeight), 0, c);
                    if (tab.Rows.Count > 1) GridCellInput(s, tab, new Rect(x, RowHeight * 2, widths[c] - 1, RowHeight), 1, c);
                }
                x += widths[c];
            }
            GUI.EndClip();
            GUI.Label(new Rect(area.x, area.y + RowHeight, NumberWidth, RowHeight), "1", ui.Center);
            GUI.Label(new Rect(area.x, area.y + RowHeight * 2, NumberWidth, RowHeight), "2", ui.Center);
            EditorGUI.DrawRect(new Rect(area.x, area.y + headH - 1, area.width, 1), Styles.Line);
            EditorGUI.DrawRect(new Rect(area.x + NumberWidth - 1, area.y, 1, area.height), Styles.Line);

            var first = Mathf.Max(0, Mathf.FloorToInt(gridScroll.y / RowHeight));
            var last = Mathf.Min(bodyRows, first + Mathf.CeilToInt(body.height / RowHeight) + 1);
            GUI.BeginClip(new Rect(area.x, body.y, NumberWidth, body.height));
            for (int r = first; r < last; r++) GUI.Label(new Rect(0, r * RowHeight - gridScroll.y, NumberWidth, RowHeight), (r + 3).ToString(), ui.Center);
            GUI.EndClip();

            var fade = info.Diff != null ? DiffFade(tab) : 0f;
            gridScroll = GUI.BeginScrollView(body, gridScroll, content);
            for (int r = first; r < last; r++)
            {
                var row = tab.Rows[r + 2];
                var y = r * RowHeight;
                var skipped = row.Get(0).TrimStart().StartsWith("#");
                if (r % 2 == 1) EditorGUI.DrawRect(new Rect(0, y, content.width, RowHeight), Styles.Stripe);
                if (info.Diff != null && info.Diff.NewRows.Contains(r + 2)) EditorGUI.DrawRect(new Rect(0, y, content.width, RowHeight), new Color(Styles.Green.r, Styles.Green.g, Styles.Green.b, 0.14f * fade));
                var cx = 0f;
                for (int c = 0; c < widths.Length; c++)
                {
                    if (cx + widths[c] >= gridScroll.x && cx <= gridScroll.x + body.width)
                    {
                        var text = row.Get(c);
                        var cell = new Rect(cx, y, widths[c] - 1, RowHeight);
                        var edit = s.Edits.Count > 0 ? s.FindEdit(tab, r + 2, c) : null;
                        if (edit != null) EditorGUI.DrawRect(cell, new Color(Styles.Yellow.r, Styles.Yellow.g, Styles.Yellow.b, 0.22f));
                        DrawFindHit(tab, cell, r + 2, c);
                        (string Old, string New) change = default;
                        var changed = info.Diff != null && info.Diff.Cells.TryGetValue((r + 2, c), out change);
                        var label = edit != null ? new GUIContent(text, $"Gốc: {edit.Old}") : text.Length > 30 ? new GUIContent(text, text) : new GUIContent(text);
                        if (changed) DrawChange(cell, change.Old, string.IsNullOrWhiteSpace(text) ? change.New : text, edit?.Old, fade);
                        else GUI.Label(cell, label, skipped ? ui.CellDim : ui.Cell);
                        EditorGUI.DrawRect(new Rect(cx + widths[c] - 1, y, 1, RowHeight), Styles.GridLine);
                        GridCellInput(s, tab, cell, r + 2, c);
                    }
                    cx += widths[c];
                }
                EditorGUI.DrawRect(new Rect(0, y + RowHeight - 1, content.width, 1), Styles.GridLine);
            }
            if (bodyRows == 0) GUI.Label(new Rect(8, 8, 300, 20), "Tab chưa có dòng dữ liệu nào.", ui.Hint);
            GUI.EndScrollView();
        }

        const double DiffFadeTime = 0.3;
        readonly Dictionary<SheetTab, double> diffShownAt = new();

        // độ hiện 0..1 của các ô đổi, chạy một lần khi tab lần đầu hiện ô đổi sau Tải sheet
        float DiffFade(SheetTab tab)
        {
            var now = EditorApplication.timeSinceStartup;
            if (!diffShownAt.TryGetValue(tab, out var start)) diffShownAt[tab] = start = now;
            var t = Mathf.Clamp01((float)((now - start) / DiffFadeTime));
            if (t < 1f) Repaint();
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        // ô khác asset: viền vàng, giá trị trong asset gạch ngang rồi mũi tên và giá trị mới
        void DrawChange(Rect cell, string old, string now, string loaded, float fade)
        {
            Outline(cell, Styles.Yellow);
            if (string.IsNullOrEmpty(old)) old = "trống";
            if (string.IsNullOrWhiteSpace(now)) now = "trống";
            var tooltip = $"Asset: {old}\nTrong tool: {now}" + (loaded != null ? $"\nLúc tải: {loaded}" : "");
            var oldWidth = Mathf.Min(ui.CellDim.CalcSize(new GUIContent(old)).x, cell.width * 0.5f);
            var shift = -6f * (1f - fade);
            var color = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * fade);
            GUI.Label(new Rect(cell.x + shift, cell.y, oldWidth, cell.height), old, ui.CellDim);
            EditorGUI.DrawRect(new Rect(cell.x + shift + 5, cell.y + cell.height / 2, oldWidth - 8, 1), Styles.Gray);
            GUI.color = color;
            var content = GUI.contentColor;
            GUI.contentColor = Styles.Gray;
            GUI.Label(new Rect(cell.x + oldWidth, cell.y, DiffArrowWidth, cell.height), "→", ui.Center);
            GUI.contentColor = Styles.Yellow;
            GUI.Label(new Rect(cell.x + oldWidth + DiffArrowWidth, cell.y, Mathf.Max(0, cell.width - oldWidth - DiffArrowWidth), cell.height), now, ui.CellBold);
            GUI.contentColor = content;
            GUI.Label(cell, new GUIContent(string.Empty, tooltip), GUIStyle.none);
        }

        const float DiffArrowWidth = 14f;

        // độ rộng từng cột theo nội dung, cache theo tab
        float[] Widths(SheetTab tab, TabInfo info)
        {
            if (info.Widths != null) return info.Widths;
            var cols = 0;
            foreach (var r in tab.Rows) cols = Mathf.Max(cols, r.Cells.Count);
            var widths = new float[cols];
            var probe = new GUIContent();
            for (int c = 0; c < cols; c++)
            {
                var w = 60f;
                for (int r = 0; r < tab.Rows.Count && r < WidthSample; r++)
                {
                    probe.text = tab.Rows[r].Get(c);
                    if (probe.text.Length == 0) continue;
                    w = Mathf.Max(w, (r < 2 ? ui.CellBold : ui.Cell).CalcSize(probe).x + 8);
                }
                widths[c] = Mathf.Min(w, 260f);
            }
            // cột có ô đổi cần chỗ cho cả giá trị trong asset lẫn giá trị mới
            if (info.Diff != null)
                foreach (var pair in info.Diff.Cells)
                {
                    var c = pair.Key.column;
                    if (c >= cols) continue;
                    probe.text = string.IsNullOrEmpty(pair.Value.Old) ? "trống" : pair.Value.Old;
                    var w = ui.CellDim.CalcSize(probe).x;
                    probe.text = string.IsNullOrEmpty(pair.Value.New) ? "trống" : pair.Value.New;
                    // giá trị cũ chỉ được chiếm nửa ô nên ô phải rộng ít nhất gấp đôi giá trị cũ
                    w = Mathf.Max(w * 2f, w + DiffArrowWidth + ui.CellBold.CalcSize(probe).x) + 8;
                    widths[c] = Mathf.Max(widths[c], Mathf.Min(w, 380f));
                }
            info.Widths = widths;
            return widths;
        }

        // bảng cột: header, kiểu C#, field và giá trị mẫu
        void DrawColumns(SheetSource s, SheetTab tab, TabInfo info)
        {
            if (info.Columns == null)
            {
                GUILayout.Label("    " + info.Message, ui.Body);
                return;
            }
            var head = GUILayoutUtility.GetRect(10, 20, GUILayout.ExpandWidth(true));
            var cells = ColumnRects(head);
            GUI.Label(cells[1], "HEADER", ui.Caption);
            GUI.Label(cells[2], "KIỂU C#", ui.Caption);
            GUI.Label(cells[3], "FIELD", ui.Caption);
            GUI.Label(cells[4], "GIÁ TRỊ DÒNG 3", ui.Caption);
            EditorGUI.DrawRect(new Rect(head.x + 10, head.yMax - 1, head.width - 20, 1), Styles.Line);

            var sample = tab.Rows.Count > 2 ? tab.Rows[2] : null;
            for (int i = 0; i < info.Columns.Count; i++)
            {
                var col = info.Columns[i];
                var rect = GUILayoutUtility.GetRect(10, RowHeight + 2, GUILayout.ExpandWidth(true));
                if (i % 2 == 1) EditorGUI.DrawRect(new Rect(rect.x + 10, rect.y, rect.width - 20, rect.height), Styles.Stripe);
                cells = ColumnRects(rect);
                EditorGUI.DrawRect(new Rect(cells[0].x, cells[0].y + 3, 24, rect.height - 6), Styles.Hover);
                GUI.Label(new Rect(cells[0].x, cells[0].y, 24, cells[0].height), SheetGenerator.Letter(col.Index), ui.Center);
                GUI.Label(cells[1], col.Header, ui.MonoBold);
                var old = GUI.contentColor;
                GUI.contentColor = col.Valid ? Styles.Green : Styles.Red;
                if (col.Valid && col.AutoRule != null) DrawAutoPick(tab, col, cells[2]);
                else if (col.Valid) GUI.Label(cells[2], col.Describe, ui.Mono);
                else GUI.Label(new Rect(cells[2].x, cells[2].y, cells[4].x - cells[2].x - 6, cells[2].height), new GUIContent("✗ " + col.Error, col.Error), ui.Mono);
                GUI.contentColor = old;
                if (!col.Valid)
                {
                    var open = fixTab == tab && fixColumn == col.Index;
                    var fix = new Rect(cells[4].x, rect.y + 2, Mathf.Min(cells[4].width, 90), rect.height - 4);
                    if (GUI.Button(fix, new GUIContent(open ? "Đóng ▴" : "Sửa ▾", "Chọn cách sửa hoặc gõ header mới, sửa thẳng vào tab trong tool"), ui.Mini)) ToggleFix(s, tab, info, col);
                    if (open) DrawFixPanel(s, tab, info, col);
                    continue;
                }
                GUI.Label(cells[3], col.Field, ui.Mono);
                GUI.Label(cells[4], sample?.Get(col.Index) ?? "", ui.Hint);
                if (col.AutoRule != null && autoOpen.Contains((tab, col.Index))) DrawAutoDetail(col);
            }
        }

        readonly HashSet<(SheetTab, int)> autoOpen = new();

        // kiểu C# kèm nhãn "tự chọn" cho enum trùng tên, bấm nhãn để xem tool chọn enum nào
        void DrawAutoPick(SheetTab tab, SheetColumn col, Rect cell)
        {
            var open = autoOpen.Contains((tab, col.Index));
            var tag = open ? "tự chọn ▴" : "tự chọn ▾";
            var tagWidth = ui.Pill.CalcSize(new GUIContent(tag)).x + 14;
            var textWidth = Mathf.Min(ui.Mono.CalcSize(new GUIContent(col.Describe)).x, cell.width - tagWidth - 6);
            GUI.Label(new Rect(cell.x, cell.y, textWidth, cell.height), col.Describe, ui.Mono);
            var tagRect = new Rect(cell.x + textWidth + 6, cell.y, tagWidth, cell.height);
            Pill(tagRect, tag, Styles.Accent, $"Có {col.Rivals.Count} enum tên {col.EnumType.Name}, dùng enum {col.AutoRule}");
            var e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !tagRect.Contains(e.mousePosition)) return;
            if (!autoOpen.Remove((tab, col.Index))) autoOpen.Add((tab, col.Index));
            e.Use();
            GUIUtility.ExitGUI();
        }

        // danh sách mọi enum trùng tên, enum được chọn và số giá trị trong cột mỗi enum đọc được
        void DrawAutoDetail(SheetColumn col)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(44);
                using (new EditorGUILayout.VerticalScope(ui.Card))
                {
                    GUILayout.Label($"Có <b>{col.Rivals.Count} enum tên {col.EnumType.Name}</b>. Tool dùng enum <b>{col.AutoRule}</b>" + (col.ValueCount == 0 ? ", chưa có dữ liệu để kiểm tra." : ", và enum này đọc được hết giá trị trong cột."), ui.Body);
                    foreach (var (type, matched) in col.Rivals)
                    {
                        var picked = type == col.EnumType;
                        var where = (string.IsNullOrEmpty(type.Namespace) ? "không namespace" : $"namespace {type.Namespace}") + " · " + type.Assembly.GetName().Name;
                        var rect = GUILayoutUtility.GetRect(10, 18, GUILayout.ExpandWidth(true));
                        var old = GUI.contentColor;
                        GUI.contentColor = picked ? Styles.Green : Styles.Gray;
                        var label = $"{(picked ? "✓" : "·")}  {type.FullName.Replace('+', '.')}";
                        var w = Mathf.Min(ui.Mono.CalcSize(new GUIContent(label)).x, rect.width * 0.55f);
                        GUI.Label(new Rect(rect.x, rect.y, w, rect.height), label, picked ? ui.MonoBold : ui.Mono);
                        GUI.contentColor = old;
                        GUI.Label(new Rect(rect.x + w + 8, rect.y, rect.width - w - 90, rect.height), where, ui.Hint);
                        if (col.ValueCount > 0) Pill(new Rect(rect.xMax - 80, rect.y, 78, rect.height), $"khớp {matched}/{col.ValueCount}", picked ? Styles.Green : Styles.Gray);
                    }
                    var other = col.Rivals.Find(r => r.Type != col.EnumType && !string.IsNullOrEmpty(r.Type.Namespace)).Type ?? col.Rivals.Find(r => r.Type != col.EnumType).Type;
                    GUILayout.Label($"Muốn dùng enum khác thì sửa header thành tên của enum đó, ví dụ s_{col.Field}:{SheetTypes.EnumHeaderName(other) ?? other.FullName}.", ui.Hint);
                }
                GUILayout.Space(10);
            }
            GUILayout.Space(4);
        }

        const int FixShown = 3;
        SheetTab fixTab;
        int fixColumn = -1;
        int fixPick;
        bool fixMore;
        string fixText;
        string fixChecked;
        (bool ok, string text) fixResult;
        List<HeaderSuggestion> fixOptions;

        // mở hoặc đóng khung sửa của một cột lỗi, tính gợi ý một lần lúc mở; dừng event vì bố cục đổi
        void ToggleFix(SheetSource s, SheetTab tab, TabInfo info, SheetColumn col)
        {
            GUI.FocusControl(null);
            if (fixTab == tab && fixColumn == col.Index)
            {
                fixTab = null;
                fixColumn = -1;
                GUIUtility.ExitGUI();
            }
            fixTab = tab;
            fixColumn = col.Index;
            fixMore = false;
            fixOptions = HeaderFix.Suggest(col, info.Columns, tab, s);
            fixPick = 0;
            fixText = fixOptions.Count > 0 ? fixOptions[0].Header : col.Header;
            fixChecked = null;
            GUIUtility.ExitGUI();
        }

        // khung sửa dưới dòng lỗi: danh sách cách sửa ngắn gọn có khuyên dùng, ô header sửa tay, kết quả đọc lại, áp dụng
        void DrawFixPanel(SheetSource s, SheetTab tab, TabInfo info, SheetColumn col)
        {
            const float indent = 44f;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(indent);
                using (new EditorGUILayout.VerticalScope(ui.Card))
                {
                    var shown = fixMore ? fixOptions.Count : Mathf.Min(FixShown, fixOptions.Count);
                    for (int k = 0; k < shown; k++) DrawFixOption(k);
                    if (fixOptions.Count > FixShown && GUILayout.Button(fixMore ? "Thu gọn" : $"Xem thêm {fixOptions.Count - FixShown} lựa chọn", ui.Hint, GUILayout.ExpandWidth(false)))
                    {
                        fixMore = !fixMore;
                        GUIUtility.ExitGUI();
                    }
                    if (fixOptions.Count == 0) GUILayout.Label("  Không đoán được, gõ header đúng vào ô dưới.", ui.Hint);
                    GUILayout.Space(4);

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUI.BeginChangeCheck();
                        fixText = EditorGUILayout.TextField(fixText, ui.Field);
                        if (EditorGUI.EndChangeCheck()) fixPick = fixOptions.FindIndex(o => o.Header == fixText);
                        if (Secondary(new GUIContent("Huỷ"), GUILayout.Width(56))) ToggleFix(s, tab, info, col);
                        if (fixChecked != fixText)
                        {
                            fixChecked = fixText;
                            fixResult = HeaderFix.Check(fixText ?? string.Empty, col.Index, info.Columns, col, tab, s);
                        }
                        using (new EditorGUI.DisabledScope(!fixResult.ok))
                            if (Primary(new GUIContent("Áp dụng", s.IsLocalOnly(tab) ? "Sửa ô header trong tool" : "Sửa ô header trong tool, bấm Ghi đè lên Google để lưu lên sheet"), GUILayout.Width(80))) ApplyHeader(s, tab, col.Index, fixText.Trim());
                    }
                    var old = GUI.contentColor;
                    GUI.contentColor = fixResult.ok ? Styles.Green : Styles.Red;
                    GUILayout.Label((fixResult.ok ? "✓ " : "✗ ") + fixResult.text, ui.Mono);
                    GUI.contentColor = old;
                }
                GUILayout.Space(10);
            }
            GUILayout.Space(4);
        }

        // một lựa chọn: chấm chọn, nhãn ngắn kèm chú thích nhỏ, nhãn khớp bao nhiêu giá trị ở bên phải
        void DrawFixOption(int k)
        {
            var o = fixOptions[k];
            var rect = GUILayoutUtility.GetRect(10, RowHeight, GUILayout.ExpandWidth(true));
            var selected = k == fixPick;
            RowBack(rect, selected);
            var dot = new Rect(rect.x + 10, rect.y, 16, rect.height);
            var oldColor = GUI.contentColor;
            GUI.contentColor = selected ? Styles.Accent : Styles.Gray;
            GUI.Label(dot, selected ? "●" : "○", ui.Center);
            GUI.contentColor = oldColor;

            var tag = o.Total == 0 ? "" : o.Recommended ? $"★ khuyên dùng · {o.Matched}/{o.Total}" : $"{o.Matched}/{o.Total}";
            var tagWidth = tag.Length == 0 ? 0 : Mathf.Min(ui.Pill.CalcSize(new GUIContent(tag)).x + 14, rect.width * 0.45f);
            if (tag.Length > 0) Pill(new Rect(rect.xMax - tagWidth - 8, rect.y, tagWidth, rect.height), tag, o.Recommended ? Styles.Green : o.Full ? Styles.Yellow : Styles.Gray, o.Header);

            var labelRect = new Rect(dot.xMax + 4, rect.y, rect.width - tagWidth - 50, rect.height);
            var labelWidth = Mathf.Min(ui.Mono.CalcSize(new GUIContent(o.Label)).x, labelRect.width);
            GUI.Label(new Rect(labelRect.x, rect.y, labelWidth, rect.height), new GUIContent(o.Label, o.Header), selected ? ui.MonoBold : ui.Mono);
            GUI.Label(new Rect(labelRect.x + labelWidth + 6, rect.y, Mathf.Max(0, labelRect.width - labelWidth - 6), rect.height), o.Note, ui.Hint);

            var e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !rect.Contains(e.mousePosition)) return;
            fixPick = k;
            fixText = o.Header;
            GUI.FocusControl(null);
            e.Use();
            Repaint();
        }

        // ghi header mới vào bảng sửa; tab đã có trên Google thì chờ Ghi đè lên Google
        void ApplyHeader(SheetSource s, SheetTab tab, int column, string header)
        {
            Undo.RecordObject(s, "Sửa header");
            while (tab.Rows.Count < 2) tab.Rows.Add(new SheetRow());
            s.SetCell(tab, 1, column, header);
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssetIfDirty(s);
            infos.Remove(tab);
            fixTab = null;
            fixColumn = -1;
            GUI.FocusControl(null);
            ShowNotification(new GUIContent(s.IsLocalOnly(tab) ? $"Đã sửa header {SheetGenerator.Letter(column)}" : $"Đã sửa header {SheetGenerator.Letter(column)} trong tool, bấm Ghi đè lên Google để lưu lên sheet"));
            Repaint();
            GUIUtility.ExitGUI();
        }

        // chia dòng bảng cột thành 5 ô
        static Rect[] ColumnRects(Rect r)
        {
            var x = r.x + 14;
            var w = r.width - 28;
            return new[]
            {
                new Rect(x, r.y, 30, r.height),
                new Rect(x + 34, r.y, w * 0.28f, r.height),
                new Rect(x + 34 + w * 0.28f, r.y, w * 0.3f, r.height),
                new Rect(x + 34 + w * 0.58f, r.y, w * 0.18f, r.height),
                new Rect(x + 34 + w * 0.76f, r.y, w * 0.24f - 34, r.height)
            };
        }

        // cấu hình sheet: id, namespace, thư mục
        void DrawConfig(SheetSource s)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(14);
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    Undo.RecordObject(s, "Sheet Importer");
                    Group("GOOGLE SHEET", Styles.Green);
                    s.SpreadsheetId = SheetSource.ExtractId(EditorGUILayout.DelayedTextField(new GUIContent("Spreadsheet ID", "Dán cả link Google Sheet cũng được"), s.SpreadsheetId, ui.Field));
                    if (string.IsNullOrEmpty(s.SpreadsheetId)) GUILayout.Label("Dán link Google Sheet vào ô trên, tool tự lấy ID.", ui.Hint);
                    s.Namespace = EditorGUILayout.TextField(new GUIContent("Namespace", "Để trống: class ở global như tool cũ"), s.Namespace, ui.Field);
                    GUILayout.Space(10);
                    Group("THƯ MỤC SINH RA", Styles.Blue);
                    s.ScriptFolder = FolderField(new GUIContent("Script *", "Nơi đặt file XData.cs"), s.ScriptFolder);
                    s.AssetFolder = FolderField(new GUIContent("Asset *", "Nơi đặt Raw<Tab>.asset"), s.AssetFolder);
                    GUILayout.Space(10);
                    Group("TÌM ASSET THEO TÊN · để trống là tìm cả Assets", Styles.Yellow);
                    s.SpriteFolder = FolderField(new GUIContent("Sprite"), s.SpriteFolder);
                    s.PrefabFolder = FolderField(new GUIContent("Prefab"), s.PrefabFolder);
                    s.SearchFolder = FolderField(new GUIContent("Asset khác", "AudioClip, Material, SkeletonData..."), s.SearchFolder);
                    s.DefaultSprite = (Sprite)EditorGUILayout.ObjectField(new GUIContent("Sprite mặc định", "Dùng khi không tìm thấy sprite"), s.DefaultSprite, typeof(Sprite), false, GUILayout.Height(18));
                    GUILayout.Space(10);
                    Group("Ô TRỐNG", Styles.Gray);
                    s.FillEmptyFromAbove = EditorGUILayout.ToggleLeft(new GUIContent("Lấy giá trị dòng trên (giống tool cũ)", "Tắt: ô trống nhận giá trị mặc định"), s.FillEmptyFromAbove);
                    if (EditorGUI.EndChangeCheck())
                    {
                        EditorUtility.SetDirty(s);
                        infos.Clear();
                    }
                }
                GUILayout.Space(14);
            }
        }

        // màu theo trạng thái tab
        static Color StateColor(TabState state) => state switch
        {
            TabState.Ready => Styles.Green,
            TabState.NoAsset => Styles.Accent,
            TabState.AssetOutdated => Styles.Yellow,
            TabState.NoScript => Styles.Blue,
            TabState.Outdated => Styles.Orange,
            TabState.HeaderError => Styles.Red,
            TabState.Problem => Styles.Orange,
            _ => Styles.Gray
        };

        // chữ theo trạng thái tab
        static string StateText(TabState state) => state switch
        {
            TabState.Ready => "đã sinh",
            TabState.NoAsset => "chưa có asset",
            TabState.AssetOutdated => "asset cũ, cần sinh lại",
            TabState.NoScript => "chưa có script",
            TabState.Outdated => "script cũ, cần sinh lại",
            TabState.HeaderError => "lỗi header",
            TabState.Problem => "thiếu thông tin",
            _ => "bỏ qua"
        };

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
            info.Columns = SheetColumn.ParseTab(tab, HeaderFix.ScriptAssembly(s.ScriptFolder));
            var errors = info.Columns.FindAll(c => !c.Valid);
            if (errors.Count > 0 || info.Columns.Count == 0)
            {
                info.State = TabState.HeaderError;
                info.Message = info.Columns.Count == 0 ? "Dòng 2 chưa có header" : $"{errors.Count} cột lỗi, xem tab Cột";
                return info;
            }

            var ns = s.Namespace?.Trim();
            var rowType = (string.IsNullOrEmpty(ns) ? null : SheetTypes.FindType($"{ns}.{tab.ClassName}")) ?? SheetTypes.FindType(tab.ClassName);
            if (rowType == null)
            {
                info.State = TabState.NoScript;
                info.Message = "Bấm Script để sinh class";
                return info;
            }
            foreach (var col in info.Columns)
            {
                var field = rowType.GetField(col.Field);
                if (field != null && field.FieldType == col.FieldType) continue;
                info.State = TabState.Outdated;
                info.Message = $"Class chưa khớp cột {col.Header}, bấm Script";
                return info;
            }
            var upToDate = SheetGenerator.AssetUpToDate(s, tab, out var reason, out info.Diff);
            info.State = upToDate == null ? TabState.NoAsset : upToDate.Value ? TabState.Ready : TabState.AssetOutdated;
            info.Message = upToDate == null ? "Bấm Asset để đổ dữ liệu" : upToDate.Value ? null : $"Asset cũ: {reason}, bấm Asset";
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

        // ô chọn thư mục trong Assets, tô đỏ khi sai
        string FolderField(GUIContent label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var invalid = !string.IsNullOrEmpty(value) && !AssetDatabase.IsValidFolder(value);
                var old = GUI.color;
                if (invalid) GUI.color = new Color(1f, 0.6f, 0.6f);
                value = EditorGUILayout.TextField(label, value, ui.Field);
                GUI.color = old;
                var dropped = DropFolder(GUILayoutUtility.GetLastRect());
                if (dropped != null) value = dropped;
                if (Small(EditorGUIUtility.IconContent("d_Folder Icon"), GUILayout.Width(28)))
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

        // nhận thư mục kéo từ tab Project vào rect, kéo file thì lấy thư mục chứa nó
        static string DropFolder(Rect rect)
        {
            var e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !rect.Contains(e.mousePosition)) return null;
            string folder = null;
            foreach (var path in DragAndDrop.paths)
            {
                folder = AssetDatabase.IsValidFolder(path) ? path : Path.GetDirectoryName(path)?.Replace('\\', '/');
                if (folder != null && (folder == "Assets" || folder.StartsWith("Assets/"))) break;
                folder = null;
            }
            if (folder == null) return null;
            DragAndDrop.visualMode = DragAndDropVisualMode.Link;
            if (e.type == EventType.DragUpdated) { e.Use(); return null; }
            DragAndDrop.AcceptDrag();
            GUI.changed = true;
            GUI.FocusControl(null);
            e.Use();
            return folder;
        }

        // nút Tải sheet: chưa có key mà có repo key thì lấy key trước rồi mới tải
        void Load(SheetSource s)
        {
            if (keyBusy) ShowNotification(new GUIContent("Đang lấy key, đợi một chút"));
            else if (GoogleSheetClient.ShouldFetchKey) LoadWithKey(s);
            else LoadNow(s);
            GUIUtility.ExitGUI();
        }

        // tải mọi tab của sheet về và lưu vào asset
        void LoadNow(SheetSource s)
        {
            if (s.Edits.Count > 0 && !EditorUtility.DisplayDialog("Tải sheet", $"Có {s.Edits.Count} ô đã sửa trong tool chưa ghi lên Google. Tải lại sẽ bỏ các ô này.", "Tải và bỏ sửa", "Huỷ")) return;
            editing = false;
            try
            {
                EditorUtility.DisplayProgressBar("Sheet Importer", "Đang tải Google Sheet...", 0.5f);
                var tabs = GoogleSheetClient.LoadAll(s.SpreadsheetId);
                Undo.RecordObject(s, "Load Sheet");
                s.SetRemoteTabs(tabs.ConvertAll(t => t.Name));
                KeepLocalTabs(s, tabs);
                var selected = s.SelectedTab >= 0 && s.SelectedTab < s.Tabs.Count ? tabs.FindIndex(t => t.Name == s.Tabs[s.SelectedTab].Name) : -1;
                if (selected >= 0) s.SelectedTab = selected;
                s.Tabs = tabs;
                diffShownAt.Clear();
                s.Edits.Clear();
                if (issuesSource == s) issues = null;
                s.LoadedAt = DateTime.Now.ToString("HH:mm dd/MM");
                s.SelectedTab = Mathf.Clamp(s.SelectedTab, 0, Mathf.Max(0, tabs.Count - 1));
                EditorUtility.SetDirty(s);
                AssetDatabase.SaveAssetIfDirty(s);
                infos.Clear();
                if (detail == Detail.Config && tabs.Count > 0) detail = Detail.Data;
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
        }

        #endregion
    }
}
