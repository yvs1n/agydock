using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AgyDock
{
    // Antigravity Design System — Direct match for Google Antigravity Desktop
    // Neutral Dark Obsidian & Deep Graphite architecture with crisp silver typography
    // and Google Antigravity / Gemini Blue & Electric Cyan accents.
    static class Theme
    {
        // Surfaces (sampled directly from Google Antigravity Desktop)
        public static readonly Brush Black = Frozen(0x07, 0x07, 0x09);       // Deepest canvas void (#070709)
        public static readonly Brush Raised = Frozen(0x15, 0x15, 0x1B);      // Floating omnibar / card shell (#15151B)
        public static readonly Brush Chip = Frozen(0x20, 0x20, 0x26);        // Neutral dark graphite chip (#202026)
        public static readonly Brush ChipHover = Frozen(0x28, 0x28, 0x32);   // Elevated chip hover (#282832)

        // Hairline Borders (1px precision, no muddy shadows)
        public static readonly Brush Line = Frozen(0x14, 0xFF, 0xFF, 0xFF);  // rgba(255,255,255, 0.08)
        public static readonly Brush LineSubtle = Frozen(0x22, 0xFF, 0xFF, 0xFF); // rgba(255,255,255, 0.13)

        // Typography (Crisp Silver & White hierarchy)
        public static readonly Brush Text = Frozen(0xF4, 0xF4, 0xF6);        // Primary crisp white (#F4F4F6)
        public static readonly Brush Dim = Frozen(0x9E, 0x9E, 0xA8);         // Secondary cool silver (#9E9EA8)
        public static readonly Brush Idle = Frozen(0x5E, 0x5E, 0x68);        // Muted metadata & timestamps (#5E5E68)
        public static readonly Brush Ghost = Frozen(0x42, 0x42, 0x4C);       // Disabled & subtle stroke (#42424C)

        // Accents (Official Google Antigravity / Gemini Palette)
        public static readonly Brush Accent = Frozen(0x4E, 0x88, 0xFF);      // Google Antigravity / Gemini Blue (#4E88FF)
        public static readonly Brush AccentHover = Frozen(0x6B, 0x9E, 0xFF); // Accent hover state (#6B9EFF)
        public static readonly Brush Glow = Frozen(0x38, 0x4E, 0x88, 0xFF);  // Soft accent halo rgba(78,136,255,0.22)
        public static readonly Brush Clay = Accent;                          // Alias for backwards compatibility
        public static readonly Brush Violet = Accent;                        // Mapped to Antigravity Accent
        public static readonly Brush Cyan = Frozen(0x00, 0xD2, 0xFF);        // Electric Quantum Cyan (#00D2FF)
        public static readonly Brush Blue = Frozen(0x38, 0xBD, 0xF8);        // Celestial Cyan (#38BDF8)
        public static readonly Brush Green = Frozen(0x10, 0xB9, 0x81);       // Quantum emerald (#10B981)
        public static readonly Brush Amber = Frozen(0xF5, 0x9E, 0x0B);       // Warning / permission amber (#F59E0B)
        public static readonly Brush Red = Frozen(0xEF, 0x44, 0x44);         // Vibrant danger / error red (#EF4444)

        // Typography
        public static readonly FontFamily Font = new FontFamily("Google Sans Text, Inter, Segoe UI Variable Text, Segoe UI, sans-serif");
        public static readonly FontFamily Mono = new FontFamily("JetBrains Mono, Geist Mono, Cascadia Code, Consolas, monospace");
        public static readonly FontFamily Symbols = new FontFamily("Segoe UI Symbol, Segoe UI Emoji");
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        // Motion & Timing (Linear/WWDC standard: 220ms snappy entrance, 140ms exit)
        public static readonly IEasingFunction EaseEnter = FrozenEase(new ExponentialEase { Exponent = 5, EasingMode = EasingMode.EaseOut });
        public static readonly IEasingFunction EaseExit = FrozenEase(new CubicEase { EasingMode = EasingMode.EaseIn });
        public const int EnterMs = 220;
        public const int ExitMs = 140;

        static Brush Frozen(byte r, byte g, byte b) { return Frozen(0xFF, r, g, b); }

        static Brush Frozen(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        static IEasingFunction FrozenEase(EasingFunctionBase e) { e.Freeze(); return e; }
    }
}
