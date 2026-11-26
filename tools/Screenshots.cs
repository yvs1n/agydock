using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WBrushes = System.Windows.Media.Brushes;
using WColor = System.Windows.Media.Color;
using WBrush = System.Windows.Media.SolidColorBrush;

namespace AgyDock.Tools
{
    // Regenerates docs/screenshots: build.ps1 -Screenshots. Uses the live screen when available
    // and falls back cleanly to offscreen WPF rendering in headless/sandbox sessions.
    static class Screenshots
    {
        [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int value);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        static readonly System.Drawing.Color Back = System.Drawing.Color.FromArgb(0xEC, 0xE9, 0xE1);
        static string outDir;

        static void Pump(int ms)
        {
            var f = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (s, e) => { t.Stop(); f.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(f);
        }

        static Bitmap TryScreen()
        {
            try
            {
                var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                var bmp = new Bitmap(b.Width, b.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(b.Left, b.Top, 0, 0, b.Size);
                return bmp;
            }
            catch { return null; }
        }

        static Bitmap BitmapFromVisual(Visual visual, int width, int height, WColor backdrop)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
                dc.DrawRectangle(new WBrush(backdrop), null, new Rect(0, 0, width, height));

            var rt = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rt.Render(dv);
            rt.Render(visual);

            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rt));
            using (var ms = new MemoryStream())
            {
                enc.Save(ms);
                ms.Position = 0;
                return new Bitmap(ms);
            }
        }

