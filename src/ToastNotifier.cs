using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace InvertorMonitor
{
    internal static class ToastNotifier
    {
        public const string AppId = "Mad.InvertorMonitor";

        public static void Init()
        {
            try
            {
                SetCurrentProcessExplicitAppUserModelID(AppId);
                EnsureShortcut();
                DebugLog.Write("TOAST init ok");
            }
            catch (Exception ex)
            {
                DebugLog.Write("TOAST init error " + ex.Message);
            }
        }

        public static bool Show(string title, string text)
        {
            try
            {
                XmlDocument doc = new XmlDocument();
                string xml =
                    "<toast duration='long' scenario='reminder'>" +
                    "<visual><binding template='ToastGeneric'>" +
                    "<text>" + Escape(title) + "</text>" +
                    "<text>" + Escape(text) + "</text>" +
                    "</binding></visual>" +
                    "<audio src='ms-winsoundevent:Notification.Default'/>" +
                    "</toast>";
                doc.LoadXml(xml);
                ToastNotification toast = new ToastNotification(doc);
                toast.ExpirationTime = DateTimeOffset.Now.AddMinutes(10);
                ToastNotificationManager.CreateToastNotifier(AppId).Show(toast);
                DebugLog.Write("TOAST shown title=" + title + " text=" + text);
                return true;
            }
            catch (Exception ex)
            {
                DebugLog.Write("TOAST error " + ex.Message);
                return false;
            }
        }

        private static void EnsureShortcut()
        {
            string programs = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                "Programs");
            Directory.CreateDirectory(programs);
            string linkPath = Path.Combine(programs, "Invertor Monitor.lnk");
            string exe = System.Windows.Forms.Application.ExecutablePath;

            IShellLinkW link = (IShellLinkW)new CShellLink();
            link.SetPath(exe);
            link.SetWorkingDirectory(Path.GetDirectoryName(exe));
            link.SetDescription("Invertor Monitor");

            IPropertyStore store = (IPropertyStore)link;
            PROPERTYKEY key = new PROPERTYKEY();
            key.fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
            key.pid = 5;
            PROPVARIANT value = PROPVARIANT.FromString(AppId);
            store.SetValue(ref key, ref value);
            store.Commit();
            value.Clear();

            IPersistFile file = (IPersistFile)link;
            file.Save(linkPath, true);
        }

        private static string Escape(string value)
        {
            if (value == null)
                return "";
            return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SetCurrentProcessExplicitAppUserModelID(string appID);

        [ComImport]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class CShellLink
        {
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, int fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
            void Resolve(IntPtr hwnd, int fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("0000010b-0000-0000-C000-000000000046")]
        private interface IPersistFile
        {
            void GetClassID(out Guid pClassID);
            [PreserveSig] int IsDirty();
            void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
            void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
            void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
            void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        private interface IPropertyStore
        {
            void GetCount(out uint cProps);
            void GetAt(uint iProp, out PROPERTYKEY pkey);
            void GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
            void SetValue(ref PROPERTYKEY key, ref PROPVARIANT pv);
            void Commit();
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct PROPVARIANT
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public IntPtr pointerValue;

            public static PROPVARIANT FromString(string value)
            {
                PROPVARIANT pv = new PROPVARIANT();
                pv.vt = 31;
                pv.pointerValue = Marshal.StringToCoTaskMemUni(value);
                return pv;
            }

            public void Clear()
            {
                PropVariantClear(ref this);
            }
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);
    }
}
