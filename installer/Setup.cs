using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Screen Time Setup")]
[assembly: AssemblyProduct("Screen Time")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ScreenTimeSetup
{
    // Per-user install and uninstall: no administrator rights needed.
    // The same program is kept beside the app as uninstall.exe.
    static class Setup
    {
        private const string Title = "Screen Time";
        private const string Id = "ScreenTimeTray";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Id;

        private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static readonly string Folder = Path.Combine(Local, @"Programs\" + Id);
        private static readonly string App = Path.Combine(Folder, Id + ".exe");
        private static readonly string Remover = Path.Combine(Folder, "uninstall.exe");
        private static readonly string History = Path.Combine(Local, Id);
        private static readonly string Shortcut = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs), Title + ".lnk");

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            bool remove = Array.IndexOf(args, "--uninstall") >= 0;
            bool quiet = Array.IndexOf(args, "--quiet") >= 0;
            try
            {
                if (remove) Uninstall(quiet);
                else Install(quiet);
                return 0;
            }
            catch (Exception e)
            {
                if (!quiet) Tell((remove ? "Uninstall" : "Install") + " did not finish.\n\n" + e.Message, MessageBoxIcon.Error);
                return 1;
            }
        }

        private static void Install(bool quiet)
        {
            if (!quiet && !Ask("Install Screen Time for your account?\n\n"
                + "It counts how long each app is in front, keeps that history on this PC only, "
                + "and starts when you sign in.", MessageBoxDefaultButton.Button1)) return;

            bool update = File.Exists(App);
            StopApp();
            Directory.CreateDirectory(Folder);
            using (Stream packed = Assembly.GetExecutingAssembly().GetManifestResourceStream(Id + ".exe"))
            using (FileStream file = File.Create(App))
                packed.CopyTo(file);
            File.Copy(Application.ExecutablePath, Remover, true);

            // An update keeps the "Start with Windows" choice already made.
            if (!update)
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                    key.SetValue(Id, "\"" + App + "\"");

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", Title);
                key.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
                key.SetValue("DisplayIcon", App);
                key.SetValue("InstallLocation", Folder);
                key.SetValue("UninstallString", "\"" + Remover + "\" --uninstall");
                key.SetValue("QuietUninstallString", "\"" + Remover + "\" --uninstall --quiet");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }

            CreateShortcut();
            Process.Start(App);
            if (!quiet) Tell("Screen Time is installed and running.\n\n"
                + "Look for its icon in the taskbar, under the ^ arrow.", MessageBoxIcon.Information);
        }

        private static void Uninstall(bool quiet)
        {
            if (!quiet && !Ask("Remove Screen Time from this PC?", MessageBoxDefaultButton.Button1)) return;
            // History is kept unless the person says otherwise.
            bool forget = !quiet && Directory.Exists(History)
                && Ask("Also delete your screen time history?", MessageBoxDefaultButton.Button2);

            StopApp();
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                if (key != null) key.DeleteValue(Id, false);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
            File.Delete(Shortcut);
            File.Delete(App);
            if (forget) Directory.Delete(History, true);
            if (!quiet) Tell("Screen Time has been removed.", MessageBoxIcon.Information);

            // A running program cannot delete itself, so a hidden command does it a moment later.
            // rmdir without /s only removes the folder if nothing else is in it.
            ProcessStartInfo clean = new ProcessStartInfo("cmd.exe",
                "/c ping 127.0.0.1 -n 3 >nul & del /q \"" + Remover + "\" & rmdir \"" + Folder + "\"");
            clean.WindowStyle = ProcessWindowStyle.Hidden;
            clean.CreateNoWindow = true;
            clean.UseShellExecute = false;
            clean.WorkingDirectory = Path.GetTempPath();
            Process.Start(clean);
        }

        // The history is saved every 30 seconds, so at most that much is lost.
        private static void StopApp()
        {
            foreach (Process running in Process.GetProcessesByName(Id))
            {
                running.Kill();
                running.WaitForExit(5000);
                running.Dispose();
            }
        }

        private static void CreateShortcut()
        {
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            object link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell,
                new object[] { Shortcut });
            link.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { App });
            link.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        }

        private static bool Ask(string question, MessageBoxDefaultButton preselected)
        {
            return MessageBox.Show(question, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, preselected)
                == DialogResult.Yes;
        }

        private static void Tell(string text, MessageBoxIcon kind)
        {
            MessageBox.Show(text, Title, MessageBoxButtons.OK, kind);
        }
    }
}
