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

    // dấu của lần Generate Asset gần nhất: mã băm dữ liệu tab và thời điểm ghi file asset
    [Serializable]
    public class AssetStamp
    {
        public string Tab;
        public string Hash;
        public long AssetTime;
    }

    // một ô đã sửa trong tool, giữ giá trị lúc tải để huỷ hoặc so với Google trước khi ghi đè
    [Serializable]
    public class SheetEdit
    {
        public string Tab;
        public int Row;
        public int Column;
        public string Old;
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
        public List<SheetEdit> Edits = new();
        public List<string> RemoteTabs = new();
        public bool RemoteKnown;
        public List<AssetStamp> AssetStamps = new();
        [NonSerialized] public string RemoteCheckedAt;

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

        // tab chỉ có trong tool, chưa có trên Google; chưa biết danh sách Google thì coi như có
        public bool IsLocalOnly(SheetTab tab) => RemoteKnown && !RemoteTabs.Contains(tab.Name);

        // nhớ danh sách tab đang có trên Google, trả true khi khác lần trước
        public bool SetRemoteTabs(List<string> names)
        {
            var changed = !RemoteKnown || RemoteTabs.Count != names.Count || RemoteTabs.Exists(n => !names.Contains(n));
            RemoteTabs = new List<string>(names);
            RemoteKnown = true;
            RemoteCheckedAt = DateTime.Now.ToString("HH:mm dd/MM");
            return changed;
        }

        // ghi dấu asset của một tab, thay dấu cũ cùng tên
        public void SetAssetStamp(string tab, string hash, long assetTime)
        {
            AssetStamps.RemoveAll(x => x.Tab == tab);
            AssetStamps.Add(new AssetStamp { Tab = tab, Hash = hash, AssetTime = assetTime });
        }

        // ô đã sửa trong tool, null khi chưa sửa
        public SheetEdit FindEdit(SheetTab tab, int row, int column) => Edits.Find(e => e.Tab == tab.Name && e.Row == row && e.Column == column);

        // sửa một ô trong tool, nhớ giá trị gốc; sửa về đúng giá trị gốc thì bỏ ghi nhận; tab chưa có trên Google thì không có gốc để nhớ
        public void SetCell(SheetTab tab, int row, int column, string text)
        {
            var cells = tab.Rows[row].Cells;
            while (cells.Count <= column) cells.Add(string.Empty);
            if (cells[column] == text) return;
            var edit = FindEdit(tab, row, column);
            if (edit == null)
            {
                if (!IsLocalOnly(tab)) Edits.Add(new SheetEdit { Tab = tab.Name, Row = row, Column = column, Old = cells[column] });
            }
            else if (edit.Old == text) Edits.Remove(edit);
            cells[column] = text;
        }

        // trả mọi ô đã sửa về giá trị lúc tải
        public void RevertEdits()
        {
            foreach (var e in Edits)
            {
                var tab = FindTab(e.Tab);
                if (tab != null && e.Row < tab.Rows.Count && e.Column < tab.Rows[e.Row].Cells.Count) tab.Rows[e.Row].Cells[e.Column] = e.Old;
            }
            Edits.Clear();
        }
    }
}