        // Crops around non-backdrop pixels with a 28px margin, preserving edge flush alignment.
        static void SaveCroppedBitmap(Bitmap bmp, string name)
        {
            int l = bmp.Width, t = bmp.Height, r = -1, bottom = -1;
            var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var px = new int[bmp.Width * bmp.Height];
            Marshal.Copy(data.Scan0, px, 0, px.Length);
            bmp.UnlockBits(data);
            int back = Back.ToArgb();
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++)
                    if ((px[y * bmp.Width + x] & 0xFFFFFF) != (back & 0xFFFFFF))
                    {
                        if (x < l) l = x;
                        if (x > r) r = x;
                        if (y < t) t = y;
                        if (y > bottom) bottom = y;
                    }
            if (r < 0) { Console.WriteLine("EMPTY " + name); return; }
            int m = 28;
            var area = Rectangle.Intersect(
                new Rectangle(l - m, t - m, r - l + 1 + 2 * m, bottom - t + 1 + 2 * m),
                new Rectangle(0, 0, bmp.Width, bmp.Height));
            using (var crop = bmp.Clone(area, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                crop.Save(Path.Combine(outDir, name + ".png"), ImageFormat.Png);
            Console.WriteLine(name + " " + area.Width + "x" + area.Height);
        }

        static void SaveNotch(NotchWindow notch, string name, MascotMood mood)
        {
            var m = (Mascot)typeof(NotchWindow).GetField("mascot", Any).GetValue(notch);
            if (m != null) m.Snap(IdealTick(mood));

            using (var live = TryScreen())
            {
                if (live != null) { SaveCroppedBitmap(live, name); return; }
            }

            // Offscreen fallback when CopyFromScreen is unavailable
            var holder = (FrameworkElement)typeof(NotchWindow).GetField("holder", Any).GetValue(notch);
            var slide = (TranslateTransform)typeof(NotchWindow).GetField("slide", Any).GetValue(notch);
            holder.BeginAnimation(UIElement.OpacityProperty, null);
            holder.Opacity = 1;
            slide.BeginAnimation(TranslateTransform.XProperty, null);
            slide.BeginAnimation(TranslateTransform.YProperty, null);
            slide.X = 0;
            slide.Y = 0;

            var content = (FrameworkElement)notch.Content;
            int w = (int)Math.Ceiling(Math.Max(notch.Width, 640));
            int h = (int)Math.Ceiling(Math.Max(notch.Height, 480));
            content.Width = w;
            content.Height = h;
            content.Measure(new System.Windows.Size(w, h));
            content.Arrange(new Rect(0, 0, w, h));
            content.UpdateLayout();

            using (var bmp = BitmapFromVisual(content, w, h, WColor.FromRgb(Back.R, Back.G, Back.B)))
                SaveCroppedBitmap(bmp, name);
        }

        static Settings Config(string style = "classic", string edge = "top", string size = "medium", string open = "medium", string mascot = Mascot.AntigravityStyle)
        {
            return new Settings { Transient = true, Mascot = mascot, Style = style, Edge = edge, NotchSizeCollapsed = size, NotchSizeOpen = open };
        }

        static void Shot(string name, Settings settings, NotchState state, bool hover = false, bool details = false, int wait = 750)
        {
            var notch = new NotchWindow(settings);
            notch.Show();
            notch.Render(state);
            if (hover || details)
            {
                typeof(NotchWindow).GetField("hover", Any).SetValue(notch, true);
                typeof(NotchWindow).GetMethod("Refresh", Any).Invoke(notch, null);
            }
            if (details) typeof(NotchWindow).GetMethod("ToggleDetails", Any).Invoke(notch, null);
            Pump(wait);
            SaveNotch(notch, name, state.Mood);
            notch.Close();
            Pump(100);
        }

        static List<SessionInfo> Sessions()
        {
            var t = TimeSpan.FromMinutes(4).Add(TimeSpan.FromSeconds(12));
            return new List<SessionInfo>
            {
                new SessionInfo { Id = "a", Name = "Checkout flow", Cwd = @"C:\code\shop", Desktop = true, Busy = true, Done = 2, Total = 5, Elapsed = t },
                new SessionInfo { Id = "b", Name = "API refactor", Cwd = @"C:\code\api", Busy = true, Done = 0, Total = 3, Elapsed = t + TimeSpan.FromMinutes(7) },
                new SessionInfo { Id = "c", Name = "Docs cleanup", Cwd = @"C:\code\docs", Desktop = true, Updated = DateTime.Now.AddMinutes(-9) },
            };
        }

        static NotchState Working()
        {
            return new NotchState { Visible = true, Kind = "session", Title = "Checkout flow", Busy = true, Done = 2, Total = 5, Detail = "Working 4:12 · 2 done · 3 left", Short = "4:12 · 2/5", Mood = MascotMood.Working, Sessions = Sessions() };
        }

        static NotchState Alert(HookServer.Pending p, string title, string detail)
        {
            return new NotchState { Visible = true, Kind = "alert", Title = title, Detail = detail, Pending = p, Owner = p, Choices = new List<string> { "Deny", "Allow" }, Primary = 1, Mood = MascotMood.Alert, Sessions = Sessions() };
        }

        static HookServer.Pending Push()
        {
            return new HookServer.Pending { Tool = "run_command", Detail = "run_command: git push origin main", FullDetail = "Command: git push origin main\n\nDescription: Push the checkout commits\n\nFolder: C:\\code\\shop" };
        }

        static NotchState Quick(string heard, string answer, QuickTurn before = null)
        {
            var st = new NotchState { Visible = true, Kind = "quick", Title = "Antigravity", QuickCanClear = true };
            if (before != null) st.QuickHistory.Add(before);
            st.QuickNow = new QuickTurn { Heard = heard, Text = QuickVoice.Display(answer), Card = QuickVoice.ParseCard(answer) };
            return st;
        }

        static int IdealTick(MascotMood mood)
        {
            switch (mood)
            {
                case MascotMood.Sleeping: return 60;
                case MascotMood.Thinking: return 66;
                case MascotMood.Speaking: return 57;
                case MascotMood.Working: return 53;
                case MascotMood.Done: return 51;
                case MascotMood.Question: return 54;
                default: return 52;
            }
        }

        static string MoodCaption(MascotMood mood)
        {
            switch (mood)
            {
                case MascotMood.Idle: return "At rest · Ready";
                case MascotMood.Sleeping: return "Idle · Quiet";
                case MascotMood.Listening: return "Hearing you";
                case MascotMood.Thinking: return "Planning answer";
                case MascotMood.Speaking: return "Reading aloud";
                case MascotMood.Searching: return "Looking up";
                case MascotMood.Reading: return "Scanning code";
                case MascotMood.Working: return "Editing & running";
                case MascotMood.Alert: return "Needs approval";
                case MascotMood.Question: return "Asking a choice";
                case MascotMood.Done: return "Task complete";
                default: return "";
            }
        }

        static FrameworkElement BuildMoodShowcase(string style, string title, string subtitle, List<Mascot> mascots)
        {
            var moods = (MascotMood[])Enum.GetValues(typeof(MascotMood));
            var bgVoid = new WBrush(WColor.FromRgb(0x07, 0x07, 0x09));
            var cardBg = new WBrush(WColor.FromRgb(0x15, 0x15, 0x1B));
            var tileLine = new WBrush(WColor.FromArgb(0x20, 0xFF, 0xFF, 0xFF));
            var accent = new WBrush(WColor.FromRgb(0x4E, 0x88, 0xFF));
            var labelColor = new WBrush(WColor.FromRgb(0xF4, 0xF4, 0xF6));
            var subColor = new WBrush(WColor.FromRgb(0x9E, 0x9E, 0xA8));

            var root = new StackPanel { Background = bgVoid };

            // Top showcase banner
            var header = new DockPanel { Margin = new Thickness(28, 22, 28, 12) };
            var badge = new Border
            {
                Background = new WBrush(WColor.FromArgb(0x28, 0x4E, 0x88, 0xFF)),
                BorderBrush = accent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 4, 10, 4),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "11 REACTIONS", Foreground = accent, FontFamily = Theme.Font, FontSize = 11, FontWeight = FontWeights.SemiBold },
            };
            DockPanel.SetDock(badge, Dock.Right);
            header.Children.Add(badge);

