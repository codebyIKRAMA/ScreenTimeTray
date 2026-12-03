using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

namespace ScreenTimeTray
{
    // Once a second, adds the elapsed time to whatever app is in front.
    class Tracker
    {
        private readonly Store store;
        private readonly object gate;
        private readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly BrowserSite browser = new BrowserSite();
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly uint ownId = (uint)Process.GetCurrentProcess().Id;
        private Thread thread;
        private volatile bool locked;
        private double sinceSound = double.MaxValue;

        public Tracker(Store store, object gate)
        {
            this.store = store;
            this.gate = gate;
        }

        // Call from the UI thread: session events need its message loop.
        public void Start()
        {
            SystemEvents.SessionSwitch += OnSessionSwitch;
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.MTA); // recommended for UI Automation clients
            thread.Start();
        }

        public void Stop()
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            stop.Set();
            thread.Join(3000);
            Save();
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            switch (e.Reason)
            {
                case SessionSwitchReason.SessionLock:
                case SessionSwitchReason.ConsoleDisconnect:
                case SessionSwitchReason.RemoteDisconnect:
                    locked = true;
                    break;
                case SessionSwitchReason.SessionUnlock:
                case SessionSwitchReason.ConsoleConnect:
                case SessionSwitchReason.RemoteConnect:
                    locked = false;
                    break;
            }
        }

        private void Run()
        {
            Stopwatch clock = Stopwatch.StartNew();
            double previous = 0, sinceSave = 0;
            while (!stop.WaitOne(1000))
            {
                double now = clock.Elapsed.TotalSeconds;
                double elapsed = Rules.CapSample(now - previous);
                previous = now;
                try { Sample(elapsed); }
                catch (Exception e) { Log.Write(e); }

                sinceSave += elapsed;
                if (sinceSave >= 30)
                {
                    sinceSave = 0;
                    Save();
                }
            }
        }

        private void Save()
        {
            try
            {
                lock (gate)
                {
                    store.Prune(DateTime.Today);
                    store.Save();
                }
            }
            catch (IOException e) { Log.Write(e); }
            catch (UnauthorizedAccessException e) { Log.Write(e); }
        }

        private void Sample(double elapsed)
        {
            // A video can have quiet moments, so sound stays "on" for a few seconds.
            if (Native.SoundPlaying()) sinceSound = 0;
            else sinceSound += elapsed;
            if (!Rules.ShouldCount(Native.IdleSeconds(), sinceSound < 10, locked)) return;

            IntPtr window = Native.GetForegroundWindow();
            if (window == IntPtr.Zero) return;
            switch (Native.ClassName(window))
            {
                case "Progman": // desktop
                case "WorkerW":
                case "Shell_TrayWnd": // taskbar
                case "Shell_SecondaryTrayWnd":
                case "NotifyIconOverflowWindow":
                case "TopLevelWindowForOverflowXamlIsland":
                    return;
            }

            uint id;
            Native.GetWindowThreadProcessId(window, out id);
            if (id == ownId) return;
            string path = Native.ProcessPath(id);
            if (path == null) return;
            if (Is(path, "ApplicationFrameHost"))
            {
                uint hosted = Native.HostedProcessId(window, id);
                path = hosted == 0 ? null : Native.ProcessPath(hosted);
                if (path == null) return;
            }
            if (Is(path, "LockApp")) return;

            string site = "";
            if (Is(path, "chrome") || Is(path, "msedge")) site = browser.Get(window);

            string app = AppName(path);
            lock (gate) store.Add(DateTime.Today, app, site, elapsed);
        }

        private static bool Is(string path, string processName)
        {
            return string.Equals(Path.GetFileNameWithoutExtension(path), processName, StringComparison.OrdinalIgnoreCase);
        }

        private string AppName(string path)
        {
            string name;
            if (names.TryGetValue(path, out name)) return name;
            try { name = FileVersionInfo.GetVersionInfo(path).FileDescription; }
            catch (FileNotFoundException) { name = null; }
            if (name == null || name.Trim().Length == 0) name = Path.GetFileNameWithoutExtension(path);
            name = name.Trim();
            names[path] = name;
            return name;
        }
    }

    static class Log
    {
        private static int written;

        // A few lines at most per run, so a repeating fault cannot fill the disk.
        public static void Write(Exception e)
        {
            if (Interlocked.Increment(ref written) > 20) return;
            try
            {
                Directory.CreateDirectory(Paths.Folder);
                File.AppendAllText(Path.Combine(Paths.Folder, "errors.log"), DateTime.Now.ToString("s") + " " + e + "\r\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    static class Paths
    {
        public static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScreenTimeTray");
        public static readonly string Data = Path.Combine(Folder, "usage.tsv");
    }
}
