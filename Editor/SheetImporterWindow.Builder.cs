using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow
    {
        const float BuilderFormWidth = 380f;
        static readonly string[] ContainerLabels = { "Đơn", "List", "Mảng" };

        [SerializeField] string newTabName = string.Empty;
        [SerializeField] string newClassName = string.Empty;
        [SerializeField] string newFields = string.Empty;
        [SerializeField] int newSamples = 3;
        [SerializeField] SheetSource newTarget;
        [SerializeField] string addName = string.Empty;
        [SerializeField] int addType;
        [SerializeField] int addContainer;
        [SerializeField] string addEnum = string.Empty;
        Vector2 builderTextScroll;
        Vector2 builderFieldScroll;
        SheetDraft draft;
        TabInfo draftInfo;
        string draftKey;

        // mở thẳng trang tạo tab
        [MenuItem("VTC/Sheet Builder", priority = 71)]
        static void OpenBuilder()
        {
            Open();
            GetWindow<SheetImporterWindow>().ShowBuilder();
        }

        // chuyển sang trang tạo tab, mặc định nhắm vào sheet đang xem
        void ShowBuilder()
        {
            if (!newTarget) newTarget = current ? current : sources.Count > 0 ? sources[0] : null;
            page = Page.Builder;
            gridScroll = Vector2.zero;
            GUI.FocusControl(null);
        }

        // dựng lại bản nháp khi đầu vào đổi, chỉ làm ở Layout để các event cùng số control
        void RefreshDraft()
        {
            if (Event.current.type != EventType.Layout) return;
            var key = $"{newTabName}\n{newClassName}\n{newSamples}\n{(newTarget ? newTarget.name + newTarget.Namespace + newTarget.LoadedAt + newTarget.Tabs.Count : "")}\n{newFields}";
            if (draft != null && draftKey == key) return;
            draftKey = key;
            draft = SheetBuilder.Build(newTabName, newClassName, newFields, newSamples, newTarget);
            draftInfo = new TabInfo { Columns = draft.Fields.ConvertAll(f => f.Column) };
        }

        // trang tạo tab: trái là thông tin nhập, phải là các cột đọc được, dưới là bản xem trước
        void DrawBuilder()
        {
            RefreshDraft();
            if (draft == null) return;
            using (new EditorGUILayout.VerticalScope(ui.Pane3, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
                {
                    GUILayout.Space(12);
                    using (new EditorGUILayout.VerticalScope(GUILayout.Width(BuilderFormWidth), GUILayout.ExpandHeight(true))) DrawBuilderForm();
                    GUILayout.Space(12);
                    using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true))) DrawBuilderFields();
                    GUILayout.Space(8);
                }
                GUILayout.Label("   XEM TRƯỚC SHEET", ui.Caption);
                using (new EditorGUILayout.VerticalScope(GUILayout.Height(RowHeight * 6.5f))) DrawGrid(draft.Tab, draftInfo);
                DrawBuilderBar();
            }
        }

        // ô nhập tên sheet, A1 và danh sách field
        void DrawBuilderForm()
        {
            GUILayout.Space(10);
            GUILayout.Label("Tạo sheet dữ liệu mới", ui.Section);
            GUILayout.Space(4);
            var width = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 120;
            newTabName = EditorGUILayout.TextField(new GUIContent("Tên sheet *", "Tên tab ở cuối trang Google Sheet. Asset sinh ra là Raw<Tên>.asset"), newTabName, ui.Field);
            newClassName = EditorGUILayout.TextField(new GUIContent("Ô A1 *", "Tên class của một dòng, ví dụ Weapon sinh Weapon và WeaponData"), newClassName, ui.Field);
            newSamples = EditorGUILayout.IntSlider(new GUIContent("Số dòng mẫu", "Dòng dữ liệu ví dụ để biết cách điền, 0 là chỉ có header"), newSamples, 0, 10);
            EditorGUIUtility.labelWidth = width;
            GUILayout.Space(6);

            GUILayout.Label("DANH SÁCH FIELD · mỗi dòng một field", ui.Caption);
            builderTextScroll = EditorGUILayout.BeginScrollView(builderTextScroll, GUILayout.ExpandHeight(true));
            newFields = EditorGUILayout.TextArea(newFields, ui.Area, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
            GUILayout.Label("int Id  ·  WeaponKind Kind  ·  List<int> Costs  ·  n_Id  ·  chỉ ghi tên thì đoán kiểu", ui.Hint);
            GUILayout.Label("Thêm giá trị mẫu bằng =  và ghi chú bằng //  :  float Damage = 12.5 // sát thương", ui.Hint);

            // chốt trước khi vẽ ô chọn kiểu để số control không đổi giữa Layout và event
            var isEnum = addType == SheetTypes.All.Length;
            using (new EditorGUILayout.HorizontalScope())
            {
                addContainer = Dropdown(addContainer, ContainerLabels, GUILayout.Width(60));
                addType = Dropdown(addType, TypeLabels, GUILayout.Width(120));
                addName = EditorGUILayout.TextField(addName, ui.Field);
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(addName) || isEnum && string.IsNullOrWhiteSpace(addEnum)))
                {
                    if (Small(new GUIContent("+ Field", "Thêm field vào cuối danh sách"), GUILayout.Width(64)))
                    {
                        var container = addContainer == 1 ? "li." : addContainer == 2 ? "ar." : "";
                        var header = isEnum ? $"s_{addName.Trim()}:{addEnum.Trim()}" : $"{SheetTypes.All[addType].Prefixes[0]}_{addName.Trim()}";
                        newFields = newFields.TrimEnd() + (string.IsNullOrWhiteSpace(newFields) ? "" : "\n") + container + header;
                        addName = string.Empty;
                        GUI.FocusControl(null);
                    }
                }
            }
            if (isEnum) DrawEnumPicker();
            GUILayout.Space(4);
        }

        // ô tên enum: gõ tay hoặc chọn trong project
        void DrawEnumPicker()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Enum", GUILayout.Width(60));
                addEnum = EditorGUILayout.TextField(addEnum, ui.Field);
                var content = new GUIContent("Chọn...", "Enum có trong code của project. Enum chưa có hoặc nằm trong package thì gõ tên");
                var rect = GUILayoutUtility.GetRect(content, ui.Popup, GUILayout.Width(80));
                var open = EditorGUI.DropdownButton(rect, content, FocusType.Keyboard, ui.Popup);
                Arrow(rect);
                if (!open) return;
                GUI.FocusControl(null);
                new EnumDropdown(name =>
                {
                    addEnum = name;
                    Repaint();
                }).Show(rect);
            }
        }

        static string[] typeLabels;

        // tên kiểu cho ô chọn nhanh, mục cuối là enum
        static string[] TypeLabels => typeLabels ??= new List<string>(Array.ConvertAll(SheetTypes.All, t => t.TypeName.Substring(t.TypeName.LastIndexOf('.') + 1))) { "enum" }.ToArray();

        // các cột tool đọc được từ danh sách kèm lỗi và cảnh báo
        void DrawBuilderFields()
        {
            GUILayout.Space(10);
            GUILayout.Label($"Đọc được {draft.Fields.Count} field", ui.Section);
            GUILayout.Space(4);
            builderFieldScroll = EditorGUILayout.BeginScrollView(builderFieldScroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < draft.Fields.Count; i++)
            {
                var f = draft.Fields[i];
                var rect = GUILayoutUtility.GetRect(10, RowHeight, GUILayout.ExpandWidth(true));
                if (i % 2 == 1) EditorGUI.DrawRect(rect, Styles.Stripe);
                GUI.Label(new Rect(rect.x, rect.y, 28, rect.height), SheetGenerator.Letter(i), ui.Center);
                GUI.Label(new Rect(rect.x + 30, rect.y, 170, rect.height), f.Header, ui.MonoBold);
                var (text, color) = f.Error != null ? ("✗ " + f.Error, Styles.Red)
                    : f.Warning != null ? ("! " + f.Warning, Styles.Orange)
                    : f.Guessed ? (f.Column.Describe + "  (đoán theo tên)", Styles.Yellow)
                    : (f.Column.Describe, Styles.Green);
                var old = GUI.contentColor;
                GUI.contentColor = color;
                GUI.Label(new Rect(rect.x + 206, rect.y, rect.width - 210, rect.height), new GUIContent(text + (string.IsNullOrEmpty(f.Note) ? "" : "  ·  " + f.Note), text), ui.Mono);
                GUI.contentColor = old;
            }
            GUILayout.Space(6);
            foreach (var e in draft.Errors) Message("✗ " + e, Styles.Red);
            foreach (var w in draft.Warnings) Message("! " + w, Styles.Orange);
            EditorGUILayout.EndScrollView();
        }

        // một dòng lỗi hoặc cảnh báo có xuống dòng
        void Message(string text, Color color)
        {
            var old = GUI.contentColor;
            GUI.contentColor = color;
            GUILayout.Label(text, ui.Body);
            GUI.contentColor = old;
        }

        // chọn sheet đích, copy để dán tay hoặc tạo thẳng trên Google
        void DrawBuilderBar()
        {
            using (new EditorGUILayout.HorizontalScope(ui.Bar))
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(300)))
                {
                    var names = sources.ConvertAll(s => s.name).ToArray();
                    var index = Dropdown("Thêm vào Google Sheet", sources.IndexOf(newTarget), names);
                    if (index >= 0) newTarget = sources[index];
                    GUILayout.Label(sources.Count == 0 ? "Chưa có sheet nào, bấm + Thêm sheet để dán link" : "Cần share quyền Editor cho email service account", ui.Hint);
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(draft.Errors.Count > 0))
                {
                    if (Secondary(new GUIContent("Copy để dán", "Tạo tab trống trên Google Sheet, bấm ô A1 rồi Ctrl+V")))
                    {
                        EditorGUIUtility.systemCopyBuffer = SheetBuilder.ToTsv(draft);
                        ShowNotification(new GUIContent("Đã copy, bấm ô A1 của tab trống rồi Ctrl+V"));
                    }
                    using (new EditorGUI.DisabledScope(!newTarget || string.IsNullOrEmpty(newTarget.SpreadsheetId) || GoogleSheetClient.ServiceEmail == null))
                        if (Primary(new GUIContent("Tạo trên Google Sheet", "Thêm tab mới, không đụng tới tab đang có"))) CreateOnGoogle();
                }
            }
        }

        // hỏi lại, tạo tab trên Google rồi tải sheet về để xem
        void CreateOnGoogle()
        {
            var target = newTarget;
            var headers = string.Join("\n", draft.Fields.ConvertAll(f => "  " + f.Header));
            if (!EditorUtility.DisplayDialog("Tạo sheet", $"Thêm sheet '{draft.TabName}' (A1 = {draft.ClassName}) vào '{target.name}'?\n\n{draft.Fields.Count} cột, {newSamples} dòng mẫu:\n{headers}", "Tạo", "Huỷ")) GUIUtility.ExitGUI();
            try
            {
                EditorUtility.DisplayProgressBar("Sheet Builder", "Đang tạo sheet trên Google...", 0.5f);
                GoogleSheetClient.CreateTab(target.SpreadsheetId, draft);
            }
            catch (Exception e)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Tạo sheet lỗi", e.Message, "OK");
                GUIUtility.ExitGUI();
            }
            EditorUtility.ClearProgressBar();
            Select(target);
            detail = Detail.Data;
            target.SelectedTab = int.MaxValue;
            Load(target);
        }
    }
}
