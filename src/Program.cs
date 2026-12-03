using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ScreenTimeTray
{
    static class Program
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "ScreenTimeTray";

        [STAThread]
        static void Main(string[] args)
        {
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();

            if (args.Length == 2 && args[0] == "--preview")
            {
                Preview(args[1]);
                return;
            }

            bool first;
            using (Mutex single = new Mutex(true, @"Local\ScreenTimeTray", out first))
            {
                if (!first) return; // a second counter would double every number
                Run();
            }
        }

        private static void Run()
        {
            // First run: start with Windows. Later the menu choice is respected.
            bool firstRun = !Directory.Exists(Paths.Folder);
            Directory.CreateDirectory(Paths.Folder);
            if (firstRun) SetAutoStart(true);

            object gate = new object();
            Store store = new Store(Paths.Data);
            Popup popup = new Popup(store, gate);
            Tracker tracker = new Tracker(store, gate);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Write(e.Exception); };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new ToolStripProfessionalRenderer(new GrayMenu());
            menu.Opened += delegate { Ui.RoundCorners(menu.Handle, Color.FromArgb(208, 208, 208)); };
            NotifyIcon icon = new NotifyIcon();
            icon.Icon = MakeIcon();
            icon.Text = ""; // the hover card replaces the plain tooltip
            HoverCard card = new HoverCard(store, gate);
            icon.MouseMove += delegate { if (!popup.Visible && !menu.Visible) card.MouseOverIcon(); };
            icon.MouseDown += delegate { card.Cancel(); };

            menu.Items.Add("Open", null, delegate { popup.ShowNearTray(); });
            ToolStripMenuItem auto = new ToolStripMenuItem("Start with Windows");
            auto.Click += delegate { SetAutoStart(!AutoStart()); };
            menu.Items.Add(auto);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, delegate { Application.Exit(); });
            menu.Opening += delegate { auto.Checked = AutoStart(); };
            icon.ContextMenuStrip = menu;

            icon.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                // Clicking the icon while open closes it first; do not reopen at once.
                if ((DateTime.UtcNow - popup.HiddenAt).TotalMilliseconds > 300) popup.ShowNearTray();
            };

            SystemEvents.SessionEnding += delegate { tracker.Stop(); };
            tracker.Start();
            icon.Visible = true;
            Application.Run();

            icon.Visible = false;
            icon.Dispose();
            tracker.Stop();
        }

        private static bool AutoStart()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && key.GetValue(RunName) != null;
        }

        private static void SetAutoStart(bool on)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                else key.DeleteValue(RunName, false);
            }
        }

        // Drawn at run time, at the exact tray size, so there is no icon file to ship.
        private static Icon MakeIcon()
        {
            using (Bitmap image = Ui.Logo(SystemInformation.SmallIconSize.Width))
            {
                IntPtr handle = image.GetHicon();
                Icon icon = (Icon)Icon.FromHandle(handle).Clone();
                Native.DestroyIcon(handle);
                return icon;
            }
        }

        // Draws the popup with made-up numbers, for checking the look.
        private static void Preview(string file)
        {
            Store store = new Store(Path.Combine(Path.GetTempPath(), "stt-preview-unused.tsv"));
            DateTime today = DateTime.Today;
            store.Add(today, "Google Chrome", "youtube.com", 5400);
            store.Add(today, "Google Chrome", "github.com", 2700);
            store.Add(today, "Google Chrome", "mail.google.com", 1500);
            store.Add(today, "Visual Studio Code", "", 4500);
            store.Add(today, "WhatsApp", "", 2280);
            store.Add(today, "Windows Explorer", "", 1260);
            store.Add(today, "Spotify", "", 720);
            for (int back = 1; back <= 13; back++)
                store.Add(today.AddDays(-back), "Visual Studio Code", "", 3600 * (1 + back * 5 % 7));
            using (Popup popup = new Popup(store, new object()))
            using (Bitmap main = popup.Render(false, "Google Chrome", false, -1))
            using (Bitmap hover = popup.Render(true, null, false, -1))
            using (Bitmap previous = popup.Render(true, null, true, 3))
            using (Bitmap sheet = new Bitmap(main.Width + hover.Width + previous.Width + 40, Math.Max(main.Height, Math.Max(hover.Height, previous.Height)) + 20))
            {
                using (Graphics g = Graphics.FromImage(sheet))
                {
                    g.Clear(Color.FromArgb(18, 18, 18));
                    g.DrawImage(main, 10, 10, main.Width, main.Height);
                    g.DrawImage(hover, main.Width + 25, 10, hover.Width, hover.Height);
                    g.DrawImage(previous, main.Width + hover.Width + 30, 10, previous.Width, previous.Height);
                }
                sheet.Save(file, ImageFormat.Png);
            }
        }
    }
}
