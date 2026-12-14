using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    // sinh nền bo góc dập nổi / dập chìm cho GUIStyle, có bản 2x cho màn hình độ phân giải cao
    sealed class Emboss : IDisposable
    {
        // Pressed là dập chìm nhưng chừa vùng bóng như Raised để dùng chung border
        public enum Shape { Raised, Pressed, Inset, Flat }

        // khoảng bóng đổ ra ngoài nút
        const int Pad = 5;
        const int MinEdge = 8;

        static readonly bool Pro = EditorGUIUtility.isProSkin;
        static readonly float LightOut = Pro ? 0.10f : 0.85f;
        static readonly float DarkOut = Pro ? 0.50f : 0.26f;
        static readonly float LightIn = Pro ? 0.07f : 0.75f;
        static readonly float DarkIn = Pro ? 0.55f : 0.28f;
        static readonly float Rim = Pro ? 0.07f : 0.6f;

        readonly List<Texture2D> textures = new();

        // gán nền và màu chữ cho một trạng thái, line là màu viền (trong suốt thì không có viền)
        public void Set(GUIStyleState state, Shape shape, Color fill, Color text, int radius, Color line = default)
        {
            state.background = Draw(shape, fill, line, radius, 1);
            state.scaledBackgrounds = new[] { Draw(shape, fill, line, radius, 2) };
            state.textColor = text;
        }

        // đặt border và overflow khớp với texture đã sinh
        public static void Fit(GUIStyle style, Shape shape, int radius)
        {
            var pad = shape == Shape.Raised || shape == Shape.Pressed ? Pad : 0;
            var edge = pad + Mathf.Max(radius, MinEdge);
            style.border = new RectOffset(edge, edge, edge, edge);
            style.overflow = new RectOffset(pad, pad, pad, pad);
        }

        // vẽ texture 9 mảnh: bóng sáng góc trên trái, bóng tối góc dưới phải
        Texture2D Draw(Shape shape, Color fill, Color line, int radius, int scale)
        {
            var pad = shape == Shape.Raised || shape == Shape.Pressed ? Pad : 0;
            var size = (pad + Mathf.Max(radius, MinEdge)) * 2 + 2;
            var pixels = new Color[size * scale * size * scale];
            for (int y = 0; y < size * scale; y++)
            {
                for (int x = 0; x < size * scale; x++)
                {
                    // toạ độ tính từ tâm, y hướng xuống như màn hình
                    var p = new Vector2((x + 0.5f) / scale - size * 0.5f, size * 0.5f - (y + 0.5f) / scale);
                    var half = size * 0.5f - pad;
                    float Distance(float dx, float dy) => RoundBox(p - new Vector2(dx, dy), half, radius);

                    var color = Color.clear;
                    if (shape == Shape.Raised)
                    {
                        color = Over(color, Color.white, LightOut * Soft(-Distance(-1.5f, -1.5f), 2.5f));
                        color = Over(color, Color.black, DarkOut * Soft(-Distance(2f, 2f), 3f));
                    }
                    var d = Distance(0f, 0f);
                    var inside = Mathf.Clamp01(0.5f - d * scale);
                    var body = fill;
                    if (shape == Shape.Raised) body = Tint(body, Color.white, Rim * Mathf.Clamp01(0.5f + Distance(1f, 1f) * scale));
                    if (shape == Shape.Inset || shape == Shape.Pressed)
                    {
                        body = Tint(body, Color.white, LightIn * Soft(Distance(-1.5f, -1.5f), 2f));
                        body = Tint(body, Color.black, DarkIn * Soft(Distance(2f, 2f), 2.5f));
                    }
                    if (line.a > 0f) body = Tint(body, line, line.a * Mathf.Clamp01(0.5f + (d + 1f) * scale));
                    pixels[y * size * scale + x] = Over(color, body, body.a * inside);
                }
            }
            var texture = new Texture2D(size * scale, size * scale, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply();
            textures.Add(texture);
            return texture;
        }

        // khoảng cách có dấu tới hình vuông bo góc, âm là bên trong
        static float RoundBox(Vector2 p, float half, float radius)
        {
            var q = new Vector2(Mathf.Abs(p.x) - half + radius, Mathf.Abs(p.y) - half + radius);
            return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + Vector2.Max(q, Vector2.zero).magnitude - radius;
        }

        // chuyển khoảng cách thành độ đậm bóng, blur là nửa bề rộng vùng nhoè
        static float Soft(float distance, float blur) => Mathf.SmoothStep(0f, 1f, 0.5f + distance / (blur * 2f));

        // pha màu phủ lên màu nền, giữ alpha của nền
        static Color Tint(Color under, Color over, float alpha)
        {
            var c = Color.Lerp(under, over, alpha);
            c.a = under.a;
            return c;
        }

        // chồng một lớp màu có độ đậm alpha lên trên
        static Color Over(Color under, Color over, float alpha)
        {
            var a = alpha + under.a * (1f - alpha);
            if (a <= 0f) return Color.clear;
            var c = (over * alpha + under * (under.a * (1f - alpha))) / a;
            c.a = a;
            return c;
        }

        // huỷ texture đã tạo
        public void Dispose()
        {
            foreach (var t in textures)
                if (t) UnityEngine.Object.DestroyImmediate(t);
            textures.Clear();
        }
    }
}
