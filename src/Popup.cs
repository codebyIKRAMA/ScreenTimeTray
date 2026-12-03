using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ScreenTimeTray
{
    // The small window opened from the tray icon.
    class Popup : Form
    {
        private const int Wide = 360, Margin_ = 18, RowHeight = 46, SiteHeight = 24;

        private readonly Store store;
        private readonly object gate;
        private readonly Timer refresh = new Timer();
        private bool week;
        private bool lastWeek;
        private int day = -1; // chosen day of the shown week, 0 = Sunday, -1 = whole week
        private Rectangle previousArrow, nextArrow;
        private readonly Rectangle[] dayColumns = new Rectangle[7];
        private string open; // app whose sites are shown
        private readonly List<KeyValuePair<Rectangle, string>> appRows = new List<KeyValuePair<Rectangle, string>>();
        private Rectangle todayTab, weekTab;
        private Point anchor;
        public DateTime HiddenAt = DateTime.MinValue;

        public Popup(Store store, object gate)
        {
            this.store = store;
            this.gate = gate;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = Ui.Back;
            AutoScaleMode = AutoScaleMode.None;

            refresh.Interval = 1000;
            refresh.Tick += delegate { Arrange(); };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x80;          // keep out of Alt+Tab
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Ui.RoundCorners(Handle, Ui.Edge);
        }

        public void ShowNearTray()
        {
            week = false;
            lastWeek = false;
            day = -1;
            open = null;
            anchor = Cursor.Position;
            Arrange();
            Show();
            Native.SetForegroundWindow(Handle);
            Activate();
            refresh.Start();
        }

        private void Dismiss()
        {
            if (!Visible) return;
            refresh.Stop();
            HiddenAt = DateTime.UtcNow;
            Hide();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Dismiss();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Dismiss();
        }

        // Sizes to the content and stays in the corner next to the taskbar.
        private void Arrange()
        {
            int height;
            using (Bitmap measure = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(measure))
                height = Draw(g, Point.Empty);
            Rectangle area = Screen.FromPoint(anchor).WorkingArea;
            Size size = new Size(Ui.S(Wide), height);
            int x = Math.Max(area.Left, Math.Min(anchor.X - size.Width / 2, area.Right - size.Width - Ui.S(8)));
            Bounds = new Rectangle(x, area.Bottom - size.Height - Ui.S(8), size.Width, size.Height);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw(e.Graphics, PointToClient(Cursor.Position));
        }

        public Bitmap Render(bool showWeek, string expanded, bool previous, int chosenDay)
        {
            week = showWeek;
            lastWeek = previous;
            day = chosenDay;
            open = expanded;
            int height;
            using (Bitmap measure = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(measure))
                height = Draw(g, Point.Empty);
            Bitmap image = new Bitmap(Ui.S(Wide), height);
            using (Graphics g = Graphics.FromImage(image))
            {
                g.Clear(Ui.Back);
                Draw(g, new Point(-1, -1));
            }
            return image;
        }

        // Paints everything and returns the height used.
        private int Draw(Graphics g, Point mouse)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DateTime today = DateTime.Today;
            DateTime start = Rules.WeekStart(today).AddDays(lastWeek ? -7 : 0);
            DateTime from = today, to = today;
            if (week)
            {
                from = day < 0 ? start : start.AddDays(day);
                to = day < 0 ? start.AddDays(6) : from;
            }
            double[] days;
            List<Usage> apps;
            double total;
            Dictionary<string, List<Usage>> sites = new Dictionary<string, List<Usage>>();
            lock (gate)
            {
                apps = store.Top(from, to, 5);
                total = store.Total(from, to);
                days = store.DayTotals(start);
                foreach (Usage app in apps) sites[app.Name] = store.TopSites(app.Name, from, to, 5);
            }

            int left = Ui.S(Margin_), right = Ui.S(Wide - Margin_), width = right - left;
            Ui.Label(g, "Screen Time", Ui.Title, Ui.Fore, new Rectangle(left, Ui.S(14), width, Ui.S(26)), StringAlignment.Near);

            todayTab = new Rectangle(left, Ui.S(48), width / 2, Ui.S(30));
            weekTab = new Rectangle(left + width / 2, Ui.S(48), width - width / 2, Ui.S(30));
            Ui.Fill(g, Ui.Track, new Rectangle(left, Ui.S(48), width, Ui.S(30)), Ui.S(9));
            Ui.Fill(g, Ui.Accent, Rectangle.Inflate(week ? weekTab : todayTab, -Ui.S(2), -Ui.S(2)), Ui.S(7));
            Ui.Label(g, "Today", Ui.Bold, week ? Ui.Fore : Ui.OnAccent, todayTab, StringAlignment.Center);
            Ui.Label(g, "This week", Ui.Bold, week ? Ui.OnAccent : Ui.Fore, weekTab, StringAlignment.Center);

            int y = Ui.S(88);
            previousArrow = nextArrow = Rectangle.Empty;
            Array.Clear(dayColumns, 0, 7);
            if (week) y = DrawWeek(g, mouse, start, days, left, width, y);

            string period = !week ? "Since 12:00 AM"
                : day >= 0 ? from.ToString("dddd, d MMM")
                : lastWeek ? "Whole week" : "Since Sunday";
            Ui.Label(g, period, Ui.Small, Ui.Dim, new Rectangle(left, y, width, Ui.S(20)), StringAlignment.Near);
            Ui.Label(g, "Total " + Rules.Duration(total), Ui.Bold, Ui.Fore, new Rectangle(left, y, width, Ui.S(20)), StringAlignment.Far);
            y += Ui.S(28);

            appRows.Clear();
            if (apps.Count == 0)
            {
                string nothing = week && (lastWeek || day >= 0) ? "No screen time recorded." : "Nothing recorded yet. Use your PC for a minute.";
                Ui.Label(g, nothing, Ui.Normal, Ui.Dim,
                    new Rectangle(left, y, width, Ui.S(30)), StringAlignment.Near);
                y += Ui.S(30);
            }

            foreach (Usage app in apps)
            {
                List<Usage> own = sites[app.Name];
                Rectangle row = new Rectangle(left - Ui.S(8), y, width + Ui.S(16), Ui.S(RowHeight));
                if (own.Count > 0)
                {
                    appRows.Add(new KeyValuePair<Rectangle, string>(row, app.Name));
                    if (row.Contains(mouse)) Ui.Fill(g, Ui.Hover, row, Ui.S(8));
                }

                string label = own.Count == 0 ? app.Name : app.Name + (open == app.Name ? "  ▾" : "  ▸");
                Ui.Label(g, label, Ui.Normal, Ui.Fore, new Rectangle(left, y + Ui.S(5), width - Ui.S(80), Ui.S(20)), StringAlignment.Near);
                Ui.Label(g, Rules.Duration(app.Seconds), Ui.Normal, Ui.Fore, new Rectangle(left, y + Ui.S(5), width, Ui.S(20)), StringAlignment.Far);

                // Bars are relative to the longest, which fills the width.
                Ui.Fill(g, Ui.Track, new Rectangle(left, y + Ui.S(29), width, Ui.S(8)), Ui.S(4));
                int bar = Math.Max(Ui.S(6), (int)(width * app.Seconds / apps[0].Seconds));
                Ui.Fill(g, Ui.Accent, new Rectangle(left, y + Ui.S(29), bar, Ui.S(8)), Ui.S(4));
                y += Ui.S(RowHeight);

                if (open != app.Name) continue;
                foreach (Usage site in own)
                {
                    Ui.Label(g, site.Name, Ui.Small, Ui.Dim, new Rectangle(left + Ui.S(16), y, width - Ui.S(90), Ui.S(SiteHeight)), StringAlignment.Near);
                    Ui.Label(g, Rules.Duration(site.Seconds), Ui.Small, Ui.Dim, new Rectangle(left, y, width, Ui.S(SiteHeight)), StringAlignment.Far);
                    y += Ui.S(SiteHeight);
                }
            }

            return y + Ui.S(12);
        }

        // Week switcher and one column per day. Returns the y below them.
        private int DrawWeek(Graphics g, Point mouse, DateTime start, double[] days, int left, int width, int y)
        {
            previousArrow = new Rectangle(left, y, Ui.S(28), Ui.S(24));
            nextArrow = new Rectangle(left + width - Ui.S(28), y, Ui.S(28), Ui.S(24));
            Arrow(g, mouse, previousArrow, "‹", !lastWeek);
            Arrow(g, mouse, nextArrow, "›", lastWeek);
            string range = (lastWeek ? "Last week" : "This week") + "  ·  "
                + start.ToString("d MMM") + " – " + start.AddDays(6).ToString("d MMM");
            Ui.Label(g, range, Ui.Bold, Ui.Fore, new Rectangle(left, y, width, Ui.S(24)), StringAlignment.Center);
            y += Ui.S(30);

            double longest = 0;
            foreach (double seconds in days) longest = Math.Max(longest, seconds);
            const int barArea = 56;
            for (int i = 0; i < 7; i++)
            {
                DateTime date = start.AddDays(i);
                int x = left + width * i / 7, w = left + width * (i + 1) / 7 - x;
                Rectangle column = new Rectangle(x, y, w, Ui.S(barArea + 38));
                bool future = date > DateTime.Today;
                if (!future)
                {
                    dayColumns[i] = column;
                    if (day == i || column.Contains(mouse)) Ui.Fill(g, Ui.Hover, column, Ui.S(8));
                }

                bool chosen = day == i, isToday = date == DateTime.Today;
                string time = days[i] > 0 ? Rules.Duration(days[i]) : "–";
                Ui.Label(g, time, Ui.Small, chosen ? Ui.Fore : Ui.Dim, new Rectangle(x, y + Ui.S(2), w, Ui.S(16)), StringAlignment.Center);

                int barWidth = Ui.S(18), barX = x + (w - barWidth) / 2, floor = y + Ui.S(20 + barArea);
                Ui.Fill(g, Ui.Track, new Rectangle(barX, y + Ui.S(20), barWidth, Ui.S(barArea)), Ui.S(5));
                if (days[i] > 0)
                {
                    int tall = Math.Max(Ui.S(4), (int)(Ui.S(barArea) * days[i] / longest));
                    Color shade = day < 0 || chosen ? Ui.Accent : Ui.Dim;
                    Ui.Fill(g, shade, new Rectangle(barX, floor - tall, barWidth, tall), Ui.S(5));
                }
                Ui.Label(g, date.ToString("ddd"), isToday || chosen ? Ui.Bold : Ui.Small, isToday || chosen ? Ui.Fore : Ui.Dim,
                    new Rectangle(x, floor + Ui.S(2), w, Ui.S(16)), StringAlignment.Center);
            }
            return y + Ui.S(barArea + 48);
        }

        private static void Arrow(Graphics g, Point mouse, Rectangle box, string symbol, bool enabled)
        {
            if (enabled && box.Contains(mouse)) Ui.Fill(g, Ui.Hover, box, Ui.S(6));
            Ui.Label(g, symbol, Ui.Title, enabled ? Ui.Fore : Ui.Track, box, StringAlignment.Center);
        }

        // Index of the day column under the point, or -1.
        private int DayAt(Point p)
        {
            for (int i = 0; i < 7; i++)
                if (dayColumns[i].Contains(p)) return i;
            return -1;
        }

        private bool Clickable(Point p)
        {
            if (DayAt(p) >= 0 || (!lastWeek && previousArrow.Contains(p)) || (lastWeek && nextArrow.Contains(p))) return true;
            if (todayTab.Contains(p) || weekTab.Contains(p)) return true;
            foreach (KeyValuePair<Rectangle, string> row in appRows)
                if (row.Key.Contains(p)) return true;
            return false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = Clickable(e.Location) ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            int clicked = DayAt(e.Location);
            if (todayTab.Contains(e.Location)) { week = false; lastWeek = false; day = -1; open = null; }
            else if (weekTab.Contains(e.Location)) { week = true; lastWeek = false; day = -1; open = null; }
            else if (!lastWeek && previousArrow.Contains(e.Location)) { lastWeek = true; day = -1; open = null; }
            else if (lastWeek && nextArrow.Contains(e.Location)) { lastWeek = false; day = -1; open = null; }
            else if (clicked >= 0) { day = day == clicked ? -1 : clicked; open = null; } // click again for the week
            else
                foreach (KeyValuePair<Rectangle, string> row in appRows)
                    if (row.Key.Contains(e.Location))
                    {
                        open = open == row.Value ? null : row.Value;
                        break;
                    }
            Arrange();
        }
    }
}
