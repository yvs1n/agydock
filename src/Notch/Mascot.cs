using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AgyDock
{
    // What the mascot is up to. Each one has its own little scene.
    enum MascotMood { Idle, Sleeping, Listening, Thinking, Speaking, Searching, Reading, Working, Alert, Question, Done }

    // Pixel-art companion supporting both the Antigravity Arch ("antigravity") and Zero-G Astronaut ("astronaut").
    class Mascot : Canvas
    {
        public const string AntigravityStyle = "antigravity";
        public const string AntigravityDarkStyle = "antigravity-dark";
        public const string AstronautStyle = "astronaut";

        // Shared scene & UI palette
        static readonly Brush EyeDark = Frozen(Color.FromRgb(0x0B, 0x12, 0x20));
        static readonly Brush EyeWhite = Frozen(Color.FromRgb(0xF8, 0xFA, 0xFC));
        static readonly Brush Cloud = Frozen(Color.FromRgb(0xE2, 0xE8, 0xF0));
        static readonly Brush CloudDim = Frozen(Color.FromRgb(0x64, 0x74, 0x8B));
        static readonly Brush Steel = Frozen(Color.FromRgb(0x94, 0xA3, 0xB8));
        static readonly Brush SteelDark = Frozen(Color.FromRgb(0x47, 0x55, 0x69));
        static readonly Brush DarkCase = Frozen(Color.FromRgb(0x27, 0x27, 0x2A));
        static readonly Brush DarkScreen = Frozen(Color.FromRgb(0x18, 0x18, 0x1B));
        static readonly Brush Glass = Frozen(Color.FromRgb(0x0F, 0x17, 0x2A));
        static readonly Brush GlassLit = Frozen(Color.FromRgb(0x00, 0xD2, 0xFF));
        static readonly Brush ScreenGlow = Frozen(Color.FromRgb(0xE2, 0xE8, 0xF0));
        static readonly Brush Spark = Frozen(Color.FromRgb(0xFF, 0xD2, 0x4A));
        static readonly Brush SparkHot = Frozen(Color.FromRgb(0xFF, 0xF6, 0xD6));
        static readonly Brush Amber = Frozen(Color.FromRgb(0xF5, 0x9E, 0x0B));
        static readonly Brush Blue = Frozen(Color.FromRgb(0x38, 0xBD, 0xF8));
        static readonly Brush Paper = Frozen(Color.FromRgb(0x0F, 0x17, 0x2A));

        // Official Antigravity Arch palette (sampled from Antigravity's main logo)
        static readonly Color AgyBlueCore = Color.FromRgb(0x1E, 0x78, 0xFF);
        static readonly Color AgyBlueLeg = Color.FromRgb(0x2C, 0x86, 0xFF);
        static readonly Color AgyGold = Color.FromRgb(0xF8, 0xC6, 0x18);
        static readonly Color AgyLime = Color.FromRgb(0x4E, 0xC4, 0x46);
        static readonly Color AgyTeal = Color.FromRgb(0x1F, 0xA8, 0xD8);
        static readonly Color AgyOrange = Color.FromRgb(0xFA, 0x74, 0x20);
        static readonly Color AgyCoral = Color.FromRgb(0xEF, 0x44, 0x3A);
        static readonly Color AgyViolet = Color.FromRgb(0x7B, 0x61, 0xEC);

        static readonly Brush AgyBlueBrush = Frozen(AgyBlueCore);
        static readonly Brush AgySkyBrush = Frozen(AgyBlueLeg);
        static readonly Brush AgyTealBrush = Frozen(AgyTeal);
        static readonly Brush AgyGoldBrush = Frozen(AgyGold);
        static readonly Brush AgyCoralBrush = Frozen(AgyCoral);
        static readonly Brush AgyEmeraldBrush = Frozen(AgyLime);
        static readonly Brush AgyVioletBrush = Frozen(AgyViolet);
        static readonly Brush AgyOrbitDim = Frozen(Color.FromRgb(0x94, 0xA3, 0xB8));
        static readonly Brush AgyShadowBrush = Frozen(Color.FromArgb(0x88, 0x07, 0x07, 0x09));

        // Dark Monochrome Remake palette (new dark Antigravity logo)
        static readonly Color DarkTop = Color.FromRgb(0x44, 0x44, 0x4A);
        static readonly Color DarkMid = Color.FromRgb(0x2C, 0x2C, 0x31);
        static readonly Color DarkLeg = Color.FromRgb(0x18, 0x18, 0x1B);
        static readonly Color DarkRim = Color.FromRgb(0x6E, 0x6E, 0x78);
        static readonly Brush DarkArmLight = Frozen(Color.FromRgb(0x52, 0x52, 0x5B));
        static readonly Brush DarkArmMid = Frozen(Color.FromRgb(0x3A, 0x3A, 0x40));
        static readonly Brush MonoBright = Frozen(Color.FromRgb(0xF4, 0xF4, 0xF5));
        static readonly Brush MonoMid = Frozen(Color.FromRgb(0xA1, 0xA1, 0xAA));
        static readonly Brush MonoDim = Frozen(Color.FromRgb(0x52, 0x52, 0x5B));

        // Zero-G Astronaut Palette
        static readonly Brush SuitWhite = Frozen(Color.FromRgb(0xEA, 0xEE, 0xF6));
        static readonly Brush SuitShade = Frozen(Color.FromRgb(0xC4, 0xD0, 0xE2));
        static readonly Brush SuitDark = Frozen(Color.FromRgb(0x47, 0x55, 0x69));
        static readonly Brush VisorDark = Frozen(Color.FromRgb(0x0A, 0x16, 0x28));
        static readonly Brush VisorCyan = Frozen(Color.FromRgb(0x00, 0xD2, 0xFF));
        static readonly Brush VisorGleam = Frozen(Color.FromRgb(0x7E, 0xE7, 0xFC));
        static readonly Brush AccentBlue = Frozen(Color.FromRgb(0x4E, 0x88, 0xFF));
        static readonly Brush ThrusterFlame = Frozen(Color.FromRgb(0x38, 0xBD, 0xF8));

        // 14 x 6 astronaut body (at 1.0px cells)
        static readonly string[] AstronautBody =
        {
            "...########...",
            ".############.",
            ".##........##.",
            ".##........##.",
            "##############",
            "..##########..",
        };
        static readonly int[] AstronautLegColumns = { 2, 4, 9, 11 };

        // 20 x 18 Antigravity Arch silhouette (at 0.5px pixel-art cells -> 10.0 x 9.0, 1.11:1 true logo ratio)
        // Sampled directly from Antigravity's official icon silhouette so the arch sides ARE the legs.
        static readonly string[] AgyArchMask =
        {
            "........####........",
            ".......######.......",
            "......########......",
            "......########......",
            "......########......",
            ".....##########.....",
            ".....##########.....",
            ".....##########.....",
            "....############....",
            "....############....",
            "....####....####....",
            "...####......####...",
            "...###........###...",
            "...###........###...",
            "..###..........###..",
            ".###............###.",
            ".##..............##.",
            "##................##",
        };

        // Compact rounded capsule for Thinking (orbital state) and Sleeping
        static readonly string[] AgyCompactMask =
        {
            "....................",
            "....................",
            "....................",
            "....................",
            "......########......",
            ".....##########.....",
            "....############....",
            "....############....",
            "....############....",
            "....############....",
            "....############....",
            "....############....",
            ".....##########.....",
            "......########......",
            "....................",
            "....................",
            "....................",
            "....................",
        };

        readonly double px;
        readonly Canvas sprite = new Canvas();
        readonly Canvas archNormalLayer = new Canvas();
        readonly Canvas archCompactLayer = new Canvas();
        readonly Canvas gear = new Canvas(); // worn or held: moves with the mascot
        readonly Canvas air = new Canvas();  // surrounding space: stays in place
        readonly DispatcherTimer timer;
        readonly Random rnd = new Random();

        Rectangle eyeL, eyeR;
        readonly Rectangle[] astroLegs = new Rectangle[4];
        int tick, blinkAt, blinkLeft, glanceAt, glance;

        public MascotMood Mood { get; set; }
        public string StyleName { get; private set; }

        public Mascot(double pixelSize, string style = AntigravityStyle)
        {
            px = pixelSize;
            StyleName = NormalizeStyle(style);
            ClipToBounds = false;
            Children.Add(sprite);
            Children.Add(air);

            BuildSprite();

            blinkAt = rnd.Next(25, 60);
            glanceAt = rnd.Next(40, 90);
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            timer.Tick += (s, e) => Step();
            timer.Start();
            Loaded += (s, e) => { Step(); timer.Start(); };
            Unloaded += (s, e) => timer.Stop();
            Step();
        }

        public static string NormalizeStyle(string style)
        {
            if (string.Equals(style, AstronautStyle, StringComparison.OrdinalIgnoreCase))
                return AstronautStyle;
            if (string.Equals(style, AntigravityDarkStyle, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "dark", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(style, "obsidian", StringComparison.OrdinalIgnoreCase))
                return AntigravityDarkStyle;
            return AntigravityStyle;
        }

        bool IsDarkAgy { get { return StyleName == AntigravityDarkStyle; } }

        public void SetStyle(string style)
        {
            string next = NormalizeStyle(style);
            if (next == StyleName) return;
            StyleName = next;
            BuildSprite();
            Step();
        }

        // Jumps to a specific animation tick (used for deterministic crisp screenshots).
        public void Snap(int atTick)
        {
            tick = atTick;
            blinkLeft = 0;
            glance = 0;
            Step();
        }

        internal void StepFrame()
        {
            Step();
        }

        double CenterX
        {
            get { return StyleName == AstronautStyle ? 7.0 : 5.5; }
        }

        void BuildSprite()
        {
            Width = (StyleName == AstronautStyle ? 14.0 : 11.0) * px;
            Height = 9.0 * px;

            sprite.Children.Clear();
            archNormalLayer.Children.Clear();
            archCompactLayer.Children.Clear();
            gear.Children.Clear();
            air.Children.Clear();
            eyeL = null;
            eyeR = null;

            if (StyleName == AstronautStyle)
                BuildAstronaut();
            else
                BuildAntigravity();

            sprite.Children.Add(gear);
        }

        void BuildAstronaut()
        {
            for (int row = 0; row < AstronautBody.Length; row++)
            {
                string line = AstronautBody[row];
                int start = -1;
                for (int col = 0; col <= line.Length; col++)
                {
                    bool filled = col < line.Length && line[col] == '#';
                    if (filled && start < 0) start = col;
                    if (!filled && start >= 0)
                    {
                        Brush fill = row == 4 ? AccentBlue : (row == 0 || row == 5) ? SuitShade : SuitWhite;
                        AddRect(fill, start, row + 1, col - start, 1);
                        start = -1;
                    }
                }
            }

            AddRect(VisorDark, 3, 3, 8, 2);
            for (int i = 0; i < 4; i++)
                astroLegs[i] = AddRect(i == 0 || i == 3 ? SuitDark : SuitShade, AstronautLegColumns[i], 7, 1, 2);
            eyeL = AddRect(VisorCyan, 4, 3.2, 1.2, 1.4);
            eyeR = AddRect(VisorCyan, 8.8, 3.2, 1.2, 1.4);
            AddRect(SuitDark, 6.5, 0.2, 1, 0.8);
            AddRect(VisorCyan, 6.5, 0, 1, 0.4);
            AddRect(VisorCyan, 6, 6, 2, 0.8);
        }

        void BuildAntigravity()
        {
            RenderPixelMask(archNormalLayer, AgyArchMask, false);
            RenderPixelMask(archCompactLayer, AgyCompactMask, true);
            archCompactLayer.Visibility = Visibility.Collapsed;
            sprite.Children.Add(archNormalLayer);
            sprite.Children.Add(archCompactLayer);
        }

        void RenderPixelMask(Canvas layer, string[] mask, bool compact)
        {
            for (int r = 0; r < mask.Length; r++)
            {
                string row = mask[r];
                for (int c = 0; c < row.Length; c++)
                {
                    if (row[c] != '#') continue;
                    double x = 0.5 + c * 0.5;
                    double y = r * 0.5;
                    bool hasLeft = c > 0 && row[c - 1] == '#';
                    bool hasRight = c + 1 < row.Length && row[c + 1] == '#';
                    bool hasTop = r > 0 && mask[r - 1][c] == '#';
                    bool hasBottom = r + 1 < mask.Length && mask[r + 1][c] == '#';

                    double u = c / 19.0;
                    double v = r / 17.0;
                    bool innerArch = !hasBottom && r >= 8 && r <= 12 && c >= 6 && c <= 13;
                    Color col = IsDarkAgy
                        ? DarkArchPixelColor(u, v, compact, !hasTop, !hasLeft || !hasRight, !hasBottom)
                        : ArchPixelColor(u, v, compact, !hasTop, innerArch);

                    double bleedX = hasRight ? 0.03 : 0.0;
                    double bleedY = hasBottom ? 0.03 : 0.0;
                    Dot(layer, Frozen(col), x, y, 0.5 + bleedX, 0.5 + bleedY);
                }
            }
        }

        // Spatial radial color model matching the official Antigravity logo:
        // vivid royal blue core & legs, bright yellow-gold top-left, fresh green left shoulder,
        // fiery orange-red top-right crest, and crisp violet-indigo right shoulder.
        static Color ArchPixelColor(double u, double v, bool compact, bool topEdge, bool innerArch)
        {
            if (compact) v = Math.Max(0.04, Math.Min(0.96, (v - 0.16) / 0.68));

            Color c = LerpColor(AgyBlueCore, AgyBlueLeg, Math.Min(1.0, Math.Max(0.0, (v - 0.35) / 0.65)));

            double wGreen = Gauss(u, v, 0.23, 0.34, 0.18, 0.22);
            c = LerpColor(c, AgyLime, Math.Min(1.0, wGreen * 1.15));

            double wTeal = Gauss(u, v, 0.20, 0.54, 0.14, 0.16);
            c = LerpColor(c, AgyTeal, Math.Min(0.85, wTeal * 0.85));

            double wGold = Gauss(u, v, 0.40, 0.06, 0.17, 0.17);
            c = LerpColor(c, AgyGold, Math.Min(1.0, wGold * 1.25));

            double wOrange = Gauss(u, v, 0.54, 0.08, 0.16, 0.16);
            c = LerpColor(c, AgyOrange, Math.Min(1.0, wOrange * 1.2));

            double wCoral = Gauss(u, v, 0.65, 0.21, 0.16, 0.19);
            c = LerpColor(c, AgyCoral, Math.Min(1.0, wCoral * 1.18));

            double wViolet = Gauss(u, v, 0.72, 0.44, 0.14, 0.16);
            c = LerpColor(c, AgyViolet, Math.Min(0.85, wViolet * 0.90));

            if (topEdge && u < 0.60) c = ShiftLight(c, 0.08);
            else if (innerArch) c = ShiftLight(c, -0.14);
            return c;
        }

        static Color DarkArchPixelColor(double u, double v, bool compact, bool topEdge, bool sideEdge, bool bottomEdge)
        {
            if (compact) v = Math.Max(0.05, Math.Min(0.95, (v - 0.16) / 0.68));
            Color c = v < 0.45
                ? LerpColor(DarkTop, DarkMid, v / 0.45)
                : LerpColor(DarkMid, DarkLeg, (v - 0.45) / 0.55);
            double crownGlow = Gauss(u, v, 0.52, 0.16, 0.22, 0.20);
            c = ShiftLight(c, crownGlow * 0.14);
            if (topEdge) c = LerpColor(c, DarkRim, 0.58);
            else if (sideEdge) c = LerpColor(c, DarkRim, 0.34);
            else if (bottomEdge && v < 0.72) c = ShiftLight(c, -0.18);
            return c;
        }

        static double Gauss(double u, double v, double mu, double mv, double su, double sv)
        {
            double du = (u - mu) / su;
            double dv = (v - mv) / sv;
            return Math.Exp(-0.5 * (du * du + dv * dv));
        }

        static Color LerpColor(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromRgb(
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        static Color ShiftLight(Color c, double delta)
        {
            if (delta >= 0)
                return Color.FromRgb(
                    (byte)Math.Min(255, Math.Round(c.R + (255 - c.R) * delta)),
                    (byte)Math.Min(255, Math.Round(c.G + (255 - c.G) * delta)),
                    (byte)Math.Min(255, Math.Round(c.B + (255 - c.B) * delta)));
            double k = 1 + delta;
            return Color.FromRgb(
                (byte)Math.Max(0, Math.Round(c.R * k)),
                (byte)Math.Max(0, Math.Round(c.G * k)),
                (byte)Math.Max(0, Math.Round(c.B * k)));
        }

        Rectangle AddRect(Brush fill, double x, double y, double w, double h)
        {
            var r = new Rectangle { Fill = fill, Width = w * px, Height = h * px };
            SetLeft(r, x * px);
            SetTop(r, y * px);
            sprite.Children.Add(r);
            return r;
        }

        void Dot(Canvas layer, Brush fill, double x, double y, double w = 1, double h = 1)
        {
            var r = new Rectangle { Fill = fill, Width = w * px, Height = h * px };
            SetLeft(r, x * px);
            SetTop(r, y * px);
            layer.Children.Add(r);
        }

        void Shape(Canvas layer, Brush fill, double x, double y, params string[] rows)
        {
            for (int row = 0; row < rows.Length; row++)
                for (int col = 0; col < rows[row].Length; col++)
                    if (rows[row][col] == '#') Dot(layer, fill, x + col, y + row);
        }

        void Step()
        {
            tick++;
            gear.Children.Clear();
            air.Children.Clear();
            var mood = Mood;

            bool hops = mood == MascotMood.Speaking || mood == MascotMood.Done;
            bool wiggles = mood == MascotMood.Alert || mood == MascotMood.Question;

            double y = hops ? -Math.Round(Math.Abs(Math.Sin(tick * 0.55)) * 1.5) * px
                : mood == MascotMood.Sleeping ? Math.Round(Math.Sin(tick * 0.04)) * px * 0.6
                : Math.Round(Math.Sin(tick * 0.08)) * px * 0.8;
            SetTop(sprite, y);

            bool typing = mood == MascotMood.Working && tick % 90 < 72;
            double x = wiggles && tick % 12 < 4 ? (tick % 2 == 0 ? -px * 0.5 : px * 0.5) : 0;
            SetLeft(sprite, x);

            if (--blinkAt <= 0) { blinkLeft = 2; blinkAt = rnd.Next(30, 70); }
            bool closed = blinkLeft-- > 0;

            if (--glanceAt <= 0)
            {
                glance = glance == 0 ? (rnd.Next(2) == 0 ? -1 : 1) : 0;
                glanceAt = glance == 0 ? rnd.Next(40, 100) : rnd.Next(12, 25);
            }

            if (StyleName == AstronautStyle)
                StepAstronaut(mood, hops, typing, closed);
            else
                StepAntigravity(mood, typing, closed);
        }

        void StepAstronaut(MascotMood mood, bool hops, bool typing, bool closed)
        {
            bool walks = mood == MascotMood.Speaking;
            for (int i = 0; i < 4; i++)
            {
                double bootLag = Math.Sin(tick * 0.08 + i * 0.5) * 0.4;
                astroLegs[i].Height = ((walks && (tick / 2 + i) % 2 == 0 ? 1 : 2) + bootLag) * px;
            }

            int dx = mood == MascotMood.Idle ? glance : 0;
            double eyeTop = 3.2, eyeHeight = 1.4;

            switch (mood)
            {
                case MascotMood.Sleeping: closed = true; DrawZzz(); break;
                case MascotMood.Listening: closed = false; DrawWaves(); break;
                case MascotMood.Thinking: eyeTop = 3.0; dx = tick / 16 % 2 == 0 ? 1 : 0; DrawClouds(); break;
                case MascotMood.Speaking: eyeTop = tick % 6 < 3 ? 3.0 : 3.4; DrawMouth(true); break;
                case MascotMood.Searching: dx = (int)Math.Round(Math.Sin(tick * 0.14)); DrawMagnifier(); break;
                case MascotMood.Reading: eyeTop = 3.5; eyeHeight = 0.8; DrawBook(true); break;
                case MascotMood.Working: dx = typing ? -1 : 0; DrawLaptop(typing, true); break;
                case MascotMood.Alert: closed = false; eyeTop = 3.0; DrawBang(); break;
                case MascotMood.Question: closed = false; eyeTop = 3.0; DrawQuestion(); break;
                case MascotMood.Done: closed = false; eyeTop = 3.4; eyeHeight = 0.8; DrawSparkles(); break;
            }

            if ((typing || hops) && tick % 6 < 3)
            {
                Dot(sprite, ThrusterFlame, 2.5, 8.8, 1, 1);
                Dot(sprite, ThrusterFlame, 10.5, 8.8, 1, 1);
            }

            Dot(gear, VisorGleam, 3.5, 3.2, 1, 0.4);

            foreach (var eye in new[] { eyeL, eyeR })
            {
                eye.Height = (closed ? 0.3 : eyeHeight) * px;
                SetTop(eye, (closed ? 3.6 : eyeTop) * px);
            }
            SetLeft(eyeL, (4 + dx) * px);
            SetLeft(eyeR, (8.8 + dx) * px);
        }

        void StepAntigravity(MascotMood mood, bool typing, bool closed)
        {
            bool compact = mood == MascotMood.Thinking || mood == MascotMood.Sleeping;
            archNormalLayer.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            archCompactLayer.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;

            // The two lower sides of the Antigravity Arch ARE the legs; only draw expressive arms & faces.
            if (mood == MascotMood.Idle || mood == MascotMood.Listening || mood == MascotMood.Speaking || mood == MascotMood.Searching)
                DrawAgyRestingArms();

            double ex = mood == MascotMood.Idle ? glance * 0.35 : 0;
            switch (mood)
            {
                case MascotMood.Idle:
                    DrawAgyEyes(3.9 + ex, 3.2, 6.3 + ex, 3.2, closed);
                    DrawIdleSparkle();
                    break;
                case MascotMood.Sleeping:
                    DrawAgyShutEyes(4.0, 4.3, 6.2, 4.3);
                    DrawZzz();
                    break;
                case MascotMood.Listening:
                    DrawAgyEyes(3.9, 3.1, 6.3, 3.1, false);
                    DrawWaves();
                    break;
                case MascotMood.Thinking:
                    DrawAgyThinkingFace();
                    DrawAtomicOrbits();
                    break;
                case MascotMood.Speaking:
                    DrawAgyEyes(3.9, 3.1, 6.3, 3.1, false);
                    DrawMouth(false);
                    break;
                case MascotMood.Searching:
                    double sx = Math.Round(Math.Sin(tick * 0.14)) * 0.35;
                    DrawAgyEyes(3.9 + sx, 3.2, 6.3 + sx, 3.2, false);
                    DrawMagnifier();
                    break;
                case MascotMood.Reading:
                    DrawAgyEyes(3.9, 3.1, 6.3, 3.1, false, shortEyes: true);
                    DrawBook(false);
                    break;
                case MascotMood.Working:
                    DrawAgyWorkingFace();
                    DrawLaptop(typing, false);
                    break;
                case MascotMood.Alert:
                    DrawAgyStartledEyes();
                    DrawAgyArmsUp();
                    DrawBang();
                    break;
                case MascotMood.Question:
                    DrawAgyConfusedFace();
                    DrawQuestion();
                    break;
                case MascotMood.Done:
                    DrawAgyHappyEyes();
                    DrawAgyArmsUp();
                    Dot(air, AgyShadowBrush, 2.5, 8.7, 6.0, 0.4);
                    DrawCelebrationConfetti();
                    break;
            }
        }

        // ---- Antigravity face & arm helpers (arch legs need no extra boots) ----

        Brush AgyEyeMain { get { return IsDarkAgy ? EyeWhite : EyeDark; } }
        Brush AgyArmLU { get { return IsDarkAgy ? DarkArmLight : AgyTealBrush; } }
        Brush AgyArmLL { get { return IsDarkAgy ? DarkArmMid : AgyBlueBrush; } }
        Brush AgyArmRU { get { return IsDarkAgy ? DarkArmLight : AgyVioletBrush; } }
        Brush AgyArmRL { get { return IsDarkAgy ? DarkArmMid : AgySkyBrush; } }

        void DrawAgyRestingArms()
        {
            Dot(gear, AgyArmLU, 1.5, 4.8, 0.5, 1.0);
            Dot(gear, AgyArmLL, 1.1, 5.4, 0.5, 0.5);
            Dot(gear, AgyArmRU, 9.0, 4.8, 0.5, 1.0);
            Dot(gear, AgyArmRL, 9.4, 5.4, 0.5, 0.5);
        }

        void DrawAgyArmsUp()
        {
            Dot(gear, AgyArmLU, 1.1, 3.7, 0.5, 1.0);
            Dot(gear, AgyArmLL, 1.6, 4.4, 0.5, 0.7);
            Dot(gear, AgyArmRL, 9.4, 3.7, 0.5, 1.0);
            Dot(gear, AgyArmRU, 8.9, 4.4, 0.5, 0.7);
        }

        void DrawAgyEyes(double lx, double ly, double rx, double ry, bool closed, bool shortEyes = false)
        {
            if (closed) { DrawAgyShutEyes(lx, ly + 0.4, rx, ry + 0.4); return; }
            double h = shortEyes ? 0.5 : 0.9;
            Dot(gear, AgyEyeMain, lx, ly, 0.85, h);
            Dot(gear, AgyEyeMain, rx, ry, 0.85, h);
            if (!IsDarkAgy)
            {
                Dot(gear, EyeWhite, lx + 0.4, ly, 0.4, 0.4);
                Dot(gear, EyeWhite, rx + 0.4, ry, 0.4, 0.4);
            }
            else
            {
                Dot(gear, EyeDark, lx + 0.45, ly + 0.35, 0.35, 0.35);
                Dot(gear, EyeDark, rx + 0.45, ry + 0.35, 0.35, 0.35);
            }
        }

        void DrawAgyShutEyes(double lx, double ly, double rx, double ry)
        {
            Dot(gear, AgyEyeMain, lx, ly, 0.9, 0.35);
            Dot(gear, AgyEyeMain, rx, ry, 0.9, 0.35);
        }

        void DrawAgyHappyEyes()
        {
            Dot(gear, AgyEyeMain, 3.7, 3.4, 0.4, 0.4); Dot(gear, AgyEyeMain, 4.1, 3.0, 0.5, 0.4); Dot(gear, AgyEyeMain, 4.6, 3.4, 0.4, 0.4);
            Dot(gear, AgyEyeMain, 6.0, 3.4, 0.4, 0.4); Dot(gear, AgyEyeMain, 6.4, 3.0, 0.5, 0.4); Dot(gear, AgyEyeMain, 6.9, 3.4, 0.4, 0.4);
        }

        void DrawAgyWorkingFace()
        {
            // Focused eyes glancing left toward the laptop + determined angled V brows
            Dot(gear, AgyEyeMain, 3.6, 3.4, 0.85, 0.75);
            Dot(gear, AgyEyeMain, 6.0, 3.4, 0.85, 0.75);
            if (!IsDarkAgy)
            {
                Dot(gear, EyeWhite, 3.6, 3.4, 0.4, 0.4);
                Dot(gear, EyeWhite, 6.0, 3.4, 0.4, 0.4);
            }
            else
            {
                Dot(gear, EyeDark, 3.6, 3.5, 0.35, 0.35);
                Dot(gear, EyeDark, 6.0, 3.5, 0.35, 0.35);
            }
            Dot(gear, AgyEyeMain, 3.3, 2.7, 0.75, 0.3);
            Dot(gear, AgyEyeMain, 4.0, 2.9, 0.55, 0.3);
            Dot(gear, AgyEyeMain, 5.8, 2.9, 0.55, 0.3);
            Dot(gear, AgyEyeMain, 6.3, 2.7, 0.75, 0.3);
        }

        void DrawAgyThinkingFace()
        {
            // Winking left eye + wide peeking white eye looking up-right inside compact capsule
            Dot(gear, AgyEyeMain, 3.7, 4.3, 0.9, 0.35);
            Dot(gear, EyeWhite, 6.0, 3.8, 1.3, 0.95);
            Dot(gear, EyeDark, 6.5, 3.9, 0.65, 0.65);
            Dot(gear, EyeWhite, 6.8, 3.9, 0.3, 0.3);
        }

        void DrawAgyStartledEyes()
        {
            Dot(gear, EyeWhite, 3.6, 2.9, 1.25, 1.25);
            Dot(gear, EyeDark, 3.95, 3.25, 0.55, 0.55);
            Dot(gear, EyeWhite, 6.1, 2.9, 1.25, 1.25);
            Dot(gear, EyeDark, 6.45, 3.25, 0.55, 0.55);
        }

        void DrawAgyConfusedFace()
        {
            // Normal left eye + oversized wide white O right eye
            Dot(gear, AgyEyeMain, 3.7, 3.2, 0.85, 0.85);
            if (!IsDarkAgy) Dot(gear, EyeWhite, 4.05, 3.2, 0.35, 0.35);
            Dot(gear, EyeWhite, 6.0, 2.8, 1.4, 1.4);
            Dot(gear, EyeDark, 6.45, 3.25, 0.55, 0.55);
            // Left arm on hip
            Dot(gear, AgyArmLL, 1.5, 4.8, 0.5, 0.5);
            Dot(gear, AgyArmLU, 1.1, 5.3, 0.5, 0.5);
            Dot(gear, AgyArmLL, 1.5, 5.8, 0.5, 0.5);
            // Right arm bent upward scratching head
            Dot(gear, AgyArmRU, 9.0, 4.7, 0.5, 0.6);
            Dot(gear, AgyArmRL, 9.5, 3.7, 0.5, 1.1);
            Dot(gear, AgyArmRL, 8.8, 3.3, 0.7, 0.5);
        }

        // ---- the scenes ----------------------------------------------------

        void DrawIdleSparkle()
        {
            int phase = tick % 24;
            if (phase >= 18) return;
            double sx = 9.8, sy = 1.0;
            Dot(air, phase < 8 ? SparkHot : EyeWhite, sx, sy, 0.5, 0.5);
            if (phase < 12)
            {
                Dot(air, Cloud, sx - 0.5, sy, 0.5, 0.5);
                Dot(air, Cloud, sx + 0.5, sy, 0.5, 0.5);
                Dot(air, Cloud, sx, sy - 0.5, 0.5, 0.5);
                Dot(air, Cloud, sx, sy + 0.5, 0.5, 0.5);
            }
        }

        // Antigravity Thinking: dual crossed orbital atomic rings around compact capsule
        void DrawAtomicOrbits()
        {
            double cx = 5.5, cy = 4.6, a = 5.4, b = 2.1;
            double[] tilts = { 0.50, -0.50 };
            for (int orb = 0; orb < 2; orb++)
            {
                double cosT = Math.Cos(tilts[orb]), sinT = Math.Sin(tilts[orb]);
                for (int i = 0; i < 34; i++)
                {
                    double th = i * Math.PI * 2.0 / 34.0;
                    double ox = a * Math.Cos(th), oy = b * Math.Sin(th);
                    double rx = cx + ox * cosT - oy * sinT;
                    double ry = cy + ox * sinT + oy * cosT;
                    bool inFront = oy > 0;
                    Dot(inFront ? gear : air, inFront ? Cloud : AgyOrbitDim, rx, ry, 0.42, 0.42);
                }
                double eth = (tick * 0.24 + orb * Math.PI) % (Math.PI * 2.0);
                double ex = a * Math.Cos(eth), ey = b * Math.Sin(eth);
                double pxE = cx + ex * cosT - ey * sinT;
                double pyE = cy + ex * sinT + ey * cosT;
                Dot(air, orb == 0 ? GlassLit : EyeWhite, pxE - 0.3, pyE - 0.3, 0.85, 0.85);
            }
            Dot(air, SparkHot, 10.2, 7.6, 0.45, 0.45);
            Dot(air, Spark, 9.75, 7.6, 0.45, 0.45); Dot(air, Spark, 10.65, 7.6, 0.45, 0.45);
            Dot(air, Spark, 10.2, 7.15, 0.45, 0.45); Dot(air, Spark, 10.2, 8.05, 0.45, 0.45);
        }

        void DrawCelebrationConfetti()
        {
            double liftA = tick % 8 < 4 ? -0.3 : 0.2;
            double liftB = tick % 8 < 4 ? 0.2 : -0.3;
            Dot(air, AgyCoralBrush, -0.2, 1.0 + liftA, 0.45, 0.9);
            Dot(air, AgyCoralBrush, 0.25, 1.45 + liftA, 0.45, 0.45);
            Dot(air, AgyEmeraldBrush, 0.8, -1.2 + liftB, 1.1, 0.38);
            Dot(air, AgyEmeraldBrush, 1.15, -1.55 + liftB, 0.38, 1.1);
            Dot(air, AgyGoldBrush, 2.8, -2.1 + liftA, 0.45, 0.45);
            Dot(air, AgyGoldBrush, 3.25, -1.65 + liftA, 0.45, 0.45);
            Dot(air, GlassLit, 5.4, -2.3 + liftB, 0.55, 0.55);
            Dot(air, AgyBlueBrush, 7.4, -1.7 + liftB, 0.45, 0.45);
            Dot(air, AgyBlueBrush, 7.85, -2.15 + liftB, 0.45, 0.45);
            Dot(air, AgyGoldBrush, 9.2, -1.0 + liftA, 0.95, 0.38);
            Dot(air, AgyGoldBrush, 9.5, -1.3 + liftA, 0.38, 0.95);
            Dot(air, AgyCoralBrush, 10.6, 0.6 + liftB, 0.45, 0.85);
            Dot(air, AgyCoralBrush, 11.05, 1.05 + liftB, 0.45, 0.45);
        }

        void DrawClouds()
        {
            int t = tick % 40;
            if (t >= 2) Dot(air, VisorCyan, 11, 0, 0.8, 0.8);
            if (t >= 8) Dot(air, t >= 16 ? CloudDim : VisorGleam, 12.5, -1, 1, 1);
            if (t < 14) return;
            int drift = (tick / 10) % 2;
            Shape(air, t < 18 ? CloudDim : AccentBlue, 8 + drift, -4,
                "..###..",
                "#######",
                ".#####.");
        }

        void DrawLaptop(bool typing, bool astronaut)
        {
            double ox = astronaut ? -6.0 : -5.5;
            Dot(air, astronaut ? SteelDark : Steel, ox, 1.8, 5.5, 6.2);
            Dot(air, astronaut ? Glass : ScreenGlow, ox + 0.9, 2.5, 3.7, 4.5);
            Dot(air, SteelDark, ox, 8.0, astronaut ? 9.0 : 7.2, 0.9);

            int written = tick / 5;
            Brush[] colors = astronaut
                ? new[] { GlassLit, Blue, Spark, VisorGleam }
                : new[] { AgyBlueBrush, AgyCoralBrush, AgyEmeraldBrush, AgyGoldBrush };
            for (int row = 0; row < 4; row++)
            {
                int line = written - 3 + row;
                if (line < 0) continue;
                int seed = line * 7 + 3;
                int indent = seed % 3 == 0 ? 1 : 0;
                double width = Math.Min(1 + seed % 3.5, 3.5 - indent);
                if (row == 3 && typing) width = Math.Min(width, 1 + tick % 4 % Math.Max(1, (int)width));
                Dot(air, colors[seed % colors.Length], ox + 1.0 + indent * 0.8, 2.8 + row * 0.95, width, 0.45);
            }
            if (typing && tick % 8 < 4) Dot(air, GlassLit, ox + 1.2, 6.3, 0.45, 0.45);

            if (!astronaut && typing)
            {
                Dot(air, tick % 6 < 3 ? AgyGoldBrush : AgyCoralBrush, ox + 3.8, 0.4 - (tick % 4) * 0.3, 0.45, 0.45);
                Dot(air, AgyCoralBrush, ox + 4.7, -0.2 + (tick % 4) * 0.2, 0.45, 0.45);
            }

            int tap = tick / 2 % 2;
            double ax = astronaut ? 0.0 : 0.4;
            Brush sleeve = astronaut ? SuitWhite : AgyTealBrush;
            Brush hand = astronaut ? SuitDark : AgyBlueBrush;
            Dot(air, sleeve, ax, 5.0, 2.0, 0.9);
            Dot(air, hand, ax, 5.9, 0.9, typing && tap == 0 ? 1.8 : 0.9);
            Dot(air, hand, ax + 1.0, 5.9, 0.9, typing && tap == 1 ? 1.8 : 0.9);
        }

        void DrawMagnifier()
        {
            double baseX = StyleName == AstronautStyle ? 5.0 : 3.5;
            double gx = baseX + Math.Round(Math.Sin(tick * 0.14) * (StyleName == AstronautStyle ? 5 : 4));
            Shape(air, VisorCyan, gx, -3.6,
                ".###.",
                "#...#",
                "#...#",
                ".###.");
            Dot(air, AccentBlue, gx + 4, 0.4);
            Dot(air, AccentBlue, gx + 5, 1.4);
            if (tick % 8 < 4) Dot(air, VisorGleam, gx + 2, -2.1, 1, 1);
        }

        void DrawBook(bool astronaut)
        {
            double bx = astronaut ? 2.0 : 0.5;
            Dot(gear, Paper, bx, 4.3, 5, 3);
            Dot(gear, Paper, bx + 5, 4.3, 5, 3);
            Dot(gear, AccentBlue, bx + 4.75, 4.3, 0.5, 3);
            Brush line1 = astronaut ? VisorCyan : AgyGoldBrush;
            Brush line2 = astronaut ? Blue : AgyEmeraldBrush;
            for (int line = 0; line < 2; line++)
            {
                Dot(gear, line1, bx + 1, 5.0 + line, 3, 0.4);
                Dot(gear, line2, bx + 6, 5.0 + line, 3, 0.4);
            }
            if (tick % 50 < 5) Dot(gear, VisorGleam, bx + 2 + tick % 50, 3.9, 1, 3.4);
        }

        void DrawWaves()
        {
            int t = tick / 3 % 3;
            double rightStart = StyleName == AstronautStyle ? 14.0 : 11.2;
            for (int i = 0; i <= t; i++)
            {
                double h = 3.8 - i * 0.9;
                double top = 4.5 - h / 2;
                Dot(air, i == t ? VisorCyan : AccentBlue, -1.2 - i * 1.15, top, 0.8, h);
                Dot(air, i == t ? VisorCyan : AccentBlue, rightStart + i * 1.15, top, 0.8, h);
            }
        }

        void DrawMouth(bool astronaut)
        {
            double open = tick % 4 < 2 ? 0.9 : 0.4;
            double mx = astronaut ? 6.0 : 4.7;
            Dot(gear, astronaut ? VisorCyan : EyeDark, mx, 4.4, 1.6, open);
            double pxStart = astronaut ? 14.5 : 11.4;
            int t = tick / 3 % 4;
            if (t >= 1) Dot(air, VisorGleam, pxStart, 4);
            if (t >= 2) Dot(air, VisorCyan, pxStart + 1.3, 3);
            if (t >= 3) Dot(air, Blue, pxStart + 2.6, 2);
        }

        void DrawZzz()
        {
            double zx = StyleName == AstronautStyle ? 12.0 : 9.4;
            int t = tick / 10 % 4;
            if (t >= 1) Shape(air, CloudDim, zx, -2, "###", "..#", ".#.", "###");
            if (t >= 2) Shape(air, VisorCyan, zx + 3.4, -4, "####", "..#.", ".#..", "####");
        }

        void DrawBang()
        {
            double bx = CenterX - 0.5;
            if (tick % 10 < 2) return;
            Dot(air, Amber, bx, -3.2, 1, 2.5);
            Dot(air, Amber, bx, -0.3, 1, 0.9);
        }

        void DrawQuestion()
        {
            double qx = CenterX - 1.5;
            if (tick % 16 < 2) return;
            Shape(air, VisorCyan, qx, -3.2,
                ".##.",
                "...#",
                "..#.");
            Dot(air, VisorCyan, qx + 2, 0.1);
        }

        void DrawSparkles()
        {
            foreach (var star in new[] { new double[] { -2, 0, 0 }, new double[] { 15, 1, 5 }, new double[] { 12, -3, 10 } })
            {
                int t = (tick + (int)star[2]) % 15;
                double sx = star[0], sy = star[1];
                if (t < 5) Dot(air, VisorCyan, sx, sy);
                else if (t < 10)
                {
                    Dot(air, SparkHot, sx, sy);
                    Dot(air, VisorCyan, sx - 1, sy); Dot(air, VisorCyan, sx + 1, sy);
                    Dot(air, AccentBlue, sx, sy - 1); Dot(air, AccentBlue, sx, sy + 1);
                }
            }
        }

        static Brush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
