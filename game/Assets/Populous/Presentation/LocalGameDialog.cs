using System;
using System.Runtime.InteropServices;

namespace PopulousRemake
{
    // Choose an installed data directory. Nothing at the selected path is run.
    internal static class LocalGameDialog
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        internal static bool Available => true;

        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        private struct Picker
        {
            internal uint size;
            internal IntPtr owner,instance;
            internal IntPtr filter;
            internal IntPtr custom;
            internal uint maxCustom,index;
            internal IntPtr path;
            internal int capacity;
            internal IntPtr name;
            internal int maxName;
            internal IntPtr start,title;
            internal uint flags;
            internal ushort fileStart,extension;
            internal IntPtr suffix,state,hook,template,reserved;
            internal uint padding,extraFlags;
        }

        [DllImport("comdlg32.dll",EntryPoint="GetOpenFileNameW",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern bool SelectFile(ref Picker settings);
        [DllImport("comdlg32.dll",ExactSpelling=true)]
        private static extern uint CommDlgExtendedError();
        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        internal static string Pick()
        {
            const uint noReadOnly=4, preserveDirectory=8, validFolder=0x800, validFile=0x1000,
                explorer=0x80000, noRecent=0x2000000;
            // Keep OPENFILENAME blittable. In particular the writable UTF-16
            // buffer must not be marshalled as a nested StringBuilder by Mono.
            var settings=new Picker
            {
                size=(uint)Marshal.SizeOf<Picker>(),
                owner=GetActiveWindow(),
                index=1,capacity=32768,
                flags=noReadOnly|preserveDirectory|validFolder|validFile|explorer|noRecent
            };
            try
            {
                settings.title=Marshal.StringToHGlobalUni("Populous Remake - Select pop3_x64.exe in your Enhanced Edition folder");
                settings.filter=Marshal.StringToHGlobalUni("Enhanced Edition (pop3_x64.exe)\0pop3_x64.exe\0\0");
                settings.path=Marshal.AllocHGlobal(settings.capacity*2);
                Marshal.WriteInt16(settings.path,0);
                if(SelectFile(ref settings))return Marshal.PtrToStringUni(settings.path);
                uint code=CommDlgExtendedError();
                if(code!=0)throw new InvalidOperationException($"Cannot open file chooser ({code:X}).");
                return null;
            }
            finally
            {
                Marshal.FreeHGlobal(settings.path);
                Marshal.FreeHGlobal(settings.filter);
                Marshal.FreeHGlobal(settings.title);
            }
        }
#else
        internal static bool Available => false;
        internal static string Pick() => null;
#endif
    }
}
