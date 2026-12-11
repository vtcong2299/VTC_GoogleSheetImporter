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

        // nhãn trạng thái dạng viên thuốc
        void Pill(Rect rect, string text, Color color, string tooltip = null)
        {
            var content = new GUIContent(text, tooltip);
            var width = Mathf.Min(ui.Pill.CalcSize(content).x + 14, rect.width);
            var r = new Rect(rect.x, rect.y + (rect.height - 18) / 2, width, 18);
            EditorGUI.DrawRect(r, new Color(color.r, color.g, color.b, 0.18f));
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
            public static readonly Color Selection = Pro ? new Color(0.30f, 0.56f, 0.98f, 0.22f) : new Color(0.18f, 0.45f, 0.9f, 0.16f);
            public static readonly Color Hover = Pro ? new Color(1f, 1f, 1f, 0.05f) : new Color(0f, 0f, 0f, 0.05f);
            public static readonly Color Stripe = Pro ? new Color(1f, 1f, 1f, 0.022f) : new Color(0f, 0f, 0f, 0.03f);
            public static readonly Color Header = Pro ? new Color(0.2f, 0.2f, 0.2f) : new Color(0.84f, 0.84f, 0.84f);
            public static readonly Color Line = Pro ? new Color(0f, 0f, 0f, 0.35f) : new Color(0f, 0f, 0f, 0.14f);
            public static readonly Color GridLine = Pro ? new Color(1f, 1f, 1f, 0.06f) : new Color(0f, 0f, 0f, 0.1f);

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
            public readonly GUIStyle ToolbarTitle;

            // tạo style một lần cho cửa sổ
            public Styles()
            {
                Pane1 = Pane(Pro ? new Color(0.16f, 0.16f, 0.16f) : new Color(0.78f, 0.78f, 0.78f));
                Pane2 = Pane(Pro ? new Color(0.19f, 0.19f, 0.19f) : new Color(0.83f, 0.83f, 0.83f));
                Pane3 = Pane(Pro ? new Color(0.22f, 0.22f, 0.22f) : new Color(0.88f, 0.88f, 0.88f));
                Card = new GUIStyle { padding = new RectOffset(14, 14, 12, 12), normal = { background = Tex(Pro ? new Color(0.25f, 0.25f, 0.25f) : new Color(0.93f, 0.93f, 0.93f)) } };
                Bar = new GUIStyle { padding = new RectOffset(12, 10, 8, 8), fixedHeight = 52, normal = { background = Tex(Pro ? new Color(0.2f, 0.2f, 0.2f) : new Color(0.85f, 0.85f, 0.85f)) } };
                Title = new GUIStyle(EditorStyles.textField) { fontSize = 15, fontStyle = FontStyle.Bold, padding = new RectOffset(3, 3, 3, 3), normal = { background = null }, hover = { background = Tex(Pro ? new Color(1f, 1f, 1f, 0.05f) : new Color(0f, 0f, 0f, 0.05f)) }, focused = { background = Tex(Pro ? new Color(0.14f, 0.14f, 0.14f) : Color.white) } };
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
                Primary = new GUIStyle(GUI.skin.button)
                {
                    fontStyle = FontStyle.Bold,
                    fixedHeight = 26,
                    padding = new RectOffset(12, 12, 4, 4),
                    normal = { background = Tex(Accent), textColor = Color.white },
                    hover = { background = Tex(Color.Lerp(Accent, Color.white, 0.15f)), textColor = Color.white },
                    active = { background = Tex(Color.Lerp(Accent, Color.black, 0.2f)), textColor = Color.white },
                    border = new RectOffset(0, 0, 0, 0)
                };
                Secondary = new GUIStyle(GUI.skin.button) { fixedHeight = 26, padding = new RectOffset(10, 10, 4, 4) };
                ToolbarTitle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft };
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
            }
        }

        #endregion
    }
}
