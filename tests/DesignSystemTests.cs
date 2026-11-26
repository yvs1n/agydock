using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media;

namespace AgyDock.Tests
{
    // The Antigravity Design System is what the UI is painted with (matching Google Antigravity Desktop).
    static class DesignSystemTests
    {
        static Palette Make(bool dark)
        {
            var ctor = typeof(Palette).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(bool) }, null);
            return (Palette)ctor.Invoke(new object[] { dark });
        }

        static string Hex(Brush b) { return ((SolidColorBrush)b).Color.ToString(); }

        public static void The_settings_styles_parse_in_light_and_dark()
        {
            Exception error = null;
            var t = new Thread(() =>
            {
                try
                {
                    foreach (bool dark in new[] { true, false })
                    {
                        ResourceDictionary d = Make(dark).Styles();
                        Check.That(d.Contains("Primary") && d.Contains("Nav") && d.Contains("Toggle") && d.Contains("Glow"), "styles " + (dark ? "dark" : "light"));
                    }
                }
                catch (Exception e) { error = e; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start(); t.Join();
            Check.That(error == null, "styles parse: " + (error == null ? "" : error.Message));
        }

        public static void The_palettes_use_the_ads_tokens()
        {
            var dark = Make(true);
            Check.That(Hex(dark.Bg) == "#FF070709", "dark canvas void");
            Check.That(Hex(dark.Side) == "#FF111114", "dark sidebar");
            Check.That(Hex(dark.Card) == "#FF15151B", "dark omnibar card");
            Check.That(Hex(dark.Text) == "#FFF4F4F6", "dark crisp text");
            Check.That(Hex(dark.Clay) == "#FF4E88FF", "dark Antigravity blue accent");
            Check.That(Hex(dark.Line) == "#14FFFFFF", "dark hairline");
            var light = Make(false);
            Check.That(Hex(light.Bg) == "#FFF8FAFC", "light canvas");
            Check.That(Hex(light.Text) == "#FF0F172A", "light text");
            Check.That(Hex(light.Clay) == "#FF3B82F6", "light accent");
        }

        public static void The_notch_uses_the_ads_dark_tokens()
        {
            Check.That(Hex(Theme.Black) == "#FF070709", "canvas void");
            Check.That(Hex(Theme.Accent) == "#FF4E88FF", "Antigravity blue accent");
            Check.That(Hex(Theme.Cyan) == "#FF00D2FF", "quantum cyan");
            Check.That(Hex(Theme.Green) == "#FF10B981", "success");
            Check.That(Hex(Theme.Amber) == "#FFF59E0B", "warning");
            Check.That(Hex(Theme.Red) == "#FFEF4444", "danger");
            Check.That(Theme.EnterMs <= 250 && Theme.ExitMs < Theme.EnterMs, "motion durations");
        }

        public static void Mascot_switches_styles_and_renders_all_moods()
        {
            Exception error = null;
            var t = new Thread(() =>
            {
                try
                {
                    var m = new Mascot(3.0);
                    Check.Equal(Mascot.AntigravityStyle, m.StyleName);
                    foreach (MascotMood mood in Enum.GetValues(typeof(MascotMood)))
                    {
                        m.Mood = mood;
                        m.Snap(57);
                    }
                    m.SetStyle(Mascot.AstronautStyle);
                    Check.Equal(Mascot.AstronautStyle, m.StyleName);
                    foreach (MascotMood mood in Enum.GetValues(typeof(MascotMood)))
                    {
                        m.Mood = mood;
                        m.Snap(57);
                    }
                    m.SetStyle("unknown");
                    Check.Equal(Mascot.AntigravityStyle, m.StyleName);
                }
                catch (Exception e) { error = e; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start(); t.Join();
            Check.That(error == null, "mascot render: " + (error == null ? "" : error.Message));
        }
    }
}
