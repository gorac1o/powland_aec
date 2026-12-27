using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace InvertorMonitor
{
    internal sealed class AppSettings
    {
        public string Email = "";
        public string Password = "";
        public string PlantId = "";
        public int PollSeconds = 3;
        public bool Notifications = true;
        public bool StartWithWindows = true;
        public bool StartMinimized = false;
        public bool RememberPassword = true;
        public bool ShowServiceTabs = false;
        public string ServerUrl = "";
        public string ServerToken = "";
        public bool HasWindowState = false;
        public int WindowX = 0;
        public int WindowY = 0;
        public bool Compact = false;
        public int CompactWidth = 368;
        public int CompactHeight = 46;
        public string Language = "en";
        public bool LanguageChosen = false;
    }

    internal static class SettingsStore
    {
        public static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "InvertorMonitor");

        public static readonly string FilePath = Path.Combine(Dir, "settings.json");
        public static readonly string LogPath = Path.Combine(Dir, "events.log");
        public static readonly string LastSnapshotPath = Path.Combine(Dir, "last-snapshot.json");

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath))
                    return s;
                Dictionary<string, object> dict = JsonUtil.ParseObject(File.ReadAllText(FilePath, Encoding.UTF8));
                if (dict == null)
                    return s;
                s.Email = JsonUtil.GetString(dict, "email") ?? "";
                s.PlantId = JsonUtil.GetString(dict, "plantId") ?? "";
                s.PollSeconds = 3;
                s.Notifications = GetBool(dict, "notifications", true);
                s.StartWithWindows = GetBool(dict, "startWithWindows", true);
                s.StartMinimized = GetBool(dict, "startMinimized", false);
                s.RememberPassword = GetBool(dict, "rememberPassword", true);
                s.ShowServiceTabs = GetBool(dict, "showServiceTabs", false);
                s.ServerUrl = JsonUtil.GetString(dict, "serverUrl") ?? "";
                s.ServerToken = JsonUtil.GetString(dict, "serverToken") ?? "";
                s.HasWindowState = GetBool(dict, "hasWindowState", false);
                s.WindowX = JsonUtil.GetInt(dict, "windowX", 0);
                s.WindowY = JsonUtil.GetInt(dict, "windowY", 0);
                s.Compact = GetBool(dict, "compact", false);
                s.CompactWidth = JsonUtil.GetInt(dict, "compactWidth", 368);
                s.CompactHeight = JsonUtil.GetInt(dict, "compactHeight", 46);
                s.Language = JsonUtil.GetString(dict, "language") ?? "en";
                s.LanguageChosen = GetBool(dict, "languageChosen", false);
                string protectedPassword = JsonUtil.GetString(dict, "passwordProtected");
                if (!string.IsNullOrEmpty(protectedPassword))
                    s.Password = Unprotect(protectedPassword);
            }
            catch
            {
            }
            return s;
        }

        public static void Save(AppSettings s)
        {
            Directory.CreateDirectory(Dir);
            Dictionary<string, object> dict = new Dictionary<string, object>();
            dict["email"] = s.Email ?? "";
            dict["plantId"] = s.PlantId ?? "";
            dict["pollSeconds"] = s.PollSeconds;
            dict["notifications"] = s.Notifications;
            dict["startWithWindows"] = s.StartWithWindows;
            dict["startMinimized"] = s.StartMinimized;
            dict["rememberPassword"] = s.RememberPassword;
            dict["showServiceTabs"] = s.ShowServiceTabs;
            dict["serverUrl"] = s.ServerUrl ?? "";
            dict["serverToken"] = s.ServerToken ?? "";
            dict["hasWindowState"] = s.HasWindowState;
            dict["windowX"] = s.WindowX;
            dict["windowY"] = s.WindowY;
            dict["compact"] = s.Compact;
            dict["compactWidth"] = s.CompactWidth;
            dict["compactHeight"] = s.CompactHeight;
            dict["language"] = string.IsNullOrEmpty(s.Language) ? "en" : s.Language;
            dict["languageChosen"] = s.LanguageChosen;
            dict["passwordProtected"] = s.RememberPassword ? Protect(s.Password ?? "") : "";
            File.WriteAllText(FilePath, JsonUtil.Serialize(dict), Encoding.UTF8);
            ApplyAutostart(s.StartWithWindows);
        }

        public static bool IsFirstRun()
        {
            return !File.Exists(FilePath);
        }

        public static void RefreshAutostart(bool enabled)
        {
            ApplyAutostart(enabled);
        }

        public static void AppendLog(string line)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + line + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
            }
        }

        public static void SaveSnapshot(string json)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(LastSnapshotPath, json ?? "", Encoding.UTF8);
            }
            catch
            {
            }
        }

        private static void ApplyAutostart(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null)
                        return;
                    if (enabled)
                        key.SetValue("InvertorMonitor", "\"" + System.Windows.Forms.Application.ExecutablePath + "\"");
                    else if (key.GetValue("InvertorMonitor") != null)
                        key.DeleteValue("InvertorMonitor", false);
                }
                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", true))
                {
                    if (approved != null && !enabled && approved.GetValue("InvertorMonitor") != null)
                        approved.DeleteValue("InvertorMonitor", false);
                }
                string startupLink = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                    "InvertorMonitor.lnk");
                if (!enabled && File.Exists(startupLink))
                    File.Delete(startupLink);
                string startupLinkRu = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                    "Инвертор.lnk");
                if (!enabled && File.Exists(startupLinkRu))
                    File.Delete(startupLinkRu);
            }
            catch
            {
            }
        }

        private static bool GetBool(Dictionary<string, object> dict, string key, bool fallback)
        {
            object value = JsonUtil.Get(dict, key);
            if (value == null)
                return fallback;
            if (value is bool)
                return (bool)value;
            string s = Convert.ToString(value);
            if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase) || s == "1")
                return true;
            if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase) || s == "0")
                return false;
            return fallback;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static string Protect(string plain)
        {
            if (string.IsNullOrEmpty(plain))
                return "";
            byte[] data = Encoding.UTF8.GetBytes(plain);
            byte[] protectedBytes = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(protectedBytes);
        }

        private static string Unprotect(string packed)
        {
            try
            {
                byte[] protectedBytes = Convert.FromBase64String(packed);
                byte[] data = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(data);
            }
            catch
            {
                return "";
            }
        }
    }
}
