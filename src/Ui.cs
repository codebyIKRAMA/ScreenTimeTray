using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ScreenTimeTray
{
    // Colours (grays and white only), fonts and drawing shared by the windows and the icon.
    static class Ui
    {
        public static readonly bool Dark = IsDark();
        public static readonly Color Back = Gray(32, 250);
        public static readonly Color Fore = Gray(242, 28);
        public static readonly Color Dim = Gray(160, 105);
        public static readonly Color Track = Gray(56, 228);
        public static readonly Color Hover = Gray(45, 238);
        public static readonly Color Accent = Gray(212, 74);
        public static readonly Color OnAccent = Gray(24, 255);
        public static readonly Color Edge = Gray(68, 208);

        public static readonly Font Title = new Font("Segoe UI Semibold", 12f);
        public static readonly Font Normal = new Font("Segoe UI", 9.5f);
        public static readonly Font Bold = new Font("Segoe UI Semibold", 9.5f);
        public static readonly Font Small = new Font("Segoe UI", 8.5f);

        public static readonly float Scale = ScreenScale();

        public static int S(int value)
        {
            return (int)Math.Round(value * Scale);
        }

        private static Color Gray(int dark, int light)
        {
            int v = Dark ? dark : light;
            return Color.FromArgb(v, v, v);
        }

        private static bool IsDark()
        {
            object value = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 1);
            return value is int && (int)value == 0;
        }

        private static float ScreenScale()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        // Windows 11 rounds the window and draws a matching thin border; older Windows ignores this.
        public static void RoundCorners(IntPtr window, Color border)
        {
            int round = 2;
            DwmSetWindowAttribute(window, 33 /* corner preference */, ref round, 4);
            int color = border.R | (border.G << 8) | (border.B << 16);
            DwmSetWindowAttribute(window, 34 /* border colour */, ref color, 4);
        }

        public static void Label(Graphics g, string text, Font font, Color color, Rectangle box, StringAlignment align)
        {
            // GDI+ text, so that it also renders correctly into a bitmap.
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.FormatFlags |= StringFormatFlags.NoWrap;
                format.Trimming = StringTrimming.EllipsisCharacter;
                format.LineAlignment = StringAlignment.Center;
                format.Alignment = align;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                g.DrawString(text, font, brush, box, format);
            }
        }

        public static void Fill(Graphics g, Color color, RectangleF r, float radius)
        {
            float d = Math.Max(0.1f, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            using (GraphicsPath path = new GraphicsPath())
            using (SolidBrush brush = new SolidBrush(color))
            {
                path.AddArc(r.Left, r.Top, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }

        // A monitor with a clock on its screen, laid out on a 64 x 64 grid.
        public static Bitmap Logo(int size)
        {
            Color frame = Dark ? Color.FromArgb(176, 176, 176) : Color.FromArgb(70, 70, 70);
            Color ink = Color.FromArgb(70, 70, 70);
            Bitmap image = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(image))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(size / 64f, size / 64f);

                Fill(g, frame, new RectangleF(0, 2, 64, 50), 8);
                Fill(g, Color.White, new RectangleF(5, 7, 54, 36), 3);
                Fill(g, Color.White, new RectangleF(30, 45.5f, 4, 4), 2);
                using (SolidBrush brush = new SolidBrush(frame))
                    g.FillRectangle(brush, 24, 51, 16, 8);
                Fill(g, frame, new RectangleF(14, 57, 36, 5), 2.5f);

                using (Pen pen = new Pen(ink, 4.5f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawEllipse(pen, 18, 11, 28, 28);
                    g.DrawLines(pen, new PointF[] { new PointF(32, 18), new PointF(32, 25.5f), new PointF(38, 31) });
                }
            }
            return image;
        }
    }

    // White and gray instead of the standard blue menu highlight.
    class GrayMenu : ProfessionalColorTable
    {
        private static readonly Color Paper = Color.FromArgb(250, 250, 250);
        private static readonly Color Selected = Color.FromArgb(232, 232, 232);
        private static readonly Color Line = Color.FromArgb(208, 208, 208);

        public override Color ToolStripDropDownBackground { get { return Paper; } }
        public override Color ImageMarginGradientBegin { get { return Paper; } }
        public override Color ImageMarginGradientMiddle { get { return Paper; } }
        public override Color ImageMarginGradientEnd { get { return Paper; } }
        public override Color MenuItemSelected { get { return Selected; } }
        public override Color MenuItemBorder { get { return Selected; } }
        public override Color MenuBorder { get { return Line; } }
        public override Color SeparatorDark { get { return Line; } }
        public override Color SeparatorLight { get { return Paper; } }
        public override Color CheckBackground { get { return Selected; } }
        public override Color CheckSelectedBackground { get { return Line; } }
        public override Color CheckPressedBackground { get { return Line; } }
        public override Color ButtonSelectedBorder { get { return Line; } }
    }
}