            var titles = new StackPanel();
            titles.Children.Add(new TextBlock { Text = title, Foreground = labelColor, FontFamily = Theme.Font, FontSize = 19, FontWeight = FontWeights.SemiBold });
            titles.Children.Add(new TextBlock { Text = subtitle, Foreground = subColor, FontFamily = Theme.Font, FontSize = 12, Margin = new Thickness(0, 3, 0, 0) });
            header.Children.Add(titles);
            root.Children.Add(header);

            // 4-column grid of dark rounded mood cards (11 moods + 1 notch summary card)
            var grid = new UniformGrid { Columns = 4, Margin = new Thickness(22, 4, 22, 22) };
            foreach (var mood in moods)
            {
                var m = new Mascot(6, style) { Mood = mood };
                m.Snap(IdealTick(mood));
                if (mascots != null) mascots.Add(m);

                var stage = new Canvas { Width = 228, Height = 100 };
                Canvas.SetLeft(m, style == Mascot.AntigravityStyle ? 81 : 72);
                Canvas.SetTop(m, 38);
                stage.Children.Add(m);

                var cardStack = new StackPanel();
                cardStack.Children.Add(stage);
                cardStack.Children.Add(new TextBlock
                {
                    Text = mood.ToString(),
                    Foreground = labelColor,
                    TextAlignment = TextAlignment.Center,
                    FontFamily = Theme.Font,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                });
                cardStack.Children.Add(new TextBlock
                {
                    Text = MoodCaption(mood),
                    Foreground = subColor,
                    TextAlignment = TextAlignment.Center,
                    FontFamily = Theme.Font,
                    FontSize = 11,
                    Margin = new Thickness(0, 2, 0, 12),
                });

                grid.Children.Add(new Border
                {
                    Background = cardBg,
                    BorderBrush = tileLine,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Margin = new Thickness(6),
                    Child = cardStack,
                });
            }

