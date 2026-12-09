using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Arca
{
    /// <summary>Peças de interface montadas em código (ícones, textos, cartões, etiquetas).</summary>
    public static class Ui
    {
        public static readonly Dictionary<string, string> Glyphs = new()
        {
            ["id"] = "M4.5,4.5 H15.5 A2,2 0 0 1 17.5,6.5 V13.5 A2,2 0 0 1 15.5,15.5 H4.5 A2,2 0 0 1 2.5,13.5 V6.5 A2,2 0 0 1 4.5,4.5 Z M5.2,9 a1.8,1.8 0 1 0 3.6,0 a1.8,1.8 0 1 0 -3.6,0 M4.6,13 C5.1,11.7 5.9,11.1 7,11.1 S8.9,11.7 9.4,13 M11.5,8.5 H15 M11.5,11.5 H14",
            ["casa"] = "M3,9.5 L10,3.5 L17,9.5 M5,8 V16.5 H15 V8 M8.5,16.5 V12.5 H11.5 V16.5",
            ["boleto"] = "M4,4.5 H16 A1.5,1.5 0 0 1 17.5,6 V14 A1.5,1.5 0 0 1 16,15.5 H4 A1.5,1.5 0 0 1 2.5,14 V6 A1.5,1.5 0 0 1 4,4.5 Z M5.5,7.5 V12.5 M7.5,7.5 V12.5 M9,7.5 V12.5 M11,7.5 V12.5 M13,7.5 V12.5 M14.5,7.5 V12.5",
            ["nota"] = "M5,2.5 H15 V17.5 L13,16.2 L11.4,17.5 L10,16.2 L8.5,17.5 L7,16.2 L5,17.5 Z M7.5,6.5 H12.5 M7.5,9.5 H12.5 M7.5,12.5 H10.5",
            ["contrato"] = "M5,17.5 V2.5 H12 L15.5,6 V11.5 M12,2.5 V6 H15.5 M5,17.5 H10 M12.5,17.5 L16.5,13.5 L17.8,14.8 L13.8,18.8 H12.5 Z M7.5,9 H12.5 M7.5,12 H10.5",
            ["escritura"] = "M4,3 H16 V12 H11.4 M9,12 H4 Z M7,6.5 H13 M7,9 H11 M11,13.5 a2.5,2.5 0 1 0 5,0 a2.5,2.5 0 1 0 -5,0 M12.3,15.6 L11.5,18 L13.5,17 L15.5,18 L14.7,15.6",
            ["garantia"] = "M10,2.5 L16,4.8 V9.5 C16,13.3 13.4,15.9 10,17.5 C6.6,15.9 4,13.3 4,9.5 V4.8 Z M7.3,10 L9.3,12 L12.9,8.2",
            ["saude"] = "M10,16.5 C10,16.5 3.5,12.7 3.5,8.2 A3.6,3.6 0 0 1 10,6 A3.6,3.6 0 0 1 16.5,8.2 C16.5,12.7 10,16.5 10,16.5 Z M6.5,10.5 H8.5 L9.5,8.5 L11,12 L12,10.5 H13.5",
            ["carro"] = "M3.5,13.5 V10 L5.3,5.8 A1.5,1.5 0 0 1 6.7,5 H13.3 A1.5,1.5 0 0 1 14.7,5.8 L16.5,10 V13.5 Z M3.5,13.5 V15.5 H6 V13.5 M14,13.5 V15.5 H16.5 V13.5 M3.5,10 H16.5",
            ["trabalho"] = "M3,7 H17 V16 H3 Z M7.5,7 V5 H12.5 V7 M3,11 H17",
            ["outro"] = "M5,2.5 H12 L15.5,6 V17.5 H5 Z M12,2.5 V6 H15.5",
            ["pasta"] = "M2.5,5.5 A1.5,1.5 0 0 1 4,4 H8 L9.6,5.8 H16 A1.5,1.5 0 0 1 17.5,7.3 V15 A1.5,1.5 0 0 1 16,16.5 H4 A1.5,1.5 0 0 1 2.5,15 Z",
            ["pessoa"] = "M6.8,7 a3.2,3.2 0 1 0 6.4,0 a3.2,3.2 0 1 0 -6.4,0 M4,17 C4.8,13.8 7,12.2 10,12.2 S15.2,13.8 16,17",
            ["tudo"] = "M3,3 H9 V9 H3 Z M11,3 H17 V9 H11 Z M3,11 H9 V17 H3 Z M11,11 H17 V17 H11 Z",
            ["sino"] = "M5,13.5 V9 A5,5 0 0 1 15,9 V13.5 L16.5,15 H3.5 Z M8.3,17 A1.8,1.8 0 0 0 11.7,17",
            ["zip"] = "M6,2.5 H14 A2,2 0 0 1 16,4.5 V15.5 A2,2 0 0 1 14,17.5 H6 A2,2 0 0 1 4,15.5 V4.5 A2,2 0 0 1 6,2.5 Z M10,2.5 V4.5 H11.5 V6.5 H10 V8.5 H11.5 V10.5 H10 M8.5,11.5 H11.5 V14.5 H8.5 Z",
            ["engrenagem"] = "M7.4,10 a2.6,2.6 0 1 0 5.2,0 a2.6,2.6 0 1 0 -5.2,0 M10,2.5 V4.5 M10,15.5 V17.5 M2.5,10 H4.5 M15.5,10 H17.5 M4.7,4.7 L6.1,6.1 M13.9,13.9 L15.3,15.3 M4.7,15.3 L6.1,13.9 M13.9,6.1 L15.3,4.7",
            ["cadeado"] = "M6.3,9 H13.7 A1.8,1.8 0 0 1 15.5,10.8 V15.2 A1.8,1.8 0 0 1 13.7,17 H6.3 A1.8,1.8 0 0 1 4.5,15.2 V10.8 A1.8,1.8 0 0 1 6.3,9 Z M7,9 V6.5 A3,3 0 0 1 13,6.5 V9",
            ["busca"] = "M3,8.5 a5.5,5.5 0 1 0 11,0 a5.5,5.5 0 1 0 -11,0 M13,13 L17.5,17.5",
            ["mais"] = "M10,4 V16 M4,10 H16",
            ["abrir"] = "M11,3.5 H16.5 V9 M16.3,3.7 L9,11 M14,12 V15.5 A1,1 0 0 1 13,16.5 H4.5 A1,1 0 0 1 3.5,15.5 V7 A1,1 0 0 1 4.5,6 H8",
            ["mover"] = "M2.5,5.5 A1.5,1.5 0 0 1 4,4 H8 L9.6,5.8 H16 A1.5,1.5 0 0 1 17.5,7.3 V15 A1.5,1.5 0 0 1 16,16.5 H4 A1.5,1.5 0 0 1 2.5,15 Z M8,11 H13 M11,9 L13,11 L11,13",
            ["reticencias"] = "M4,10 h1 M9.5,10 h1 M15,10 h1",
            ["baixo"] = "M5,7.5 L10,12.5 L15,7.5",
            ["direita"] = "M7.5,5 L12.5,10 L7.5,15",
            ["esquerda"] = "M12.5,5 L7.5,10 L12.5,15",
            ["lixeira"] = "M4,6 H16 M8,6 V4 H12 V6 M6,6 L6.8,16.5 H13.2 L14,6",
            ["fechar"] = "M5.5,5.5 L14.5,14.5 M14.5,5.5 L5.5,14.5",
            ["minimizar"] = "M5,10 H15",
            ["maximizar"] = "M5.5,5.5 H14.5 V14.5 H5.5 Z",
            ["restaurar"] = "M5.5,7.5 H12.5 V14.5 H5.5 Z M7.5,7.5 V5.5 H14.5 V12.5 H12.5",
            ["lapis"] = "M13.5,3.5 L16.5,6.5 L7,16 H4 V13 Z",
            ["calendario"] = "M5,4.5 H15 A2,2 0 0 1 17,6.5 V15 A2,2 0 0 1 15,17 H5 A2,2 0 0 1 3,15 V6.5 A2,2 0 0 1 5,4.5 Z M3,8.5 H17 M7,2.8 V6.2 M13,2.8 V6.2",
            ["sinoOff"] = "M5,13.5 V9 A5,5 0 0 1 13.6,5.6 M15,9 V13.5 L16.5,15 H6 M3,3 L17,17 M8.3,17 A1.8,1.8 0 0 0 11.7,17",
            ["exportar"] = "M10,3 V12.5 M6.5,9 L10,12.5 L13.5,9 M4,14.5 V16.5 H16 V14.5",
            ["notas"] = "M5,2.5 H15 V17.5 H5 Z M7.5,6.5 H12.5 M7.5,9.5 H12.5 M7.5,12.5 H10.5",
            ["livro"] = "M3.5,4.5 H8.5 A1.5,1.5 0 0 1 10,6 V16.5 A1.5,1.5 0 0 0 8.5,15 H3.5 Z M16.5,4.5 H11.5 A1.5,1.5 0 0 0 10,6 V16.5 A1.5,1.5 0 0 1 11.5,15 H16.5 Z",
            ["aviao"] = "M2.5,10.5 L17.5,4.5 L12.5,17 L10,12 Z M10,12 L17.5,4.5",
            ["cima"] = "M5,12.5 L10,7.5 L15,12.5",
            ["voltar"] = "M7.5,4.5 L4,8 L7.5,11.5 M4,8 H12 A4,4 0 0 1 12,16 H8",
            ["check"] = "M4.5,10.5 L8.2,14 L15.5,6.5",
        };

        public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily Display = new("Segoe UI Variable Display, Segoe UI");

        public static Brush B(string hex) { var b = (SolidColorBrush)new BrushConverter().ConvertFrom(hex); b.Freeze(); return b; }
        public static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        public static Brush Alpha(string hex, byte a) { var c = C(hex); var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B)); b.Freeze(); return b; }

        public static FrameworkElement Glyph(string name, string color = "#D0D0D0", double size = 16, double stroke = 1.4)
        {
            var p = new Path
            {
                Data = Geometry.Parse(Glyphs.TryGetValue(name, out var g) ? g : Glyphs["outro"]),
                Stroke = B(color), StrokeThickness = stroke, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, Width = 20, Height = 20
            };
            return new Viewbox { Width = size, Height = size, Child = new Canvas { Width = 20, Height = 20, Children = { p } }, VerticalAlignment = VerticalAlignment.Center };
        }

        /// <summary>Quadradinho colorido pelo tipo do documento.</summary>
        public static FrameworkElement Tile(string glyph, string color, double size = 36)
        {
            return new Border
            {
                Width = size, Height = size, CornerRadius = new CornerRadius(6),
                Background = Alpha(color, 0x22), BorderBrush = Alpha(color, 0x48), BorderThickness = new Thickness(1),
                Child = Glyph(glyph, color, size * 0.5, 1.5), VerticalAlignment = VerticalAlignment.Center
            };
        }

        public static FrameworkElement KindTile(string kind, double size = 36) { var k = Catalog.Kind(kind); return Tile(k.Glyph, k.Color, size); }
        public static FrameworkElement CategoryTile(string cat, double size = 36) { var c = Catalog.Category(cat); return Tile(c.Glyph, c.Color, size); }

        public static TextBlock T(string text, double size = 13, string color = "#F2F2F2", FontWeight? weight = null)
        {
            return new TextBlock
            {
                Text = text, FontSize = size, Foreground = B(color), FontWeight = weight ?? FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
            };
        }

        public static TextBlock Title(string text, double size = 22) =>
            new() { Text = text, FontSize = size, FontWeight = FontWeights.SemiBold, FontFamily = Display, Foreground = B("#F2F2F2"), TextTrimming = TextTrimming.CharacterEllipsis };

        public static TextBlock Muted(string text, double size = 12) { var t = T(text, size, "#A8A8A8"); return t; }

        public static Border Badge(string text, string color) => new()
        {
            CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 1, 8, 2), Background = Alpha(color, 0x22),
            BorderBrush = Alpha(color, 0x55), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = text, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = B(color) }
        };

        public static Border Card(UIElement child, Thickness? pad = null) => new()
        {
            CornerRadius = new CornerRadius(6), Background = B("#0DFFFFFF"), BorderBrush = B("#16FFFFFF"), BorderThickness = new Thickness(1),
            Padding = pad ?? new Thickness(14, 12, 14, 12), Child = child
        };

        public static Button Button(string text, string glyph = null, bool accent = false, RoutedEventHandler click = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            if (glyph != null) sp.Children.Add(new ContentControl { Content = Glyph(glyph, accent ? "#000000" : "#D0D0D0", 14), Margin = new Thickness(0, 0, 8, 0) });
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            var b = new Button { Content = sp, Style = (Style)Application.Current.Resources[accent ? "AccentBtn" : "Btn"] };
            if (click != null) b.Click += click;
            return b;
        }

        public static Button IconButton(string glyph, string tip, RoutedEventHandler click)
        {
            var b = new Button { Content = Glyph(glyph, "#D0D0D0", 15), Style = (Style)Application.Current.Resources["IconBtn"], ToolTip = tip };
            if (click != null) b.Click += click;
            return b;
        }

        public static Ellipse Dot() => new() { Width = 3, Height = 3, Fill = B("#7A7A7A"), Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };

        public static Image Logo(double size)
        {
            var img = new Image { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
            try { img.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/arca.png")); } catch { }
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }

        public static MenuItem Item(string header, string glyph, Action click, string color = "#D0D0D0")
        {
            var mi = new MenuItem { Header = header, Icon = glyph == null ? null : Glyph(glyph, color, 15) };
            mi.Click += (_, __) => click();
            return mi;
        }

        /// <summary>Entra subindo e aparecendo, rápido, no ritmo do Windows 11.</summary>
        public static void Enter(FrameworkElement el, double fromY = 14, int ms = 220)
        {
            var tt = new TranslateTransform(0, fromY);
            el.RenderTransform = tt;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms * 0.8)) { EasingFunction = ease });
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(fromY, 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
        }

        public static string SizeText(long b) =>
            b >= 1 << 20 ? $"{b / 1048576.0:0.#} MB" : $"{Math.Max(1, b / 1024)} KB";

        public static string Plural(int n, string one, string many) => n == 1 ? $"1 {one}" : $"{n} {many}";
    }
}
