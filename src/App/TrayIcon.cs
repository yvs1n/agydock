using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AgyDock
{
    // The icon in the notification area: the one place AgyDock is always reachable,
    // even when the notch is hidden.
    class TrayIcon : IDisposable
    {
        public event Action OpenSettings, AskAgy, RepairHooks, Quit;

        readonly NotifyIcon icon;
        Icon image;
        string mascotStyle;

        public TrayIcon(string style = Mascot.AntigravityStyle)
        {
            mascotStyle = Mascot.NormalizeStyle(style);
            image = DrawMascot(mascotStyle);
            var menu = new ContextMenuStrip();
            menu.Items.Add("Settings…", null, (s, e) => Raise(OpenSettings));
            menu.Items.Add("Type to Antigravity", null, (s, e) => Raise(AskAgy));
            menu.Items.Add("Repair Antigravity hooks", null, (s, e) => Raise(RepairHooks));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit AgyDock", null, (s, e) => Raise(Quit));

            icon = new NotifyIcon { Icon = image, Text = "AgyDock", ContextMenuStrip = menu, Visible = true };
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Raise(OpenSettings); };
        }

        public void SetMascot(string style)
        {
            string next = Mascot.NormalizeStyle(style);
            if (next == mascotStyle) return;
            mascotStyle = next;
            var prev = image;
            image = DrawMascot(mascotStyle);
            icon.Icon = image;
            if (prev != null) prev.Dispose();
        }

        public void SetStatus(string status)
        {
            string text = "AgyDock · " + status;
            if (text.Length > 63) text = text.Substring(0, 62) + "…"; // the tooltip's limit
            if (icon.Text != text) icon.Text = text;
        }

        public void Balloon(string message)
        {
            icon.ShowBalloonTip(4000, "AgyDock", message, ToolTipIcon.None);
        }

        public void Dispose()
        {
            icon.Visible = false;
            icon.Dispose();
            image.Dispose();
        }

        static void Raise(Action a) { if (a != null) a(); }

        // Draws either the official Antigravity Arch icon or the Astronaut helmet on a 32x32 square.
        static Icon DrawMascot(string style)
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    if (style == Mascot.AstronautStyle) DrawAstronaut(g);
                    else DrawArch(g);
                }
                IntPtr h = bmp.GetHicon();
                var icon = (Icon)Icon.FromHandle(h).Clone();
                DestroyIcon(h);
                return icon;
            }
        }

        static void DrawArch(Graphics g)
        {
            string[] mask =
            {
                "......####......",
                ".....######.....",
                "....########....",
                "....########....",
                "...##########...",
                "...##########...",
                "..############..",
                "..############..",
                "..###......###..",
                "..##........##..",
                ".###........###.",
                ".##..........##.",
                "##............##",
                "#..............#",
            };
            const int px = 2, oy = 2;
            for (int r = 0; r < mask.Length; r++)
            {
                for (int c = 0; c < 16; c++)
                {
                    if (mask[r][c] != '#') continue;
                    Color fill;
                    if (r <= 2) fill = c < 7 ? Color.FromArgb(0xFB, 0xBC, 0x05) : c < 10 ? Color.FromArgb(0xF3, 0x85, 0x2B) : Color.FromArgb(0xEA, 0x43, 0x35);
                    else if (r <= 6 && c < 7) fill = Color.FromArgb(0x34, 0xA8, 0x53);
                    else if (r <= 6 && c >= 9) fill = Color.FromArgb(0xC8, 0x76, 0x7D);
                    else if (r <= 8 && c < 6) fill = Color.FromArgb(0x39, 0x9D, 0xCA);
                    else if (r <= 8 && c >= 10) fill = Color.FromArgb(0x95, 0x80, 0xC1);
                    else fill = Color.FromArgb(0x38, 0x91, 0xEC);
                    using (var b = new SolidBrush(fill)) g.FillRectangle(b, c * px, oy + r * px, px, px);
                }
            }
            using (var eye = new SolidBrush(Color.FromArgb(0x0B, 0x12, 0x20)))
            using (var glint = new SolidBrush(Color.FromArgb(0xF8, 0xFA, 0xFC)))
            {
                g.FillRectangle(eye, 5 * px, oy + 5 * px, px, 2 * px);
                g.FillRectangle(eye, 10 * px, oy + 5 * px, px, 2 * px);
                g.FillRectangle(glint, 5 * px, oy + 5 * px, 1, 1);
                g.FillRectangle(glint, 10 * px, oy + 5 * px, 1, 1);
            }
        }

        static void DrawAstronaut(Graphics g)
        {
            using (var suit = new SolidBrush(Color.FromArgb(0xEA, 0xEE, 0xF6)))
            using (var visor = new SolidBrush(Color.FromArgb(0x00, 0xD2, 0xFF)))
            using (var blue = new SolidBrush(Color.FromArgb(0x4E, 0x88, 0xFF)))
            {
                const int px = 2, ox = 2, oy = 4;
                for (int r = 0; r < 2; r++)
                    for (int c = 2; c < 12; c++)
                        g.FillRectangle(suit, ox + c * px, oy + r * px * 2, px, px * 2);
                for (int r = 2; r < 4; r++)
                {
                    g.FillRectangle(suit, ox + px, oy + r * px * 2, px * 2, px * 2);
                    g.FillRectangle(visor, ox + 3 * px, oy + r * px * 2, px * 8, px * 2);
                    g.FillRectangle(suit, ox + 11 * px, oy + r * px * 2, px * 2, px * 2);
                }
                for (int c = 0; c < 14; c++)
                    g.FillRectangle(blue, ox + c * px, oy + 4 * px * 2, px, px * 2);
                for (int c = 2; c < 12; c++)
                    g.FillRectangle(suit, ox + c * px, oy + 5 * px * 2, px, px * 2);
            }
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    }
}