            // 12th tile: live pill preview badge showing how this mascot sits in AgyDock
            var pillMascot = new Mascot(2.0, style) { Mood = MascotMood.Working, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 10, 0) };
            pillMascot.Snap(53);
            if (mascots != null) mascots.Add(pillMascot);
            var pill = new Border
            {
                Background = bgVoid,
                BorderBrush = tileLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(18),
                Height = 36,
                HorizontalAlignment = HorizontalAlignment.Center,
                Padding = new Thickness(14, 0, 16, 0),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        pillMascot,
                        new TextBlock { Text = "AgyDock", Foreground = labelColor, FontFamily = Theme.Font, FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                    }
                }
            };
            var footerCard = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12) };
            footerCard.Children.Add(pill);
            footerCard.Children.Add(new TextBlock { Text = "Switch in Settings → Notch", Foreground = subColor, TextAlignment = TextAlignment.Center, FontFamily = Theme.Font, FontSize = 11, Margin = new Thickness(0, 14, 0, 0) });
            grid.Children.Add(new Border
            {
                Background = cardBg,
                BorderBrush = tileLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(6),
                Child = footerCard,
            });

            root.Children.Add(grid);
            var size = new System.Windows.Size(1024, 588);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            return root;
        }

        static void MoodShowcase(string style, string title, string subtitle, string fileName)
        {
            var root = BuildMoodShowcase(style, title, subtitle, null);
            var rt = new RenderTargetBitmap(1024, 588, 96, 96, PixelFormats.Pbgra32);
            rt.Render(root);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rt));
            string path = Path.Combine(outDir, fileName);
            using (var f = File.Create(path)) enc.Save(f);
            Console.WriteLine(fileName + " 1024x588");
        }

        static void ExportGifFrames(string style, string framesDir, int count)
        {
            Directory.CreateDirectory(framesDir);
            var mascots = new List<Mascot>();
            var root = BuildMoodShowcase(
                style,
                "AgyDock · Antigravity Mascot",
                "Default companion in official Antigravity colors — every mood & reaction",
                mascots);

            var tickField = typeof(Mascot).GetField("tick", Any);
            var blinkField = typeof(Mascot).GetField("blinkAt", Any);
            var glanceField = typeof(Mascot).GetField("glanceAt", Any);
            foreach (var m in mascots)
            {
                tickField.SetValue(m, 39);
                blinkField.SetValue(m, 14);
                glanceField.SetValue(m, 18);
                m.StepFrame();
            }

            for (int i = 0; i < count; i++)
            {
                root.UpdateLayout();
                var rt = new RenderTargetBitmap(1024, 588, 96, 96, PixelFormats.Pbgra32);
                rt.Render(root);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rt));
                using (var f = File.Create(Path.Combine(framesDir, string.Format("frame_{0:000}.png", i))))
                    enc.Save(f);
                foreach (var m in mascots) m.StepFrame();
            }
            Console.WriteLine("Exported " + count + " GIF frames to " + framesDir);
        }

        static void Moods()
        {
            MoodShowcase(
                Mascot.AntigravityStyle,
                "AgyDock · Antigravity Mascot",
                "Default companion in official Antigravity colors — every mood & reaction",
                "mascot-moods-antigravity.png");
            File.Copy(
                Path.Combine(outDir, "mascot-moods-antigravity.png"),
                Path.Combine(outDir, "mascot-moods.png"),
                true);
            MoodShowcase(
                Mascot.AstronautStyle,
                "AgyDock · Zero-G Astronaut",
                "Classic spacesuit companion — switchable anytime in Settings → Notch",
                "mascot-moods-astronaut.png");
        }

        static void SettingsShot()
        {
            var s = Config();
            var c = new Controller(s);
            var cT = typeof(Controller);
            ((Window)cT.GetField("notch", Any).GetValue(c)).Hide();
            var w = new SettingsWindow(s, c) { WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true };
            w.Show();
            Pump(1200);
            foreach (string page in new[] { "notch" })
            {
                typeof(SettingsWindow).GetMethod("Show", Any, null, new[] { typeof(string) }, null).Invoke(w, new object[] { page });
                Pump(500);
                var live = TryScreen();
                if (live != null)
                {
                    RECT r;
                    GetWindowRect(new WindowInteropHelper(w).Handle, out r);
                    using (live)
                    using (var crop = live.Clone(Rectangle.Intersect(new Rectangle(r.L, r.T, r.R - r.L, r.B - r.T), new Rectangle(0, 0, live.Width, live.Height)), live.PixelFormat))
                        crop.Save(Path.Combine(outDir, "settings-" + page + ".png"), ImageFormat.Png);
                }
                else
                {
                    // Offscreen fallback capturing SettingsWindow content cleanly with window frame
                    var p = Palette.Current();
                    var content = (FrameworkElement)w.Content;
                    int cw = (int)Math.Ceiling(Math.Max(w.ActualWidth, 880));
                    int ch = (int)Math.Ceiling(Math.Max(w.ActualHeight, 620));
                    var frame = new Border
                    {
                        Width = cw,
                        Height = ch,
                        Background = p.Bg,
                        BorderBrush = p.Line,
                        BorderThickness = new Thickness(1),
                    };
                    frame.Resources = w.Resources;
                    var titleBar = new DockPanel { Height = 32, Background = p.Side };
                    titleBar.Children.Add(new TextBlock
                    {
                        Text = "AgyDock settings",
                        Foreground = p.Sub,
                        FontFamily = Theme.Font,
                        FontSize = 12,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(14, 0, 0, 0),
                    });
                    w.Content = null;
                    var shell = new DockPanel();
                    DockPanel.SetDock(titleBar, Dock.Top);
                    shell.Children.Add(titleBar);
                    shell.Children.Add(content);
                    frame.Child = shell;
                    frame.Measure(new System.Windows.Size(cw, ch));
                    frame.Arrange(new Rect(0, 0, cw, ch));
                    frame.UpdateLayout();
                    var bgCol = ((WBrush)p.Bg).Color;
                    using (var bmp = BitmapFromVisual(frame, cw, ch, bgCol))
                        bmp.Save(Path.Combine(outDir, "settings-" + page + ".png"), ImageFormat.Png);
                    Console.WriteLine("settings-" + page + " " + cw + "x" + ch);
                }
            }
            w.Close();
            ((IDisposable)cT.GetField("tray", Any).GetValue(c)).Dispose();
            ((Window)cT.GetField("notch", Any).GetValue(c)).Close();
            cT.GetField("quick", Any).FieldType.GetMethod("Quit").Invoke(cT.GetField("quick", Any).GetValue(c), null);
        }

        [STAThread]
        static void Main(string[] args)
        {
            SetProcessDpiAwareness(2);
            if (args.Length >= 2 && args[0] == "--gif-frames")
            {
                ExportGifFrames(Mascot.AntigravityStyle, args[1], 64);
                return;
            }
            outDir = args[0];
            Directory.CreateDirectory(outDir);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

            var backdrop = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Topmost = true, ShowInTaskbar = false,
                Background = new WBrush(WColor.FromRgb(Back.R, Back.G, Back.B)), Left = 0, Top = 0, WindowState = WindowState.Maximized,
            };
            backdrop.Show();
            Pump(400);

            try
            {
                Moods();

                // Sessions
                Shot("working", Config(), Working());
                Shot("sessions", Config(), Working(), hover: true);

                // Asking you
                Shot("permission", Config(), Alert(Push(), "Allow run_command? · shop", "run_command: git push origin main"));
                Shot("permission-details", Config(), Alert(Push(), "Allow run_command? · shop", "run_command: git push origin main"), details: true);
                Shot("question", Config(), new NotchState { Visible = true, Kind = "question", Title = "Antigravity asks · Checkout flow", Detail = "The tests pass. Should I open the pull request?", Owner = new Question(), Choices = new List<string> { "Not yet", "Open it" }, Primary = 1, Mood = MascotMood.Question, Sessions = Sessions() });

                // Quick voice
                var listening = new NotchState { Visible = true, Kind = "quick", Listening = true, Title = "Listening", VoiceStarted = DateTime.Now.AddSeconds(-3), QuickNow = new QuickTurn { Heard = "What's the weather in Lisbon this week" }, Mood = MascotMood.Listening };
                Shot("quick-listening", Config(), listening);
                const string weather = "<card>{\"weather\": \"partly\", \"value\": \"18°C\", \"label\": \"Lisbon now\", \"note\": \"High 21°, low 12°\", \"days\": [[\"Thu\", \"sun\", \"23°\", \"13°\"], [\"Fri\", \"rain\", \"17°\", \"11°\"], [\"Sat\", \"cloud\", \"19°\", \"12°\"]]}</card>It's eighteen degrees and partly cloudy, with rain on Friday.";
                Shot("quick-weather", Config(), Quick("What's the weather in Lisbon this week?", weather));
                Shot("quick-compare", Config(), Quick("Compare the two plans", "<card>{\"title\": \"Basic vs Pro\", \"columns\": [\"Basic\", \"Pro\"], \"rows\": [[\"Price\", \"$10\", \"$25\"], [\"Storage\", \"50 GB\", \"500 GB\"], [\"Seats\", \"1\", \"5\"]]}</card>Pro costs more, but has ten times the storage."));
                var typing = Quick("What's Bitcoin at?", "<card>{\"value\": \"$96,410\", \"label\": \"Bitcoin\", \"change\": \"+2.4% today\"}</card>About ninety-six thousand.");
                typing.QuickTyping = true;
                Shot("quick-typing", Config(), typing);

                // New project
                var project = new HookServer.Pending { Tool = "starting a new project", Detail = "Recipe Box: Build a small recipe site with search", FullDetail = "Project: Recipe Box\n\nFolder: C:\\Users\\you\\Documents\\Antigravity Projects\\Recipe Box\n\nPermission mode: Auto\n\nModel: gemini-4-hydrogen-medium\n\nEffort: medium\n\nFirst message:\nBuild a small recipe site with search and a favorites list." };
                Shot("new-project", Config(), Alert(project, "Allow starting a new project?", project.Detail), details: true);

                // Styles
                foreach (string style in new[] { "classic", "compact", "line", "dot" })
                    Shot("style-" + style, Config(style), Working());
                Shot("edge-left", Config("classic", "left"), Working());
                Shot("edge-bottom", Config("classic", "bottom"), Working());
                foreach (string size in new[] { "small", "xlarge" })
                    Shot("size-" + size, Config("classic", "top", size, size), Working());

                SettingsShot();
            }
            catch (Exception e) { Console.WriteLine(e); }
            backdrop.Close();
            app.Shutdown();
        }
    }
}
