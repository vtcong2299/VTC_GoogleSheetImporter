using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public partial class SheetImporterWindow
    {
        #region Drawing helpers

        // khối nền chứa nội dung, dùng ở trang Hướng dẫn và Cài đặt
        void Card(Action draw)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(10);
                using (new EditorGUILayout.VerticalScope(ui.Card)) draw();
                GUILayout.Space(10);
            }
            GUILayout.Space(8);
        }

        // nút hành động chính màu nhấn
        bool Primary(GUIContent content, params GUILayoutOption[] options) => GUILayout.Button(content, ui.Primary, options);

        // nút phụ cùng chiều cao với nút chính
        bool Secondary(GUIContent content, params GUILayoutOption[] options) => GUILayout.Button(content, ui.Secondary, options);

        // nút nhỏ cho thanh công cụ và hàng nhập liệu
        bool Small(GUIContent content, params GUILayoutOption[] options) => GUILayout.Button(content, ui.Mini, options);

        // nút trang trên thanh công cụ, chìm xuống khi đang mở
        bool Nav(bool on, GUIContent content, params GUILayoutOption[] options) => GUILayout.Toggle(on, content, ui.Mini, options);

        // ô chọn danh sách kèm mũi tên
        int Dropdown(int index, string[] labels, params GUILayoutOption[] options) => Dropdown(null, index, labels, options);

        // ô chọn danh sách có nhãn phía trước
        int Dropdown(string label, int index, string[] labels, params GUILayoutOption[] options)
        {
            index = label == null ? EditorGUILayout.Popup(index, labels, ui.Popup, options) : EditorGUILayout.Popup(label, index, labels, ui.Popup, options);
            Arrow(GUILayoutUtility.GetLastRect());
            return index;
        }

        // mũi tên ở cuối ô chọn
        void Arrow(Rect r) => GUI.Label(new Rect(r.xMax - 18, r.y, 14, 18), "▾", ui.Center);

        // ô tìm kiếm có kính lúp
        string SearchField(string value, params GUILayoutOption[] options)
        {
            value = EditorGUILayout.TextField(value, ui.Search, options);
            var r = GUILayoutUtility.GetLastRect();
            GUI.Label(new Rect(r.x + 5, r.y + 2, 14, 14), EditorGUIUtility.IconContent("d_Search Icon"), GUIStyle.none);
            return value;
        }

        // tô nền bo góc bằng một style, nhân thêm màu
        static void Back(Rect rect, GUIStyle style, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = old * color;
            style.Draw(rect, GUIContent.none, false, false, false, false);
            GUI.color = old;
        }

        // nền một dòng trong danh sách: đang chọn thì chìm, rê chuột thì sáng
        void RowBack(Rect rect, bool selected)
        {
            var r = new Rect(rect.x + 5, rect.y + 1, rect.width - 11, rect.height - 2);
            if (selected) Back(r, ui.Selected, Color.white);
            else if (rect.Contains(Event.current.mousePosition)) Back(r, ui.Hovered, Color.white);
        }

        // nhãn trạng thái dạng viên thuốc
        void Pill(Rect rect, string text, Color color, string tooltip = null)
        {
            var content = new GUIContent(text, tooltip);
            var width = Mathf.Min(ui.Pill.CalcSize(content).x + 14, rect.width);
            var r = new Rect(rect.x, rect.y + (rect.height - 18) / 2, width, 18);
            Back(r, ui.PillBack, new Color(color.r, color.g, color.b, 0.18f));
            var old = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(r, content, ui.Pill);
            GUI.contentColor = old;
        }

        // chấm tròn màu trạng thái
        void Dot(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.Label(rect, "●", ui.Dot);
            GUI.color = old;
        }

        // đường kẻ dọc ngăn cột
        static void VLine(Rect r) => EditorGUI.DrawRect(new Rect(r.xMax - 1, r.y, 1, r.height), Styles.Line);

        sealed class Styles : IDisposable
        {
            static readonly bool Pro = EditorGUIUtility.isProSkin;
            public static readonly Color Accent = Pro ? new Color(0.30f, 0.56f, 0.98f) : new Color(0.18f, 0.45f, 0.9f);
            public static readonly Color Green = Pro ? new Color(0.42f, 0.83f, 0.52f) : new Color(0.1f, 0.55f, 0.25f);
            public static readonly Color Yellow = Pro ? new Color(0.95f, 0.8f, 0.35f) : new Color(0.65f, 0.5f, 0f);
            public static readonly Color Orange = Pro ? new Color(1f, 0.62f, 0.3f) : new Color(0.8f, 0.4f, 0f);
            public static readonly Color Red = Pro ? new Color(1f, 0.45f, 0.45f) : new Color(0.8f, 0.15f, 0.15f);
            public static readonly Color Gray = Pro ? new Color(0.58f, 0.58f, 0.58f) : new Color(0.4f, 0.4f, 0.4f);
            public static readonly Color Hover = Pro ? new Color(1f, 1f, 1f, 0.05f) : new Color(0f, 0f, 0f, 0.05f);
            public static readonly Color Stripe = Pro ? new Color(1f, 1f, 1f, 0.022f) : new Color(0f, 0f, 0f, 0.03f);
            public static readonly Color Header = Pro ? new Color(0.2f, 0.2f, 0.2f) : new Color(0.84f, 0.84f, 0.84f);
            public static readonly Color Line = Pro ? new Color(0f, 0f, 0f, 0.35f) : new Color(0f, 0f, 0f, 0.14f);
            public static readonly Color GridLine = Pro ? new Color(1f, 1f, 1f, 0.06f) : new Color(0f, 0f, 0f, 0.1f);

            static readonly Color Base = Pro ? new Color(0.235f, 0.235f, 0.235f) : new Color(0.89f, 0.89f, 0.89f);
            static readonly Color BaseHover = Pro ? new Color(0.29f, 0.29f, 0.29f) : new Color(0.96f, 0.96f, 0.96f);
            static readonly Color BaseActive = Pro ? new Color(0.18f, 0.18f, 0.18f) : new Color(0.8f, 0.8f, 0.8f);
            static readonly Color TextColor = Pro ? new Color(0.87f, 0.87f, 0.87f) : new Color(0.1f, 0.1f, 0.1f);
            static readonly Color AccentText = Pro ? new Color(0.56f, 0.73f, 1f) : new Color(0.1f, 0.35f, 0.78f);
            static readonly Color AccentHover = Pro ? new Color(0.20f, 0.275f, 0.415f) : new Color(0.82f, 0.89f, 1f);
            static readonly Color AccentActive = Pro ? new Color(0.15f, 0.215f, 0.33f) : new Color(0.72f, 0.81f, 0.95f);
            static readonly Color FieldColor = Pro ? new Color(0.17f, 0.17f, 0.17f) : new Color(0.95f, 0.95f, 0.95f);

            readonly Emboss emboss = new();
            readonly List<Texture2D> textures = new();
            public readonly GUIStyle Card;
            public readonly GUIStyle Pane1;
            public readonly GUIStyle Pane2;
            public readonly GUIStyle Pane3;
            public readonly GUIStyle Bar;
            public readonly GUIStyle Title;
            public readonly GUIStyle Section;
            public readonly GUIStyle Caption;
            public readonly GUIStyle Body;
            public readonly GUIStyle Hint;
            public readonly GUIStyle Item;
            public readonly GUIStyle ItemBold;
            public readonly GUIStyle Pill;
            public readonly GUIStyle Dot;
            public readonly GUIStyle Mono;
            public readonly GUIStyle MonoBold;
            public readonly GUIStyle Cell;
            public readonly GUIStyle CellBold;
            public readonly GUIStyle CellDim;
            public readonly GUIStyle Center;
            public readonly GUIStyle Right;
            public readonly GUIStyle SubTab;
            public readonly GUIStyle SubTabOn;
            public readonly GUIStyle Primary;
            public readonly GUIStyle Secondary;
            public readonly GUIStyle Mini;
            public readonly GUIStyle Popup;
            public readonly GUIStyle Toolbar;
            public readonly GUIStyle Field;
            public readonly GUIStyle Area;
            public readonly GUIStyle Search;
            public readonly GUIStyle Selected;
            public readonly GUIStyle Hovered;
            public readonly GUIStyle PillBack;
            public readonly GUIStyle ToolbarTitle;

            // tạo style một lần cho cửa sổ
            public Styles()
            {
                Pane1 = Pane(Pro ? new Color(0.16f, 0.16f, 0.16f) : new Color(0.78f, 0.78f, 0.78f));
                Pane2 = Pane(Pro ? new Color(0.19f, 0.19f, 0.19f) : new Color(0.83f, 0.83f, 0.83f));
                Pane3 = Pane(Pro ? new Color(0.22f, 0.22f, 0.22f) : new Color(0.88f, 0.88f, 0.88f));
                Bar = new GUIStyle { padding = new RectOffset(12, 10, 8, 8), fixedHeight = 52, normal = { background = Tex(Pro ? new Color(0.2f, 0.2f, 0.2f) : new Color(0.85f, 0.85f, 0.85f)) } };
                Section = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
                Caption = new GUIStyle(EditorStyles.miniBoldLabel) { normal = { textColor = Gray }, padding = new RectOffset(4, 4, 2, 2) };
                Body = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true };
                Hint = new GUIStyle(EditorStyles.miniLabel) { clipping = TextClipping.Clip, richText = true, normal = { textColor = Gray } };
                Item = new GUIStyle(EditorStyles.label) { clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft };
                ItemBold = new GUIStyle(Item) { fontStyle = FontStyle.Bold };
                Pill = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
                Dot = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, fontSize = 10, normal = { textColor = Color.white } };
                Mono = new GUIStyle(EditorStyles.label) { clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft };
                MonoBold = new GUIStyle(Mono) { fontStyle = FontStyle.Bold };
                Cell = new GUIStyle(EditorStyles.label) { clipping = TextClipping.Clip, padding = new RectOffset(6, 4, 0, 0), alignment = TextAnchor.MiddleLeft };
                CellBold = new GUIStyle(Cell) { fontStyle = FontStyle.Bold };
                CellDim = new GUIStyle(Cell) { normal = { textColor = Gray }, fontStyle = FontStyle.Italic };
                Center = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Gray } };
                Right = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight, normal = { textColor = Gray } };
                SubTab = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset(12, 12, 0, 0), normal = { textColor = Gray }, hover = { textColor = Pro ? Color.white : Color.black } };
                SubTabOn = new GUIStyle(SubTab) { fontStyle = FontStyle.Bold, normal = { textColor = Accent }, hover = { textColor = Accent } };
                Primary = Raised(Base, 9, AccentText, AccentHover, AccentActive, new Color(0.35f, 0.59f, 1f, 0.6f));
                Primary.fontStyle = FontStyle.Bold;
                Primary.fixedHeight = 26;
                Primary.padding = new RectOffset(12, 12, 4, 4);
                Secondary = Raised(Base, 9, TextColor, BaseHover, BaseActive);
                Secondary.fixedHeight = 26;
                Secondary.padding = new RectOffset(10, 10, 4, 4);
                Mini = Raised(Base, 6, TextColor, BaseHover, BaseActive);
                Mini.fontSize = EditorStyles.miniLabel.fontSize;
                Mini.fixedHeight = 18;
                Mini.margin = new RectOffset(4, 4, 1, 1);
                Mini.padding = new RectOffset(8, 8, 1, 2);
                Popup = new GUIStyle(Mini) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 18, 1, 2) };
                Toolbar = new GUIStyle { fixedHeight = 30, padding = new RectOffset(6, 6, 5, 5), normal = { background = Tex(Pro ? new Color(0.235f, 0.235f, 0.235f) : new Color(0.8f, 0.8f, 0.8f)) } };

                Field = Sunken(new GUIStyle(EditorStyles.textField) { padding = new RectOffset(7, 7, 2, 2) });
                Area = Sunken(new GUIStyle(EditorStyles.textArea) { padding = new RectOffset(8, 8, 6, 6) });
                Search = new GUIStyle(Field) { padding = new RectOffset(22, 7, 2, 2) };
                Title = new GUIStyle(Field) { fontSize = 15, fontStyle = FontStyle.Bold, padding = new RectOffset(8, 8, 2, 2), alignment = TextAnchor.MiddleLeft };

                Selected = Panel(Emboss.Shape.Inset, 8, Pro ? new Color(0.15f, 0.20f, 0.28f) : new Color(0.74f, 0.82f, 0.94f));
                Hovered = Panel(Emboss.Shape.Flat, 8, Hover);
                PillBack = Panel(Emboss.Shape.Flat, 9, Color.white);
                Card = Panel(Emboss.Shape.Raised, 10, Pro ? new Color(0.25f, 0.25f, 0.25f) : new Color(0.93f, 0.93f, 0.93f));
                Card.padding = new RectOffset(14, 14, 12, 12);
                ToolbarTitle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft };
            }

            // nút dập nổi, rê chuột sáng lên, bấm hoặc đang bật thì chìm xuống
            GUIStyle Raised(Color fill, int radius, Color text, Color hover, Color active, Color line = default)
            {
                var style = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter };
                var bright = Color.Lerp(text, Pro ? Color.white : Color.black, 0.5f);
                emboss.Set(style.normal, Emboss.Shape.Raised, fill, text, radius, line);
                emboss.Set(style.focused, Emboss.Shape.Raised, fill, text, radius, line);
                emboss.Set(style.hover, Emboss.Shape.Raised, hover, bright, radius, line);
                // cùng kích thước texture với nút nổi nên vùng bóng để trống khi chìm
                emboss.Set(style.active, Emboss.Shape.Pressed, active, text, radius, line);
                emboss.Set(style.onNormal, Emboss.Shape.Pressed, active, AccentText, radius, line);
                emboss.Set(style.onFocused, Emboss.Shape.Pressed, active, AccentText, radius, line);
                emboss.Set(style.onHover, Emboss.Shape.Pressed, active, AccentText, radius, line);
                emboss.Set(style.onActive, Emboss.Shape.Pressed, active, AccentText, radius, line);
                Emboss.Fit(style, Emboss.Shape.Raised, radius);
                return style;
            }

            // ô nhập dập chìm, đang gõ thì có viền màu nhấn
            GUIStyle Sunken(GUIStyle style)
            {
                foreach (var state in new[] { style.normal, style.hover, style.active }) emboss.Set(state, Emboss.Shape.Inset, FieldColor, TextColor, 7);
                emboss.Set(style.focused, Emboss.Shape.Inset, FieldColor, TextColor, 7, new Color(Accent.r, Accent.g, Accent.b, 0.8f));
                Emboss.Fit(style, Emboss.Shape.Inset, 7);
                return style;
            }

            // khối nền bo góc không có trạng thái
            GUIStyle Panel(Emboss.Shape shape, int radius, Color fill)
            {
                var style = new GUIStyle();
                emboss.Set(style.normal, shape, fill, TextColor, radius);
                Emboss.Fit(style, shape, radius);
                return style;
            }

            // style nền cho một cột
            GUIStyle Pane(Color color) => new() { padding = new RectOffset(0, 0, 0, 0), normal = { background = Tex(color) } };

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
                emboss.Dispose();
            }
        }

        #endregion
    }
}
