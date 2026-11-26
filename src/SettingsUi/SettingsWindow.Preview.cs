using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AgyDock
{
    // The little picture of the notch on the Notch page of the settings.
    partial class SettingsWindow
    {
        // ---- notch preview ---------------------------------------------------

        // A small screen with the notch drawn where it will sit, in the chosen style.
        FrameworkElement PreviewCard()
        {
            var screen = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderBrush = p.Line,
                BorderThickness = new Thickness(1),
                Background = new LinearGradientBrush(p.ScreenTop, p.ScreenBottom, 90),
                Child = preview,
                ClipToBounds = true,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            previewNotch.Background = Theme.Black;
            preview.Children.Add(previewNotch);
            var stand = new Border { Width = 46, Height = 6, Background = p.Line, CornerRadius = new CornerRadius(0, 0, 3, 3), HorizontalAlignment = HorizontalAlignment.Center };
            var art = new StackPanel { Children = { screen, stand }, HorizontalAlignment = HorizontalAlignment.Left };
            stand.Margin = new Thickness(89, 0, 0, 0);
            stand.HorizontalAlignment = HorizontalAlignment.Left;

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24, 0, 0, 0) };
            text.Children.Add(new TextBlock { Text = "Preview", FontWeight = FontWeights.SemiBold, Foreground = p.Text, Margin = new Thickness(0, 0, 0, 4) });
            text.Children.Add(new TextBlock { Text = "Where the notch sits and how big it is. It follows the style, edge and position below.", Foreground = p.Sub, FontSize = 12, TextWrapping = TextWrapping.Wrap });

            var grid = new Grid { Margin = new Thickness(18) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(text, 1);
            grid.Children.Add(art);
            grid.Children.Add(text);
            return new Border { Background = p.Card, BorderBrush = p.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Child = grid, Margin = new Thickness(0, 0, 0, 16) };
        }

        FrameworkElement MascotSwitcher()
        {
            var stack = new StackPanel { Margin = new Thickness(18) };
            stack.Children.Add(new TextBlock { Text = "Mascot", FontWeight = FontWeights.SemiBold, Foreground = p.Text, Margin = new Thickness(0, 0, 0, 3) });
            stack.Children.Add(new TextBlock { Text = "Choose your companion in the notch, sidebar, and system tray.", Foreground = p.Sub, FontSize = 12, Margin = new Thickness(0, 0, 0, 12) });

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var cards = new List<Action>();
            cards.Add(MakeMascotTile(row, 0, Mascot.AntigravityStyle, "Antigravity", "Official colors", cards));
            cards.Add(MakeMascotTile(row, 2, Mascot.AntigravityDarkStyle, "Dark Remake", "Monochrome arch", cards));
            cards.Add(MakeMascotTile(row, 4, Mascot.AstronautStyle, "Astronaut", "Helmet explorer", cards));
            foreach (var refresh in cards) refresh();

            stack.Children.Add(row);
            return new Border { Background = p.Card, BorderBrush = p.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Child = stack, Margin = new Thickness(0, 0, 0, 16) };
        }

        Action MakeMascotTile(Grid parent, int col, string style, string title, string sub, List<Action> refreshAll)
        {
            var previewMascot = new Mascot(3.0, style)
            {
                Mood = MascotMood.Idle,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 14, 0),
            };
            var badge = new TextBlock
            {
                Text = "Active",
                Foreground = p.Clay,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock { Text = title, Foreground = p.Text, FontWeight = FontWeights.SemiBold, FontSize = 13 });
            titleRow.Children.Add(badge);

            var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            labels.Children.Add(titleRow);
            labels.Children.Add(new TextBlock { Text = sub, Foreground = p.Sub, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0) });

            var inner = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 10, 12, 10) };
            inner.Children.Add(previewMascot);
            inner.Children.Add(labels);

            var tile = new Border
            {
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1.5),
                Cursor = Cursors.Hand,
                Child = inner,
            };
            System.Windows.Automation.AutomationProperties.SetName(tile, title);

            Action sync = () =>
            {
                bool active = Mascot.NormalizeStyle(s.Mascot) == style;
                tile.Background = active ? p.Glow : (tile.IsMouseOver ? p.RaisedHover : p.Raised);
                tile.BorderBrush = active ? p.Clay : p.Line;
                badge.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            };
            tile.MouseEnter += (a, b) => sync();
            tile.MouseLeave += (a, b) => sync();
            tile.MouseLeftButtonUp += (a, b) =>
            {
                if (Mascot.NormalizeStyle(s.Mascot) == style) return;
                s.Mascot = style;
                if (brandMascot != null) brandMascot.SetStyle(style);
                foreach (var r in refreshAll) r();
                Changed();
            };

            Grid.SetColumn(tile, col);
            parent.Children.Add(tile);
            return sync;
        }

        void UpdatePreview()
        {
            // Sizes are the real notch's, scaled to a 224 px wide screen.
            double along, across;
            switch (s.Style)
            {
                case "compact": along = 36; across = 7; break;
                case "line": along = 26; across = 2.5; break;
                case "dot": along = 6; across = 6; break;
                default: along = 30; across = 11; break;
            }
            bool vertical = s.Edge == "left" || s.Edge == "right";
            double w = vertical ? across : along, h = vertical ? along : across;
            double W = preview.Width, H = preview.Height, t = Math.Max(0, Math.Min(1, s.EdgeOffset));
            double x, y;
            if (vertical) { y = (H - h) * t; x = s.Edge == "left" ? 0 : W - w; }
            else { x = (W - w) * t; y = s.Edge == "top" ? 0 : H - h; }
            previewNotch.Width = w;
            previewNotch.Height = h;
            double r = Math.Min(w, h) / 2;
            switch (s.Edge)
            {
                case "bottom": previewNotch.CornerRadius = new CornerRadius(r, r, 0, 0); break;
                case "left": previewNotch.CornerRadius = new CornerRadius(0, r, r, 0); break;
                case "right": previewNotch.CornerRadius = new CornerRadius(r, 0, 0, r); break;
                default: previewNotch.CornerRadius = new CornerRadius(0, 0, r, r); break;
            }
            if (s.Style == "dot") { previewNotch.CornerRadius = new CornerRadius(3); x = vertical ? (s.Edge == "left" ? 3 : W - w - 3) : x; y = vertical ? y : (s.Edge == "top" ? 3 : H - h - 3); }
            Canvas.SetLeft(previewNotch, x);
            Canvas.SetTop(previewNotch, y);
        }
    }
}
