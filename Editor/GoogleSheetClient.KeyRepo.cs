using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace Vtcong.SheetImporter.Editor
{
    // lấy key từ repo git private bằng đăng nhập git có sẵn của máy, không lưu mật khẩu hay token
    public static partial class GoogleSheetClient
    {
        const string KeyRepoPref = "Vtcong.SheetImporter.KeyRepo";
        const string KeyTriedState = "Vtcong.SheetImporter.KeyTried";
        const string KeyFile = "credential.json";
        const int GitTimeout = 30000;
        static readonly Regex SecretInUrl = new(@"://[^/@]*(:|ghp_|github_pat_)[^/@]*@");

        // link repo chứa key, chỉ lưu trên máy này
        public static string KeyRepo
        {
            get => EditorPrefs.GetString(KeyRepoPref, string.Empty);
            set => EditorPrefs.SetString(KeyRepoPref, value ?? string.Empty);
        }

        // chưa có key, đã có link repo và chưa tự thử link này từ lúc mở Unity
        public static bool ShouldFetchKey => !HasKey && KeyRepo.Length > 0 && SessionState.GetString(KeyTriedState, string.Empty) != KeyRepo;

        // lý do link repo không dùng được, null khi hợp lệ
        public static string KeyRepoProblem(string repo)
        {
            if (string.IsNullOrWhiteSpace(repo)) return "Chưa có link repo key. Dán link vào ô Repo key trong tab Cài đặt.";
            if (SecretInUrl.IsMatch(repo)) return "Link repo có chứa mật khẩu hoặc token. Chỉ dán link thường, tool dùng đăng nhập git có sẵn của máy.";
            if (repo.StartsWith("-") || repo.EndsWith("\\") || repo.IndexOfAny(new[] { '"', '\n', '\r' }) >= 0) return "Link repo key không đúng dạng.";
            return null;
        }

        // lấy key từ repo về chỗ dùng chung của máy, chạy ngoài main thread; gọi từ main thread
        public static async Task FetchKey()
        {
            var repo = KeyRepo;
            SessionState.SetString(KeyTriedState, repo);
            await Task.Run(() => FetchKey(repo, SharedPath, GitTimeout));
            Tokens.Clear();
        }

        // clone vào thư mục tạm, kiểm tra key rồi mới chép vào target, luôn xoá thư mục tạm
        static void FetchKey(string repo, string target, int timeout)
        {
            var problem = KeyRepoProblem(repo);
            if (problem != null) throw new Exception(problem);
            var folder = Path.Combine(Path.GetTempPath(), "VTCSheetImporterKey_" + Guid.NewGuid().ToString("N"));
            try
            {
                Clone(repo, folder, timeout);
                var file = Path.Combine(folder, KeyFile);
                if (!File.Exists(file)) throw new Exception($"Repo key không có file {KeyFile} ở thư mục gốc.");
                if (!IsKey(file)) throw new Exception($"File {KeyFile} trong repo không phải key service account (thiếu client_email hoặc private_key).");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target, true);
            }
            finally { DeleteFolder(folder); }
        }

        // chạy git clone, quá giờ thì tắt cả tiến trình con
        static void Clone(string repo, string folder, int timeout)
        {
            var info = new ProcessStartInfo("git", $"clone --quiet --depth 1 -- \"{repo}\" \"{folder}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetTempPath()
            };
            info.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            // không để cửa sổ đăng nhập của Git Credential Manager hiện lên, chỉ dùng đăng nhập đã lưu
            info.EnvironmentVariables["GCM_INTERACTIVE"] = "never";
            info.EnvironmentVariables["LC_ALL"] = "C";

            using var process = new Process { StartInfo = info };
            try { process.Start(); }
            catch (Win32Exception) { throw new Exception("Máy chưa cài git hoặc git chưa có trong PATH. Cài tại https://git-scm.com rồi mở lại Unity Hub và Unity."); }
            process.StandardInput.Close();
            var output = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(timeout))
            {
                KillTree(process);
                throw new Exception($"Lấy key quá {timeout / 1000} giây nên đã dừng. Kiểm tra mạng, hoặc đăng nhập git trên máy này rồi thử lại.");
            }
            if (process.ExitCode != 0) throw new Exception(GitError(output.Wait(2000) ? output.Result : string.Empty));
        }

        // đổi lỗi của git thành câu dễ hiểu
        static string GitError(string error)
        {
            if (Contains(error, "not found", "Authentication failed", "could not read Username", "could not read Password", "Permission denied", "error: 403", "error: 401", "access denied", "prompts disabled"))
                return "Không có quyền vào repo key, hoặc link sai. Nhờ chủ repo thêm tài khoản của bạn, và kiểm tra máy này đã đăng nhập git đúng tài khoản.";
            if (Contains(error, "Could not resolve host", "Failed to connect", "Connection timed out", "unable to access")) return "Không kết nối được tới repo key, kiểm tra mạng.";
            if (Contains(error, "does not exist", "does not appear to be a git repository")) return "Link repo key không đúng, không thấy repo git ở đó.";
            return "git clone lỗi: " + error.Trim();
        }

        // chuỗi có chứa một trong các cụm, không phân biệt hoa thường
        static bool Contains(string text, params string[] parts) => Array.Exists(parts, p => text.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0);

        // tắt git và các tiến trình con đang giữ kết nối
        static void KillTree(Process process)
        {
            try
            {
                if (Path.DirectorySeparatorChar == '\\')
                {
                    using var kill = Process.Start(new ProcessStartInfo("taskkill", $"/PID {process.Id} /T /F") { UseShellExecute = false, CreateNoWindow = true });
                    kill.WaitForExit(5000);
                }
                if (!process.HasExited) process.Kill();
                process.WaitForExit(2000);
            }
            catch (Exception) { }
        }

        // file là JSON có đủ client_email và private_key, không đưa nội dung vào lỗi
        static bool IsKey(string file)
        {
            try
            {
                return MiniJson.Parse(File.ReadAllText(file)) is Dictionary<string, object> json
                       && json.TryGetValue("client_email", out var e) && e is string { Length: > 0 }
                       && json.TryGetValue("private_key", out var k) && k is string { Length: > 0 };
            }
            catch (Exception) { return false; }
        }

        // xoá thư mục tạm kể cả file chỉ đọc của git, không xoá được thì báo vì trong đó có key
        static void DeleteFolder(string folder)
        {
            for (int i = 0; i < 5 && Directory.Exists(folder); i++)
            {
                try
                {
                    foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
                    Directory.Delete(folder, true);
                }
                catch (Exception) { Task.Delay(300).Wait(); }
            }
            if (Directory.Exists(folder)) Debug.LogWarning($"[Sheet Importer] Không xoá được thư mục tạm có chứa key, hãy tự xoá: {folder}");
        }
    }
}
