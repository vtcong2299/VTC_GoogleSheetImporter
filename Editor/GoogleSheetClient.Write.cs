using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;

namespace Vtcong.SheetImporter.Editor
{
    using Json = Dictionary<string, object>;

    public static partial class GoogleSheetClient
    {
        const int NewTabRows = 1000;
        const int NewTabColumns = 26;
        const int MaxOptions = 500;

        // thêm một tab mới vào spreadsheet, Google từ chối nếu trùng tên nên không ghi đè tab cũ
        public static void CreateTab(string spreadsheetId, SheetDraft draft)
        {
            var body = MiniJson.Write(new Json { ["requests"] = TabRequests(draft, new Random().Next(1, int.MaxValue)) });
            var auth = AccessToken(WriteScope);
            Send(() =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, $"{Api}{spreadsheetId}:batchUpdate") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth);
                return Http.SendAsync(request);
            }, "Editor");
        }

        // id của từng tab trên Google theo tên
        public static Dictionary<string, int> TabIds(string spreadsheetId)
        {
            var meta = Get($"{Api}{spreadsheetId}?fields=sheets.properties(sheetId,title)", AccessToken());
            var ids = new Dictionary<string, int>();
            if (!Dict(meta).TryGetValue("sheets", out var sheets)) return ids;
            foreach (var sheet in List(sheets))
            {
                var properties = Dict(Dict(sheet)["properties"]);
                ids[(string)properties["title"]] = Convert.ToInt32(properties["sheetId"]);
            }
            return ids;
        }

        // xoá hẳn một tab khỏi spreadsheet theo id, không hoàn tác được từ tool
        public static void DeleteTab(string spreadsheetId, int sheetId)
        {
            var delete = new Json { ["deleteSheet"] = new Json { ["sheetId"] = sheetId } };
            var body = MiniJson.Write(new Json { ["requests"] = new List<object> { delete } });
            var auth = AccessToken(WriteScope);
            Send(() =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, $"{Api}{spreadsheetId}:batchUpdate") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth);
                return Http.SendAsync(request);
            }, "Editor");
        }

        // ghi đè nội dung từng ô (dòng, cột tính từ 0) trong một lượt, giữ nguyên chữ không để Google đổi kiểu
        public static void WriteCells(string spreadsheetId, List<(string tab, int row, int column, string text)> cells)
        {
            var data = cells.ConvertAll(c => (object)new Json
            {
                ["range"] = $"'{c.tab.Replace("'", "''")}'!{EnumCheck.ColumnName(c.column)}{c.row + 1}",
                ["values"] = new List<object> { new List<object> { c.text } }
            });
            var body = MiniJson.Write(new Json { ["valueInputOption"] = "RAW", ["data"] = data });
            var auth = AccessToken(WriteScope);
            Send(() =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, $"{Api}{spreadsheetId}/values:batchUpdate") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth);
                return Http.SendAsync(request);
            }, "Editor");
        }

        // các lệnh tạo tab, ghi ô, định dạng và dropdown, gửi chung một lượt nên lỗi là không tạo gì
        static List<object> TabRequests(SheetDraft draft, int sheetId)
        {
            var columns = draft.Columns.Count;
            var requests = new List<object>
            {
                new Json
                {
                    ["addSheet"] = new Json
                    {
                        ["properties"] = new Json
                        {
                            ["sheetId"] = sheetId,
                            ["title"] = draft.Tab.Name,
                            ["gridProperties"] = new Json { ["rowCount"] = Math.Max(NewTabRows, draft.Tab.Rows.Count + 100), ["columnCount"] = Math.Max(NewTabColumns, columns), ["frozenRowCount"] = 2 }
                        }
                    }
                }
            };

            var rows = new List<object>();
            for (int r = 0; r < draft.Tab.Rows.Count; r++)
            {
                var cells = new List<object>();
                for (int c = 0; c < draft.Tab.Rows[r].Cells.Count; c++) cells.Add(Cell(draft, r, c));
                rows.Add(new Json { ["values"] = cells });
            }
            requests.Add(new Json
            {
                ["updateCells"] = new Json
                {
                    ["start"] = new Json { ["sheetId"] = sheetId, ["rowIndex"] = 0, ["columnIndex"] = 0 },
                    ["rows"] = rows,
                    ["fields"] = "userEnteredValue,userEnteredFormat,note"
                }
            });

            for (int c = 0; c < columns; c++)
            {
                var col = draft.Columns[c];
                var range = new Json { ["sheetId"] = sheetId, ["startRowIndex"] = 2, ["startColumnIndex"] = c, ["endColumnIndex"] = c + 1 };
                // cột chữ đặt dạng văn bản để Google không tự đổi "1,2" thành số
                if (!SheetDraft.IsNumber(col) && !SheetDraft.IsBool(col))
                {
                    requests.Add(new Json
                    {
                        ["repeatCell"] = new Json
                        {
                            ["range"] = range,
                            ["cell"] = new Json { ["userEnteredFormat"] = new Json { ["numberFormat"] = new Json { ["type"] = "TEXT" } } },
                            ["fields"] = "userEnteredFormat.numberFormat"
                        }
                    });
                }
                var options = Options(col);
                if (options == null) continue;
                requests.Add(new Json
                {
                    ["setDataValidation"] = new Json
                    {
                        ["range"] = range,
                        ["rule"] = new Json
                        {
                            ["condition"] = new Json { ["type"] = "ONE_OF_LIST", ["values"] = options.ConvertAll(o => (object)new Json { ["userEnteredValue"] = o }) },
                            ["strict"] = false,
                            ["showCustomUi"] = true
                        }
                    }
                });
            }
            requests.Add(new Json
            {
                ["autoResizeDimensions"] = new Json { ["dimensions"] = new Json { ["sheetId"] = sheetId, ["dimension"] = "COLUMNS", ["startIndex"] = 0, ["endIndex"] = Math.Max(1, columns) } }
            });
            return requests;
        }

        // dữ liệu một ô: luôn ghi chữ để sheet locale vi_VN không đổi 15.5 thành ngày, dòng header có màu và ghi chú
        static Json Cell(SheetDraft draft, int row, int column)
        {
            var text = draft.Tab.Rows[row].Cells[column] ?? string.Empty;
            var cell = new Json();
            if (text.Length > 0) cell["userEnteredValue"] = new Json { ["stringValue"] = text };
            if (row == 0) cell["userEnteredFormat"] = new Json { ["textFormat"] = new Json { ["bold"] = true, ["fontSize"] = 12 } };
            if (row == 1)
            {
                cell["userEnteredFormat"] = new Json
                {
                    ["backgroundColor"] = new Json { ["red"] = 0.81, ["green"] = 0.89, ["blue"] = 0.95 },
                    ["textFormat"] = new Json { ["bold"] = true }
                };
                var note = SheetDraft.HeaderNote(draft.Columns[column]);
                if (note != null) cell["note"] = note;
            }
            return cell;
        }

        // danh sách chọn cho cột bool và enum đơn, null khi không cần; enum Flags gõ tay vì ghép nhiều giá trị
        static List<string> Options(SheetColumn col)
        {
            if (SheetDraft.IsBool(col)) return new List<string> { "TRUE", "FALSE" };
            if (col.Container != SheetContainer.None || col.EnumType == null || col.EnumType.IsDefined(typeof(FlagsAttribute), false)) return null;
            var names = new List<string>(Enum.GetNames(col.EnumType));
            return names.Count > 0 && names.Count <= MaxOptions ? names : null;
        }
    }
}
