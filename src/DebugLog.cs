using System;
using System.IO;
using System.Text;

namespace InvertorMonitor
{
    internal static class DebugLog
    {
        public static readonly bool Enabled = true;
        public static readonly string FilePath = Path.Combine(SettingsStore.Dir, "debug.log");
        private static readonly object Sync = new object();

        public static void Write(string message)
        {
            if (!Enabled)
                return;
            try
            {
                Directory.CreateDirectory(SettingsStore.Dir);
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + (message ?? "") + Environment.NewLine;
                lock (Sync)
                {
                    File.AppendAllText(FilePath, line, Encoding.UTF8);
                    TrimIfNeeded();
                }
            }
            catch
            {
            }
        }

        public static string ReadTail(int maxChars)
        {
            try
            {
                if (!File.Exists(FilePath))
                    return "";
                string text;
                lock (Sync)
                    text = File.ReadAllText(FilePath, Encoding.UTF8);
                if (text.Length <= maxChars)
                    return text;
                return text.Substring(text.Length - maxChars);
            }
            catch
            {
                return "";
            }
        }

        private static void TrimIfNeeded()
        {
            try
            {
                FileInfo info = new FileInfo(FilePath);
                if (!info.Exists || info.Length < 2 * 1024 * 1024)
                    return;
                string text = File.ReadAllText(FilePath, Encoding.UTF8);
                if (text.Length > 400000)
                    File.WriteAllText(FilePath, text.Substring(text.Length - 400000), Encoding.UTF8);
            }
            catch
            {
            }
        }
    }
}
