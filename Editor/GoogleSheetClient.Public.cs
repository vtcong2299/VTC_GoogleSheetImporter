using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    // đọc sheet không cần key bằng link xuất .xlsx, sheet phải mở cho người có link
    public static partial class GoogleSheetClient
    {
        const string Docs = "https://docs.google.com/spreadsheets/d/";
        const int ExcelNameLimit = 31;
        public const string KeyRequired = "Ghi đè, tạo tab và xoá tab trên Google cần key service account. Chưa có key thì tool chỉ đọc được sheet.\n\nVào tab Cài đặt để chọn file key .json hoặc lấy key từ repo, rồi share sheet quyền Editor cho email của key.";
        static readonly Regex ViewName = new("items\\.push\\(\\{name: \"((?:[^\"\\\\]|\\\\.)*)\"");
        static readonly Regex JsEscape = new(@"\\(?:x([0-9A-Fa-f]{2})|u([0-9A-Fa-f]{4})|(.))");

        // không có key thì chỉ đọc được, không ghi lên Google
        public static bool HasKey => CredentialPath != null;

        // đọc bằng API khi có key, không có key hoặc API trả 403/404 thì đọc không cần key
        static T ApiOrPublic<T>(Func<T> api, Func<T> open)
        {
            if (!HasKey) return open();
            try { return api(); }
            catch (GoogleApiException e) when (e.Code is 403 or 404)
            {
                T result;
                try { result = open(); }
                catch (Exception p) { throw new Exception($"{e.Message}\n\nĐã thử tải không dùng key nhưng cũng không được: {p.Message}", e); }
                Debug.Log($"[Sheet Importer] Key không đọc được sheet (lỗi {e.Code}), đã tải bằng cách không cần key.");
                return result;
            }
        }

        // tải file .xlsx một lần rồi đọc mọi tab
        static List<SheetTab> LoadPublic(string spreadsheetId)
        {
            if (string.IsNullOrEmpty(spreadsheetId)) throw new Exception("Chưa có Spreadsheet ID. Dán link Google Sheet vào tab Cấu hình.");
            var sheet = Docs + Uri.EscapeDataString(spreadsheetId);
            var (data, view) = Task.Run(async () =>
            {
                var file = Download(sheet + "/export?format=xlsx");
                var page = ViewPage(sheet + "/htmlview");
                return (await file.ConfigureAwait(false), await page.ConfigureAwait(false));
            }).GetAwaiter().GetResult();

            var tabs = XlsxReader.Read(data, out var hidden);
            RestoreNames(tabs, hidden, view);
            return tabs;
        }

        // lấy các tab theo tên từ bản tải không cần key, đúng thứ tự yêu cầu
        static List<SheetTab> LoadPublic(string spreadsheetId, List<string> names)
        {
            var tabs = LoadPublic(spreadsheetId);
            return names.ConvertAll(n => tabs.Find(t => t.Name == n) ?? throw new Exception($"Không thấy tab \"{n}\" trên Google."));
        }

        // tải file .xlsx, nhận ra trang đăng nhập của sheet riêng tư dù Google trả mã 200
        static async Task<byte[]> Download(string url)
        {
            try
            {
                using var response = await Http.GetAsync(url).ConfigureAwait(false);
                var code = (int)response.StatusCode;
                if (code == 404) throw new Exception("Google không tìm thấy sheet (lỗi 404). Kiểm tra lại Spreadsheet ID.");
                if (code == 429 || code >= 500) throw new Exception($"Google đang bận hoặc giới hạn lượt tải (lỗi {code}). Đợi một lát rồi thử lại.");
                var data = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                if (response.IsSuccessStatusCode && XlsxReader.IsXlsx(data)) return data;
            }
            catch (TaskCanceledException) { throw new Exception("Tải sheet quá lâu nên đã dừng. Kiểm tra mạng rồi thử lại."); }
            catch (HttpRequestException e) { throw new Exception($"Không kết nối được tới Google, kiểm tra mạng. ({e.Message})", e); }
            throw new Exception("Sheet đang để riêng tư nên không đọc được nếu không có key.\n\n" +
                                "Cách 1: mở sheet → Share → General access → chọn \"Anyone with the link\" và quyền \"Viewer\", rồi tải lại. Nếu đã bật mà vẫn lỗi thì chủ sheet đang tắt quyền tải xuống của người xem.\n" +
                                "Cách 2: vào tab Cài đặt chọn key service account, rồi share sheet cho email của key.");
        }

        // tải trang xem để lấy tên tab đầy đủ, lỗi thì trả rỗng vì vẫn còn tên trong file
        static async Task<string> ViewPage(string url)
        {
            try
            {
                using var response = await Http.GetAsync(url).ConfigureAwait(false);
                return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync().ConfigureAwait(false) : string.Empty;
            }
            catch (Exception) { return string.Empty; }
        }

        // file Excel cắt tên tab còn 31 ký tự và đổi ký tự cấm, lấy lại tên thật từ trang xem (trang này không có tab ẩn)
        static void RestoreNames(List<SheetTab> tabs, List<bool> hidden, string view)
        {
            var names = new List<string>();
            foreach (Match match in ViewName.Matches(view)) names.Add(JsText(match.Groups[1].Value));
            var restored = names.Count > 0 && names.Count == hidden.FindAll(h => !h).Count;
            for (int i = 0, n = 0; i < tabs.Count; i++)
            {
                if (restored && !hidden[i]) tabs[i].Name = names[n++];
                else if (tabs[i].Name.Length >= ExcelNameLimit) Debug.LogWarning($"[Sheet Importer] Tên tab \"{tabs[i].Name}\" có thể bị cắt còn {ExcelNameLimit} ký tự vì tải không dùng key.");
            }
        }

        // giải mã chuỗi JavaScript
        static string JsText(string text) => JsEscape.Replace(text, m =>
        {
            var hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            if (hex.Length > 0) return ((char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString();
            return m.Groups[3].Value switch { "n" => "\n", "t" => "\t", "r" => "\r", var c => c };
        });
    }

    // lỗi Google trả về kèm mã HTTP
    public class GoogleApiException : Exception
    {
        public readonly int Code;

        // giữ mã lỗi để biết khi nào thử cách không cần key
        public GoogleApiException(int code, string message) : base(message) => Code = code;
    }
}
