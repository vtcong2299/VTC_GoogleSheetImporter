using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    [Serializable]
    public class SheetRow
    {
        public List<string> Cells = new();

        // lấy ô theo cột, ngoài phạm vi trả chuỗi rỗng
        public string Get(int col) => col < Cells.Count ? Cells[col] ?? string.Empty : string.Empty;
    }

    [Serializable]
    public class SheetTab
    {
        public string Name;
        public List<SheetRow> Rows = new();

        public string ClassName => Rows.Count > 0 ? SheetSource.ToIdentifier(Rows[0].Get(0)) : string.Empty;
        public SheetRow Header => Rows.Count > 1 ? Rows[1] : null;
        public string AssetName => "Raw" + Name.Replace(" ", "");
        public bool Skipped => Name.StartsWith("#") || Name.StartsWith("_");

        // lý do tab không sinh được, null khi hợp lệ
        public string Problem
        {
            get
            {
                if (Skipped) return "tên tab bắt đầu bằng # hoặc _ nên bỏ qua";
                if (Rows.Count < 2) return "tab cần ít nhất 2 dòng: A1 là tên class, dòng 2 là header";
                if (string.IsNullOrEmpty(ClassName)) return "ô A1 chưa ghi tên class";
                return null;
            }
        }
    }

    public class SheetSource : ScriptableObject
    {
        static readonly Regex IdInUrl = new(@"/spreadsheets/d/([A-Za-z0-9_-]+)");

        public string SpreadsheetId;
        public string Namespace;
        public string ScriptFolder = "Assets";
        public string AssetFolder = "Assets";
        public string SpriteFolder;
        public string PrefabFolder;
        public string SearchFolder;
        public Sprite DefaultSprite;
        public bool FillEmptyFromAbove = true;
        public List<SheetTab> Tabs = new();
        public string LoadedAt;
        public int SelectedTab;

        public string Url => $"https://docs.google.com/spreadsheets/d/{SpreadsheetId}/edit";

        // nhận cả link sheet lẫn id, trả về id
        public static string ExtractId(string text)
        {
            text = text?.Trim() ?? string.Empty;
            var match = IdInUrl.Match(text);
            return match.Success ? match.Groups[1].Value : text;
        }

        // đổi chuỗi bất kỳ thành tên class hợp lệ
        public static string ToIdentifier(string text)
        {
            text = Regex.Replace(text?.Trim() ?? string.Empty, @"[^A-Za-z0-9_]", "");
            if (text.Length > 0 && char.IsDigit(text[0])) text = "_" + text;
            return text;
        }

        // tìm tab theo tên
        public SheetTab FindTab(string name) => Tabs.Find(t => t.Name == name);
    }
}
