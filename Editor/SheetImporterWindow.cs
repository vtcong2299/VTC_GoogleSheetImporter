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
        const float CellWidth = 110f;

        enum Page { Guide, Settings, Sheet }

        readonly List<SheetSource> sources = new();
        Page page = Page.Guide;
        SheetSource current;
        Vector2 leftScroll;
        Vector2 rightScroll;
        Vector2 previewScroll;
        GUIStyle cellStyle;
        GUIStyle headerStyle;
        GUIStyle wrapStyle;

        // mở cửa sổ từ menu VTC
        [MenuItem("VTC/Sheet Importer &#g", priority = 70)]
        static void Open() => GetWindow<SheetImporterWindow>("Sheet Importer").minSize = new Vector2(820, 480);

        // nạp danh sách sheet khi mở cửa sổ
        void OnEnable() => Reload();

        // làm mới danh sách khi project đổi
        void OnProjectChange()
        {
            Reload();
            Repaint();
        }

        // tìm mọi SheetSource trong project
        void Reload()
        {
            sources.Clear();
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
            cellStyle ??= new GUIStyle(EditorStyles.textField) { wordWrap = false, clipping = TextClipping.Clip };
            headerStyle ??= new GUIStyle(EditorStyles.boldLabel) { clipping = TextClipping.Clip };
            wrapStyle ??= new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true };
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawSidebar();
                using (new EditorGUILayout.VerticalScope())
                {
                    rightScroll = EditorGUILayout.BeginScrollView(rightScroll);
                    if (page == Page.Guide) DrawGuide();
                    else if (page == Page.Settings) DrawSettings();
                    else if (current) DrawSheet(current);
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        #region Sidebar

        // cột trái: trang chung và danh sách sheet
        void DrawSidebar()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(210)))
            {
                if (NavButton("📖  Hướng dẫn", page == Page.Guide)) page = Page.Guide;
                if (NavButton("⚙  Cài đặt", page == Page.Settings)) page = Page.Settings;
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("Sheets", EditorStyles.boldLabel);
                leftScroll = EditorGUILayout.BeginScrollView(leftScroll);
                foreach (var s in sources)
                {
                    if (!NavButton(s.name, page == Page.Sheet && current == s)) continue;
                    current = s;
                    page = Page.Sheet;
                    previewScroll = Vector2.zero;
                    GUI.FocusControl(null);
                }
                EditorGUILayout.EndScrollView();
                if (GUILayout.Button("+ Thêm sheet", GUILayout.Height(26))) CreateSheet("New Sheet");
                if (GUILayout.Button("Nhập cấu hình từ Naba")) ImportFromNaba();
            }
        }

        // nút chọn trang, sáng màu khi đang chọn
        static bool NavButton(string label, bool active)
        {
            var old = GUI.backgroundColor;
            if (active) GUI.backgroundColor = new Color(0.45f, 0.75f, 1f);
            var clicked = GUILayout.Button(label, EditorStyles.miniButton, GUILayout.Height(22));
            GUI.backgroundColor = old;
            return clicked;
        }

        // tạo asset SheetSource mới
        SheetSource CreateSheet(string name)
        {
            CreateFolder(SheetFolder);
            var source = CreateInstance<SheetSource>();
            AssetDatabase.CreateAsset(source, AssetDatabase.GenerateUniqueAssetPath($"{SheetFolder}/{name}.asset"));
            AssetDatabase.SaveAssets();
            Reload();
            current = source;
            page = Page.Sheet;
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

        // trang cấu hình, tải và sinh dữ liệu của một sheet
        void DrawSheet(SheetSource s)
        {
            EditorGUILayout.Space(4);
            EditorGUI.BeginChangeCheck();
            var newName = EditorGUILayout.DelayedTextField("Tên", s.name);
            if (EditorGUI.EndChangeCheck() && !string.IsNullOrWhiteSpace(newName))
            {
                AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(s), newName.Trim());
                Reload();
            }

            EditorGUI.BeginChangeCheck();
            Undo.RecordObject(s, "Sheet Importer");
            using (new EditorGUILayout.HorizontalScope())
            {
                s.SpreadsheetId = SheetSource.ExtractId(EditorGUILayout.DelayedTextField(new GUIContent("Spreadsheet ID", "Dán cả link Google Sheet cũng được"), s.SpreadsheetId));
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(s.SpreadsheetId)))
                    if (GUILayout.Button("Mở", GUILayout.Width(44))) Application.OpenURL(s.Url);
            }
            s.Namespace = EditorGUILayout.TextField(new GUIContent("Namespace", "Để trống: class nằm ở global như tool cũ"), s.Namespace);
            s.ScriptFolder = FolderField("Script Folder *", s.ScriptFolder);
            s.AssetFolder = FolderField("Asset Folder *", s.AssetFolder);
            s.SpriteFolder = FolderField("Sprite Folder", s.SpriteFolder);
            s.PrefabFolder = FolderField("Prefab Folder", s.PrefabFolder);
            s.SearchFolder = FolderField("Asset khác", s.SearchFolder);
            s.DefaultSprite = (Sprite)EditorGUILayout.ObjectField("Default Sprite", s.DefaultSprite, typeof(Sprite), false);
            s.FillEmptyFromAbove = EditorGUILayout.Toggle(new GUIContent("Ô trống lấy dòng trên", "Giống tool cũ: ô để trống dùng lại giá trị gần nhất phía trên cùng cột"), s.FillEmptyFromAbove);
            if (EditorGUI.EndChangeCheck()) EditorUtility.SetDirty(s);

            EditorGUILayout.Space(6);
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(s.SpreadsheetId)))
            {
                var old = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.9f, 1f, 0.5f);
                if (GUILayout.Button("Tải sheet", GUILayout.Height(30))) Load(s);
                GUI.backgroundColor = old;
            }
            if (s.Tabs.Count == 0)
            {
                EditorGUILayout.HelpBox("Chưa tải dữ liệu. Điền Spreadsheet ID rồi bấm Tải sheet.", MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField($"Đã tải {s.Tabs.Count} tab lúc {s.LoadedAt}", EditorStyles.miniLabel);

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (ActionButton("Generate All Script", new Color(0.55f, 0.85f, 1f))) SheetGenerator.GenerateScripts(s, s.Tabs).Show("Generate All Script");
                if (ActionButton("Generate All Asset", new Color(0.55f, 1f, 0.6f))) SheetGenerator.GenerateAssets(s, s.Tabs).Show("Generate All Asset");
            }

            EditorGUILayout.Space(8);
            var names = new string[s.Tabs.Count];
            for (int i = 0; i < names.Length; i++) names[i] = (s.Tabs[i].Problem == null ? "" : "⚠ ") + s.Tabs[i].Name;
            s.SelectedTab = Mathf.Clamp(EditorGUILayout.Popup("Tab", s.SelectedTab, names), 0, s.Tabs.Count - 1);
            var tab = s.Tabs[s.SelectedTab];
            DrawTab(s, tab);
        }

        // thông tin, nút sinh và bảng xem trước của tab đang chọn
        void DrawTab(SheetSource s, SheetTab tab)
        {
            var problem = tab.Problem;
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Warning);
            else EditorGUILayout.LabelField($"Class <b>{tab.ClassName}</b> + <b>{tab.ClassName}Data</b>   →   {s.AssetFolder}/<b>{tab.AssetName}.asset</b>", wrapStyle);

            using (new EditorGUI.DisabledScope(problem != null))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Generate Script", GUILayout.Height(24))) SheetGenerator.GenerateScripts(s, new[] { tab }).Show("Generate Script");
                if (GUILayout.Button("Generate Asset", GUILayout.Height(24))) SheetGenerator.GenerateAssets(s, new[] { tab }).Show("Generate Asset");
            }
            if (problem != null || tab.Header == null) return;

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Header", EditorStyles.boldLabel);
            foreach (var col in SheetColumn.ParseRow(tab.Header.Cells))
            {
                var color = col.Valid ? "#7fd17f" : "#ff6b6b";
                EditorGUILayout.LabelField($"{SheetGenerator.Letter(col.Index)}  <b>{col.Header}</b>  →  <color={color}>{(col.Valid ? $"{col.Describe} {col.Field}" : col.Error)}</color>", wrapStyle);
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField($"Dữ liệu ({Mathf.Max(0, tab.Rows.Count - 2)} dòng, hiện tối đa {PreviewRows})", EditorStyles.boldLabel);
            DrawPreview(tab);
        }

        // bảng xem trước ô của tab
        void DrawPreview(SheetTab tab)
        {
            var cols = 0;
            foreach (var r in tab.Rows) cols = Mathf.Max(cols, r.Cells.Count);
            cols = Mathf.Min(cols, PreviewCols);
            previewScroll = EditorGUILayout.BeginScrollView(previewScroll, true, false, GUILayout.Height(Mathf.Min(tab.Rows.Count, PreviewRows) * 19f + 40f));
            for (int r = 0; r < tab.Rows.Count && r < PreviewRows; r++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label((r + 1).ToString(), EditorStyles.miniLabel, GUILayout.Width(28));
                    for (int c = 0; c < cols; c++) GUILayout.Label(tab.Rows[r].Get(c), r < 2 ? headerStyle : cellStyle, GUILayout.Width(CellWidth));
                }
            }
            EditorGUILayout.EndScrollView();
        }

        // nút to có màu
        static bool ActionButton(string label, Color color)
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            var clicked = GUILayout.Button(label, GUILayout.Height(32));
            GUI.backgroundColor = old;
            return clicked;
        }

        // ô chọn thư mục trong Assets
        static string FolderField(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                value = EditorGUILayout.TextField(label, value);
                if (GUILayout.Button("…", GUILayout.Width(26)))
                {
                    var picked = EditorUtility.OpenFolderPanel(label, string.IsNullOrEmpty(value) ? "Assets" : value, "");
                    var root = Path.GetFullPath("Assets").Replace('\\', '/');
                    picked = picked.Replace('\\', '/');
                    if (picked.StartsWith(root)) value = "Assets" + picked.Substring(root.Length);
                    else if (!string.IsNullOrEmpty(picked)) EditorUtility.DisplayDialog("Chọn thư mục", "Thư mục phải nằm trong Assets của project.", "OK");
                    GUI.FocusControl(null);
                }
                if (!string.IsNullOrEmpty(value) && !AssetDatabase.IsValidFolder(value)) GUILayout.Label("✗", GUILayout.Width(14));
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
                s.LoadedAt = DateTime.Now.ToString("HH:mm dd/MM/yyyy");
                s.SelectedTab = Mathf.Clamp(s.SelectedTab, 0, Mathf.Max(0, tabs.Count - 1));
                EditorUtility.SetDirty(s);
                AssetDatabase.SaveAssetIfDirty(s);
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

        #region Settings page

        // trang chọn file credential service account
        void DrawSettings()
        {
            EditorGUILayout.LabelField("Service account", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Tool đọc sheet bằng service account của Google. File .json chứa private key, <b>không đưa vào package hay git</b>. Tool tìm file theo thứ tự: đường dẫn riêng của máy này → UserSettings của project → file trong package Naba nếu project còn cài.", wrapStyle);
            EditorGUILayout.Space(4);

            var path = GoogleSheetClient.CredentialPath;
            EditorGUILayout.LabelField("Đang dùng", path ?? "chưa có");
            var email = GoogleSheetClient.ServiceEmail;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Email cần share", email ?? "-");
                using (new EditorGUI.DisabledScope(email == null))
                    if (GUILayout.Button("Copy", GUILayout.Width(60))) EditorGUIUtility.systemCopyBuffer = email;
            }
            if (path == null) EditorGUILayout.HelpBox("Chưa có credential. Chọn file .json của service account.", MessageType.Warning);

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Chọn file .json (máy này)")) PickCredential(false);
                if (GUILayout.Button("Chép vào UserSettings (project này)")) PickCredential(true);
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(GoogleSheetClient.CustomPath)))
                    if (GUILayout.Button("Bỏ đường dẫn riêng")) GoogleSheetClient.CustomPath = string.Empty;
            }

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Share sheet", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Mở Google Sheet → Share → thêm email ở trên với quyền <b>Viewer</b>. Sheet mở công khai (Anyone with the link) cũng đọc được.", wrapStyle);
        }

        // chọn file credential, lưu đường dẫn hoặc chép vào UserSettings
        static void PickCredential(bool copy)
        {
            var file = EditorUtility.OpenFilePanel("Credential service account", "", "json");
            if (string.IsNullOrEmpty(file)) return;
            if (!copy)
            {
                GoogleSheetClient.CustomPath = file;
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(GoogleSheetClient.UserSettingsPath));
            File.Copy(file, GoogleSheetClient.UserSettingsPath, true);
        }

        #endregion

        #region Guide page

        // trang hướng dẫn ký hiệu trên Google Sheet
        void DrawGuide()
        {
            Title("1. Bố cục một tab");
            Text("• Ô <b>A1</b>: tên class, ví dụ <b>Weapon</b>. Tool sinh class <b>Weapon</b> và <b>WeaponData : ScriptableObject</b> chứa <b>List<Weapon> weapons</b>.\n" +
                 "• <b>Dòng 2</b>: header mỗi cột dạng <b>kiểu_TenField</b>, ví dụ <b>n_Id</b>, <b>f_Damage</b>, <b>li.n_Upgrades</b>.\n" +
                 "• <b>Dòng 3 trở đi</b>: dữ liệu, mỗi dòng là một phần tử.\n" +
                 "• Asset sinh ra: <b>Raw<TênTab>.asset</b> trong Asset Folder (bỏ dấu cách trong tên tab).");
            Example(new[] { "Weapon", "", "", "", "" }, new[] { "n_Id", "s_Name", "f_Damage", "s_Kind:WeaponKind", "li.n_Upgrades" }, new[] { "1", "Kiếm gỗ", "12.5", "Sword", "10,20,40" }, new[] { "2", "Cung", "8", "Bow", "5,15" });

            Title("2. Kiểu đơn");
            TypeTable(SheetTypeGroup.Number, "Số");
            TypeTable(SheetTypeGroup.Text, "Chữ và bool");
            TypeTable(SheetTypeGroup.Unity, "Kiểu Unity (các số cách nhau dấu phẩy)");
            TypeTable(SheetTypeGroup.Asset, "Asset (ghi tên asset, hoặc đường dẫn Assets/...)");
            Text("Tiền tố không phân biệt hoa thường; viết tắt hoặc tên đầy đủ đều được: <b>n_Id</b> = <b>int_Id</b>, <b>f_Speed</b> = <b>float_Speed</b>.");

            Title("3. Danh sách và mảng");
            Text("• <b>li.<kiểu>_Ten</b> → <b>List<T></b>      • <b>ar.<kiểu>_Ten</b> → <b>T[]</b>   (viết dài: <b>list.</b>, <b>array.</b>)\n" +
                 "• Phần tử cách nhau dấu <b>,</b>. Nếu ô có dấu <b>;</b> thì tách theo <b>;</b>: dùng khi phần tử chứa dấu phẩy (vector, màu, chuỗi có dấu phẩy).\n" +
                 "• Ô trống → danh sách rỗng.");
            Rows(new[]
            {
                ("li.n_Ids", "1,2,3", "List<int>"),
                ("li.f_Rates", "0.5,1.25,2", "List<float>"),
                ("li.d_Values", "0.001,2.5", "List<double>"),
                ("li.b_Flags", "true,false,1", "List<bool>"),
                ("li.s_Names", "Gỗ,Sắt,Vàng", "List<string>"),
                ("li.s_Lines", "Xin chào, bạn;Tạm biệt", "List<string> (dùng ;)"),
                ("li.c_Keys", "A,B,C", "List<char>"),
                ("li.l_Big", "9000000000,1", "List<long>"),
                ("ar.n_Levels", "1,5,10", "int[]"),
                ("li.v3_Points", "0,0,0;1,2,3", "List<Vector3> (dùng ;)"),
                ("li.col_Tints", "#FF0000;#00FF00", "List<Color>"),
                ("li.sp_Icons", "icon_a,icon_b", "List<Sprite>"),
                ("li.pref_Enemies", "Slime,Bat", "List<GameObject>"),
            });

            Title("4. Enum");
            Text("• <b>s_Ten:TenEnum</b> (giống tool cũ) hoặc <b>e_Ten:TenEnum</b>. Enum phải có sẵn trong code; trùng tên thì ghi kèm namespace: <b>e_Kind:Game.WeaponKind</b>.\n" +
                 "• Danh sách enum: <b>li.e_Tags:Element</b> với ô <b>Fire,Ice</b>.  Enum [Flags]: <b>Fire|Ice</b>.  Ghi số (<b>2</b>) cũng được.");

            Title("5. Cặp key - value");
            Text("• <b>p<kiểuKey,kiểuValue>_Ten</b> → <b>SheetPair<K,V></b> (field <b>Key</b>, <b>Value</b>). Ô ghi <b>key:value</b>.\n" +
                 "• <b>p<n,s>_Reward</b> với ô <b>5:Gold</b>.   <b>li.p<s,n>_Costs</b> với ô <b>Gold:100,Gem:5</b>.");

            Title("6. Quy tắc khác");
            Text("• Số thực dùng <b>dấu chấm</b> (1.5), không phụ thuộc ngôn ngữ máy.\n" +
                 "• Cột có header trống hoặc bắt đầu bằng <b>#</b> là cột ghi chú, tool bỏ qua.\n" +
                 "• Dòng có ô đầu bắt đầu bằng <b>#</b> hoặc dòng trống hoàn toàn bị bỏ qua.\n" +
                 "• Tab có tên bắt đầu bằng <b>#</b> hoặc <b>_</b> không được sinh (dùng cho tab nháp, tab tính toán).\n" +
                 "• Ô trống: nếu bật <b>Ô trống lấy dòng trên</b> thì dùng giá trị gần nhất phía trên, ngược lại là giá trị mặc định (0, false, rỗng).\n" +
                 "• Lỗi được báo theo ô, ví dụ <b>ô C7 'abc' (f_Damage)</b>. Tab có lỗi thì không ghi đè asset cũ.");

            Title("7. Quy trình");
            Text("1) Cài đặt → chọn file credential, share sheet cho email service account.\n" +
                 "2) + Thêm sheet → dán link sheet, chọn Script Folder và Asset Folder → Tải sheet.\n" +
                 "3) <b>Generate All Script</b> → chờ Unity biên dịch → <b>Generate All Asset</b>.\n" +
                 "4) Sửa số liệu trên sheet: chỉ cần Tải sheet + Generate All Asset. Thêm/đổi cột: chạy lại cả hai.");
        }

        // tiêu đề mục trong hướng dẫn
        static void Title(string text)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField(text, EditorStyles.largeLabel);
        }

        // đoạn chữ có định dạng
        void Text(string text) => EditorGUILayout.LabelField(text, wrapStyle);

        // bảng kiểu đơn sinh từ SheetTypes.All
        void TypeTable(SheetTypeGroup group, string title)
        {
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
            var rows = new List<(string, string, string)>();
            foreach (var t in SheetTypes.All)
                if (t.Group == group) rows.Add(($"{string.Join(" / ", t.Prefixes)}_Ten", t.Example, $"{t.TypeName.Substring(t.TypeName.LastIndexOf('.') + 1)}  ·  {t.Note}"));
            Rows(rows);
        }

        // vẽ bảng 3 cột header | ví dụ | kết quả
        static void Rows(IEnumerable<(string header, string example, string result)> rows)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                foreach (var (header, example, result) in rows)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.SelectableLabel(header, EditorStyles.boldLabel, GUILayout.Width(170), GUILayout.Height(18));
                        EditorGUILayout.SelectableLabel(example, GUILayout.Width(170), GUILayout.Height(18));
                        EditorGUILayout.LabelField(result);
                    }
                }
            }
        }

        // bảng ví dụ một tab
        void Example(params string[][] rows)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                for (int r = 0; r < rows.Length; r++)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label((r + 1).ToString(), EditorStyles.miniLabel, GUILayout.Width(18));
                        foreach (var cell in rows[r]) GUILayout.Label(cell, r < 2 ? headerStyle : cellStyle, GUILayout.Width(CellWidth));
                    }
                }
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
    }
}
