using System;
using System.Windows.Forms;

namespace InvertorMonitor
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ToastNotifier.Init();
            Application.Run(new MainForm());
        }
    }
}
