using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow
    {
        #region Settings page

        [NonSerialized] bool keyBusy;

        // trang chế độ đọc và key service account
        void DrawSettings()
        {
            Card(() =>
            {
                GUILayout.Label("Key service account (không bắt buộc)", ui.Section);
                GUILayout.Label("Sheet mở <b>Anyone with the link: Viewer</b> thì tải được ngay, không cần key. Cần key khi đọc <b>sheet riêng tư</b> hoặc <b>ghi đè, tạo tab, xoá tab</b> trên Google. File .json chứa private key nên <b>không đặt trong package hay commit lên git</b>.", ui.Body);
                GUILayout.Space(6);

                var path = GoogleSheetClient.CredentialPath;
                var email = GoogleSheetClient.ServiceEmail;
                var old = GUI.contentColor;
                var broken = path != null && email == null;
                GUI.contentColor = broken ? Styles.Orange : Styles.Green;
                GUILayout.Label(broken ? "●  Không đọc được file key, chọn file khác" : path != null ? "●  Đã có key" : "●  " + ReadOnlyMode, ui.ItemBold);
                GUI.contentColor = old;
                EditorGUILayout.LabelField("File đang dùng", path ?? "-", ui.Mono);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Email cần share", email ?? "-", ui.Mono);
                    using (new EditorGUI.DisabledScope(email == null))
                    {
                        if (Small(new GUIContent("Copy"), GUILayout.Width(60)))
                        {
                            EditorGUIUtility.systemCopyBuffer = email;
                            ShowNotification(new GUIContent("Đã copy email"));
                        }
                    }
                }
                GUILayout.Space(6);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (Primary(new GUIContent("Chọn file .json cho máy này"))) PickCredential(null);
                    if (Secondary(new GUIContent("Chép vào UserSettings của project"))) PickCredential(GoogleSheetClient.UserSettingsPath);
                    if (Secondary(new GUIContent("Chép key vào máy này", "Mọi project trên máy dùng chung: " + GoogleSheetClient.SharedPath))) PickCredential(GoogleSheetClient.SharedPath);
                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(GoogleSheetClient.CustomPath)))
                        if (Secondary(new GUIContent("Bỏ đường dẫn riêng"))) GoogleSheetClient.CustomPath = string.Empty;
                }
            });

            Card(DrawKeyRepo);

            Card(() =>
            {
                GUILayout.Label("Thứ tự tìm credential", ui.Section);
                GUILayout.Label("1. File chọn cho máy này (lưu trong EditorPrefs, dùng cho mọi project).\n2. <b>UserSettings/VTCSheetImporter/credential.json</b> của project (UserSettings không lên git).\n3. <b>%APPDATA%/VTCSheetImporter/credential.json</b>, dùng chung cho mọi project trên máy (nút <b>Chép key vào máy này</b> hoặc <b>Lấy key tự động</b>).\n4. File trong package Naba, nếu project còn cài package đó.\nKhông thấy file nào: chế độ chỉ đọc, không cần key.", ui.Body);
            });

            Card(() =>
            {
                GUILayout.Label("Share sheet", ui.Section);
                GUILayout.Label("• <b>Không có key</b>: mở Google Sheet → <b>Share</b> → General access → <b>Anyone with the link</b>, quyền <b>Viewer</b>. Ai có link đều xem được sheet.\n• <b>Có key</b>: Share → thêm email ở trên với quyền <b>Viewer</b> (muốn <b>ghi đè</b>, <b>tạo tab</b> hoặc <b>xoá tab</b> trên Google thì quyền <b>Editor</b>).", ui.Body);
            });
        }

        // khung repo key: ô link và nút lấy hoặc cập nhật key
        void DrawKeyRepo()
        {
            GUILayout.Label("Lấy key từ repo git", ui.Section);
            GUILayout.Label("Dán link repo git <b>private</b> có file <b>credential.json</b> ở thư mục gốc. Tool dùng đăng nhập git có sẵn của máy, không lưu mật khẩu. Link chỉ lưu trên máy này. Khi chưa có key, bấm <b>Tải sheet</b> sẽ tự lấy một lần.", ui.Body);
            GUILayout.Space(6);
            using (new EditorGUI.DisabledScope(keyBusy))
            {
                var repo = EditorGUILayout.DelayedTextField("Repo key", GoogleSheetClient.KeyRepo, ui.Field).Trim();
                if (repo != GoogleSheetClient.KeyRepo)
                {
                    var problem = repo.Length > 0 ? GoogleSheetClient.KeyRepoProblem(repo) : null;
                    if (problem == null) GoogleSheetClient.KeyRepo = repo;
                    else EditorUtility.DisplayDialog("Repo key", problem, "OK");
                }
                GUILayout.Space(6);
                var update = File.Exists(GoogleSheetClient.SharedPath);
                var label = keyBusy ? "Đang lấy key..." : update ? "Cập nhật key" : "Lấy key tự động";
                using (new EditorGUILayout.HorizontalScope())
                using (new EditorGUI.DisabledScope(GoogleSheetClient.KeyRepo.Length == 0))
                {
                    if (Secondary(new GUIContent(label, (update ? "Lấy lại key từ repo, thay file " : "Chép key từ repo vào ") + GoogleSheetClient.SharedPath))) ClickFetchKey();
                    GUILayout.FlexibleSpace();
                }
            }
        }

        // nút lấy key: báo kết quả bằng hộp thoại khi lỗi
        async void ClickFetchKey()
        {
            var error = await FetchKey();
            if (!this) return;
            if (error != null) EditorUtility.DisplayDialog("Lấy key lỗi", error, "OK");
            else if (GoogleSheetClient.CredentialPath != GoogleSheetClient.SharedPath) EditorUtility.DisplayDialog("Lấy key", $"Đã lưu key vào {GoogleSheetClient.SharedPath}, nhưng tool đang dùng key được ưu tiên hơn:\n{GoogleSheetClient.CredentialPath}", "OK");
            else ShowNotification(new GUIContent("Đã lấy key từ repo"));
        }

        // tự lấy key rồi tải sheet, không lấy được thì tải kiểu không key
        async void LoadWithKey(SheetSource s)
        {
            ShowNotification(new GUIContent("Đang lấy key từ repo..."));
            var error = await FetchKey();
            if (error != null) Debug.LogWarning($"[Sheet Importer] Không tự lấy được key, chuyển sang chế độ không key: {error}");
            if (this && s) LoadNow(s);
        }

        // chạy lấy key ở nền, trả lỗi hoặc null; giữ Unity không nạp lại code giữa chừng để kịp xoá thư mục tạm
        async Task<string> FetchKey()
        {
            keyBusy = true;
            EditorApplication.LockReloadAssemblies();
            try
            {
                await GoogleSheetClient.FetchKey();
                return null;
            }
            catch (Exception e) { return e.Message; }
            finally
            {
                EditorApplication.UnlockReloadAssemblies();
                keyBusy = false;
                if (this) Repaint();
            }
        }

        // chọn file key, lưu đường dẫn khi target null, không thì chép vào target và hỏi trước khi ghi đè
        void PickCredential(string target)
        {
            var file = EditorUtility.OpenFilePanel("Credential service account", "", "json");
            if (string.IsNullOrEmpty(file)) return;
            if (target == null) GoogleSheetClient.CustomPath = file;
            else if (Path.GetFullPath(file) != Path.GetFullPath(target))
            {
                if (File.Exists(target) && !EditorUtility.DisplayDialog("Chép key", $"Đã có key ở:\n{target}\n\nGhi đè bằng file vừa chọn?", "Ghi đè", "Huỷ")) return;
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target, true);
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
                    guideSearch = SearchField(guideSearch, GUILayout.Width(220));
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
                GUILayout.Label("1. Mở sheet cho <b>Anyone with the link: Viewer</b>, không cần key. Sheet riêng tư thì vào <b>Cài đặt</b> chọn key rồi share cho email của key.\n" +
                                "2. <b>+ Thêm sheet</b>: dán link sheet, chọn thư mục Script và Asset, bấm <b>Tải sheet</b>.\n" +
                                "3. <b>Generate All Script</b>, chờ Unity biên dịch, rồi <b>Generate All Asset</b>.\n" +
                                "4. Chỉ sửa số liệu: Tải sheet + Generate All Asset. Thêm hoặc đổi cột: chạy lại cả hai.\n" +
                                "5. Bảng dữ liệu mới: <b>+ Thêm tab</b> ở cuối cột Tabs, sửa tên, ô A1, header và dữ liệu trên lưới, rồi <b>Tạo tab này trên Google</b>.\n" +
                                "6. Ghi đè, tạo tab, xoá tab trên Google luôn cần key có quyền <b>Editor</b>.", ui.Body);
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
    }
}
