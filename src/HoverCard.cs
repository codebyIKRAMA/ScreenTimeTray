using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ScreenTimeTray
{
    // Details shown while the mouse rests on the tray icon. Never takes focus.
    class HoverCard : Form
    {
        private const int Wide = 260, Pad = 14, Row = 22;

        private readonly Store store;
        private readonly object gate;
        private readonly Timer watch = new Timer();
        private Point rest;          // where the mouse last moved over the icon
        private DateTime entered;
        private DateTime drawn;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out RECT rect);

        public HoverCard(Store store, object gate)
        {
            this.store = store;
            this.gate = gate;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Ui.Back;
            AutoScaleMode = AutoScaleMode.None;
            watch.Interval = 100;
            watch.Tick += delegate { Watch(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x80 | 0x08000000; // not in Alt+Tab, never activated
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Ui.RoundCorners(Handle, Ui.Edge);
        }

        // Call on every mouse move over the tray icon.
        public void MouseOverIcon()
        {
            rest = Cursor.Position;
            if (watch.Enabled) return;
            entered = DateTime.UtcNow;
            watch.Start();
        }

        public void Cancel()
        {
            watch.Stop();
            Hide();
        }

        // The tray gives no "mouse left" event, so leaving is judged by distance.
        private void Watch()
        {
            Point now = Cursor.Position;
            if (Math.Abs(now.X - rest.X) > Ui.S(14) || Math.Abs(now.Y - rest.Y) > Ui.S(14))
            {
                Cancel();
                return;
            }
            if (!Visible)
            {
                if ((DateTime.UtcNow - entered).TotalMilliseconds < 300) return;
                Place();
                Show();
            }
            else if ((DateTime.UtcNow - drawn).TotalSeconds >= 1) Place();
        }

        // Beside the ^ flyout so it does not cover the icons; above the taskbar otherwise.
        private void Place()
        {
            drawn = DateTime.UtcNow;
            Size size;
            using (Bitmap image = Render()) size = image.Size;

            Screen screen = Screen.FromPoint(rest);
            Rectangle area = screen.WorkingArea;
            int gap = Ui.S(8), x = rest.X - size.Width / 2, bottom = area.Bottom - gap;

            RECT host;
            IntPtr window = GetAncestor(WindowFromPoint(rest), 2 /* root */);
            if (window != IntPtr.Zero && GetWindowRect(window, out host)
                && host.Right - host.Left < screen.Bounds.Width / 2 && host.Bottom - host.Top < screen.Bounds.Height / 2)
            {
                x = host.Left - size.Width - gap;
                if (x < area.Left) x = host.Right + gap;
                bottom = Math.Min(host.Bottom, bottom);
            }
            x = Math.Max(area.Left + gap, Math.Min(x, area.Right - size.Width - gap));
            Bounds = new Rectangle(x, bottom - size.Height, size.Width, size.Height);
            Invalidate();
        }

        public Bitmap Render()
        {
            int height;
            using (Bitmap measure = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(measure))
                height = Draw(g);
            Bitmap image = new Bitmap(Ui.S(Wide), height);
            using (Graphics g = Graphics.FromImage(image))
            {
                g.Clear(Ui.Back);
                Draw(g);
            }
            return image;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw(e.Graphics);
        }

        private int Draw(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DateTime today = DateTime.Today;
            List<Usage> apps;
            double day, week;
            lock (gate)
            {
                apps = store.Top(today, today, 5);
                day = store.Total(today, today);
                week = store.Total(Rules.WeekStart(today), today);
            }

            int left = Ui.S(Pad), width = Ui.S(Wide - 2 * Pad), half = (width - Ui.S(8)) / 2;
            Ui.Label(g, "Screen Time", Ui.Bold, Ui.Fore, new Rectangle(left, Ui.S(10), width, Ui.S(20)), StringAlignment.Near);

            Total(g, "Today", day, new Rectangle(left, Ui.S(36), half, Ui.S(48)));
            Total(g, "This week", week, new Rectangle(left + half + Ui.S(8), Ui.S(36), width - half - Ui.S(8), Ui.S(48)));

            int y = Ui.S(94);
            Ui.Label(g, "Top apps today", Ui.Small, Ui.Dim, new Rectangle(left, y, width, Ui.S(18)), StringAlignment.Near);
            y += Ui.S(22);
            if (apps.Count == 0)
            {
                Ui.Label(g, "Nothing recorded yet", Ui.Normal, Ui.Dim, new Rectangle(left, y, width, Ui.S(Row)), StringAlignment.Near);
                y += Ui.S(Row);
            }
            foreach (Usage app in apps)
            {
                Ui.Label(g, app.Name, Ui.Normal, Ui.Fore, new Rectangle(left, y, width - Ui.S(70), Ui.S(Row)), StringAlignment.Near);
                Ui.Label(g, Rules.Duration(app.Seconds), Ui.Normal, Ui.Dim, new Rectangle(left, y, width, Ui.S(Row)), StringAlignment.Far);
                y += Ui.S(Row);
            }
            Ui.Label(g, "Click for more", Ui.Small, Ui.Dim, new Rectangle(left, y + Ui.S(6), width, Ui.S(18)), StringAlignment.Near);
            return y + Ui.S(32);
        }

        private static void Total(Graphics g, string name, double seconds, Rectangle box)
        {
            Ui.Fill(g, Ui.Track, box, Ui.S(8));
            int inner = box.Width - Ui.S(20);
            Ui.Label(g, name, Ui.Small, Ui.Dim, new Rectangle(box.X + Ui.S(10), box.Y + Ui.S(5), inner, Ui.S(16)), StringAlignment.Near);
            Ui.Label(g, Rules.Duration(seconds), Ui.Title, Ui.Fore, new Rectangle(box.X + Ui.S(10), box.Y + Ui.S(21), inner, Ui.S(24)), StringAlignment.Near);
        }
    }
}
