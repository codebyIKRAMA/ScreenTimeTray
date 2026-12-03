using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ScreenTimeTray
{
    static class Native
    {
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int max);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);

        delegate bool EnumWindowsProc(IntPtr window, IntPtr param);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr param);

        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int size);

        public static string ClassName(IntPtr window)
        {
            StringBuilder name = new StringBuilder(256);
            GetClassName(window, name, name.Capacity);
            return name.ToString();
        }

        public static double IdleSeconds()
        {
            LASTINPUTINFO info = new LASTINPUTINFO();
            info.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (!GetLastInputInfo(ref info)) return 0;
            return unchecked((uint)Environment.TickCount - info.dwTime) / 1000.0;
        }

        // Works for elevated processes too. Returns null if the process is gone or protected.
        public static string ProcessPath(uint processId)
        {
            IntPtr process = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, processId);
            if (process == IntPtr.Zero) return null;
            try
            {
                StringBuilder path = new StringBuilder(1024);
                int size = path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref size) ? path.ToString() : null;
            }
            finally { CloseHandle(process); }
        }

        // Store apps are framed by ApplicationFrameHost; the real app owns a child window.
        public static uint HostedProcessId(IntPtr window, uint hostId)
        {
            uint found = 0;
            EnumChildWindows(window, delegate(IntPtr child, IntPtr param)
            {
                uint id;
                GetWindowThreadProcessId(child, out id);
                if (id == hostId) return true;
                found = id;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        // Peak level of the default speaker, 0 when silent.
        public static bool SoundPlaying()
        {
            object enumerator = null, device = null, meter = null;
            try
            {
                enumerator = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
                IMMDevice endpoint;
                if (((IMMDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(0 /* render */, 1 /* multimedia */, out endpoint) != 0) return false;
                device = endpoint;
                Guid iid = typeof(IAudioMeterInformation).GUID;
                if (endpoint.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out meter) != 0) return false;
                float peak;
                return ((IAudioMeterInformation)meter).GetPeakValue(out peak) == 0 && peak > 0.0001f;
            }
            catch (COMException) { return false; }
            catch (InvalidCastException) { return false; }
            finally
            {
                if (meter != null) Marshal.ReleaseComObject(meter);
                if (device != null) Marshal.ReleaseComObject(device);
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
            }
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioMeterInformation
        {
            [PreserveSig] int GetPeakValue(out float peak);
        }
    }
}
