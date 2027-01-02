using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Vtcong.SheetImporter.Editor
{
    public static partial class GoogleSheetClient
    {
        const string PrefKey = "Vtcong.SheetImporter.Credential";
        const string Scope = "https://www.googleapis.com/auth/spreadsheets.readonly";
        const string WriteScope = "https://www.googleapis.com/auth/spreadsheets";
        const string TokenUrl = "https://oauth2.googleapis.com/token";
        const string Api = "https://sheets.googleapis.com/v4/spreadsheets/";
        public const string UserSettingsPath = "UserSettings/VTCSheetImporter/credential.json";
        const string NabaPath = "Packages/com.nabagame.googlesheet.importer/Editor/bb-googlesheet-data-collector.json";

        // key dùng chung cho mọi project trên máy này, nằm ngoài mọi repo
        public static readonly string SharedPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VTCSheetImporter", "credential.json");

        static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };
        static readonly Dictionary<string, (string token, DateTime expire)> Tokens = new();
        static string email;
        static string emailStamp;

        public static string CustomPath
        {
            get => EditorPrefs.GetString(PrefKey, string.Empty);
            set => EditorPrefs.SetString(PrefKey, value ?? string.Empty);
        }

        // đường dẫn file credential đang dùng theo thứ tự ưu tiên
        public static string CredentialPath
        {
            get
            {
                if (File.Exists(CustomPath)) return CustomPath;
                if (File.Exists(UserSettingsPath)) return Path.GetFullPath(UserSettingsPath);
                if (File.Exists(SharedPath)) return SharedPath;
                var naba = Path.GetFullPath(NabaPath);
                return File.Exists(naba) ? naba : null;
            }
        }

        // email service account cần được share quyền xem sheet
        public static string ServiceEmail
        {
            get
            {
                var path = CredentialPath;
                if (path == null) return null;
                var stamp = path + File.GetLastWriteTimeUtc(path).Ticks;
                if (stamp == emailStamp) return email;
                emailStamp = stamp;
                try { email = MiniJson.Parse(File.ReadAllText(path)) is Dictionary<string, object> json && json.TryGetValue("client_email", out var e) ? e as string : null; }
                catch (Exception) { email = null; }
                return email;
            }
        }

        // tải toàn bộ tab của một spreadsheet
        public static List<SheetTab> LoadAll(string spreadsheetId) => ApiOrPublic(() =>
        {
            var auth = AccessToken();
            return ApiLoadTabs(spreadsheetId, ApiTabNames(spreadsheetId, auth), auth);
        }, () => LoadPublic(spreadsheetId));

        // tên các tab đang có trên Google, không có key thì phải tải cả file
        public static List<string> TabNames(string spreadsheetId) => ApiOrPublic(() => ApiTabNames(spreadsheetId, AccessToken()), () => LoadPublic(spreadsheetId).ConvertAll(t => t.Name));

        // tải nội dung các tab theo tên
        public static List<SheetTab> LoadTabs(string spreadsheetId, List<string> names) => ApiOrPublic(() => ApiLoadTabs(spreadsheetId, names, AccessToken()), () => LoadPublic(spreadsheetId, names));

        // đọc tên tab bằng API, chỉ đọc metadata nên nhanh
        static List<string> ApiTabNames(string spreadsheetId, string auth)
        {
            var meta = Get($"{Api}{spreadsheetId}?fields=sheets.properties.title", auth);
            var names = new List<string>();
            if (!Dict(meta).TryGetValue("sheets", out var sheets)) return names;
            foreach (var sheet in List(sheets))
                names.Add((string)Dict(Dict(sheet)["properties"])["title"]);
            return names;
        }

        // tải nội dung các tab theo tên bằng API
        static List<SheetTab> ApiLoadTabs(string spreadsheetId, List<string> names, string auth)
        {
            var url = new StringBuilder($"{Api}{spreadsheetId}/values:batchGet?majorDimension=ROWS&valueRenderOption=UNFORMATTED_VALUE&dateTimeRenderOption=FORMATTED_STRING");
            foreach (var name in names) url.Append("&ranges=").Append(Uri.EscapeDataString($"'{name.Replace("'", "''")}'"));
            var ranges = List(Dict(Get(url.ToString(), auth))["valueRanges"]);

            var tabs = new List<SheetTab>();
            for (int i = 0; i < names.Count; i++)
            {
                var tab = new SheetTab { Name = names[i] };
                if (i < ranges.Count && Dict(ranges[i]).TryGetValue("values", out var values))
                {
                    foreach (var row in List(values))
                    {
                        var sheetRow = new SheetRow();
                        foreach (var cell in List(row)) sheetRow.Cells.Add(CellText(cell));
                        tab.Rows.Add(sheetRow);
                    }
                }
                tabs.Add(tab);
            }
            return tabs;
        }

        // đổi giá trị JSON của ô thành chuỗi theo chuẩn invariant
        internal static string CellText(object cell) => cell switch
        {
            null => string.Empty,
            bool b => b ? "true" : "false",
            double d when Math.Abs(d) < 1e15 && Math.Abs(d - Math.Round(d)) < 1e-12 => ((long)Math.Round(d)).ToString(CultureInfo.InvariantCulture),
            double d => d.ToString("R", CultureInfo.InvariantCulture),
            _ => cell.ToString()
        };

        // lấy access token từ service account theo quyền cần dùng, cache 55 phút
        static string AccessToken(string scope = Scope)
        {
            var path = CredentialPath ?? throw new Exception(KeyRequired);
            var json = Dict(MiniJson.Parse(File.ReadAllText(path)));
            var email = (string)json["client_email"];
            var cacheKey = email + scope;
            if (Tokens.TryGetValue(cacheKey, out var cached) && DateTime.UtcNow < cached.expire) return cached.token;

            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var header = Base64Url(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"typ\":\"JWT\"}"));
            var claims = Base64Url(Encoding.UTF8.GetBytes($"{{\"iss\":\"{email}\",\"scope\":\"{scope}\",\"aud\":\"{TokenUrl}\",\"iat\":{now},\"exp\":{now + 3600}}}"));
            var unsigned = header + "." + claims;
            using var rsa = RSA.Create();
            rsa.ImportParameters(PrivateKey((string)json["private_key"]));
            var signature = Base64Url(rsa.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = unsigned + "." + signature
            });
            var body = Send(() => Http.PostAsync(TokenUrl, form));
            var result = Dict(MiniJson.Parse(body));
            var token = (string)result["access_token"];
            Tokens[cacheKey] = (token, DateTime.UtcNow.AddMinutes(55));
            return token;
        }

        // gọi GET kèm token, trả về JSON đã parse
        static object Get(string url, string auth)
        {
            var body = Send(() =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth);
                return Http.SendAsync(request);
            });
            return MiniJson.Parse(body);
        }

        // chạy request ngoài main thread rồi chờ, đổi lỗi Google thành thông báo dễ hiểu
        static string Send(Func<Task<HttpResponseMessage>> send, string role = "Viewer")
        {
            var (code, body) = Task.Run(async () =>
            {
                using var response = await send().ConfigureAwait(false);
                return ((int)response.StatusCode, await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            }).GetAwaiter().GetResult();
            if (code >= 200 && code < 300) return body;

            var message = body;
            try
            {
                var error = Dict(MiniJson.Parse(body))["error"];
                message = error is Dictionary<string, object> e ? $"{e["message"]}" : $"{error}";
            }
            catch (Exception) { }
            if (code == 403 || code == 404) message += $"\n\nKiểm tra Spreadsheet ID và share quyền {role} cho: {ServiceEmail}";
            throw new GoogleApiException(code, $"Google trả lỗi {code}: {message}");
        }

        // đọc private key PKCS#8 dạng PEM thành tham số RSA
        static RSAParameters PrivateKey(string pem)
        {
            var b64 = pem.Replace("-----BEGIN PRIVATE KEY-----", "").Replace("-----END PRIVATE KEY-----", "").Replace("\\n", "").Replace("\n", "").Replace("\r", "").Trim();
            var der = new DerReader(Convert.FromBase64String(b64));
            der.Enter(0x30);
            der.Read(0x02);
            der.Read(0x30);
            var inner = new DerReader(der.Read(0x04));
            inner.Enter(0x30);
            inner.Read(0x02);
            var n = inner.Integer();
            var e = inner.Integer();
            var d = inner.Integer();
            var p = inner.Integer();
            var q = inner.Integer();
            var dp = inner.Integer();
            var dq = inner.Integer();
            var qi = inner.Integer();
            var half = (n.Length + 1) / 2;
            return new RSAParameters
            {
                Modulus = n,
                Exponent = e,
                D = Pad(d, n.Length),
                P = Pad(p, half),
                Q = Pad(q, half),
                DP = Pad(dp, half),
                DQ = Pad(dq, half),
                InverseQ = Pad(qi, half)
            };
        }

        // thêm số 0 phía trước cho đủ độ dài RSA yêu cầu
        static byte[] Pad(byte[] value, int length)
        {
            if (value.Length >= length) return value;
            var padded = new byte[length];
            Buffer.BlockCopy(value, 0, padded, length - value.Length, value.Length);
            return padded;
        }

        // mã base64 dạng URL dùng cho JWT
        static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        // ép kiểu object JSON
        static Dictionary<string, object> Dict(object o) => o as Dictionary<string, object> ?? throw new Exception("Phản hồi JSON không đúng dạng");

        // ép kiểu mảng JSON
        static List<object> List(object o) => o as List<object> ?? new List<object>();

        sealed class DerReader
        {
            readonly byte[] data;
            int pos;

            // đọc dữ liệu DER
            public DerReader(byte[] data) => this.data = data;

            // đi vào bên trong một SEQUENCE
            public void Enter(byte tag)
            {
                Expect(tag);
                Length();
            }

            // đọc nguyên một phần tử theo tag
            public byte[] Read(byte tag)
            {
                Expect(tag);
                var len = Length();
                var value = new byte[len];
                Buffer.BlockCopy(data, pos, value, 0, len);
                pos += len;
                return value;
            }

            // đọc INTEGER và bỏ byte 0 dẫn đầu
            public byte[] Integer()
            {
                var value = Read(0x02);
                int skip = 0;
                while (skip < value.Length - 1 && value[skip] == 0) skip++;
                if (skip == 0) return value;
                var trimmed = new byte[value.Length - skip];
                Buffer.BlockCopy(value, skip, trimmed, 0, trimmed.Length);
                return trimmed;
            }

            // kiểm tra tag hiện tại
            void Expect(byte tag)
            {
                if (data[pos++] != tag) throw new Exception("Private key không đúng định dạng PKCS#8");
            }

            // đọc độ dài DER
            int Length()
            {
                int len = data[pos++];
                if (len < 0x80) return len;
                int bytes = len & 0x7F;
                len = 0;
                for (int i = 0; i < bytes; i++) len = (len << 8) | data[pos++];
                return len;
            }
        }
    }
}
