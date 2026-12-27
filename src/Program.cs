using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace InvertorMonitor
{
    internal static class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int command);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [STAThread]
        private static void Main()
        {
            bool created;
            using (Mutex mutex = new Mutex(true, "InvertorMonitor.SingleInstance", out created))
            {
                if (!created)
                {
                    IntPtr existing = FindWindow(null, "Инвертор Powland");
                    if (existing != IntPtr.Zero)
                    {
                        ShowWindow(existing, 9);
                        SetForegroundWindow(existing);
                    }
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                ToastNotifier.Init();
                Application.Run(new MainForm());
            }
        }
    }
}
