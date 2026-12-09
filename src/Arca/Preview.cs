using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Windows.Storage.Streams;

namespace Arca
{
    /// <summary>Visualizar o documento dentro do app: um painel entra da direita, como os do Windows 11.</summary>
    public partial class MainWindow
    {
        Grid _preview;
        int _previewGen;

        void ShowPreview(Doc d)
        {
            ClosePreview(false);
            int gen = ++_previewGen;
            var kind = Catalog.Kind(d.Kind);

            var panel = new Grid { Background = Ui.B("#F2202020"), ClipToBounds = true };
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.RowDefinitions.Add(new RowDefinition());

            // topo: voltar, nome e tipo; à direita abrir fora, salvar cópia e fechar
            var head = new Grid { Margin = new Thickness(16, 12, 16, 12) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var back = Ui.IconButton("esquerda", "Voltar", (_, __) => ClosePreview(true));
            back.Width = 34; back.Height = 34; back.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(back);
            var tile = Ui.KindTile(d.Kind, 34); tile.Margin = new Thickness(10, 0, 0, 0); Grid.SetColumn(tile, 1); head.Children.Add(tile);
            var tx = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            tx.Children.Add(Ui.T(Path.GetFileNameWithoutExtension(d.Name), 15, "#F2F2F2", FontWeights.SemiBold));
            var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            sub.Children.Add(Ui.T(kind.Label, 11.5, kind.Color, FontWeights.SemiBold));
            sub.Children.Add(Ui.Dot());
            sub.Children.Add(Ui.Muted(Store.PersonName(d.PersonId) + " › " + Catalog.Disp(d.Category), 11.5));
            tx.Children.Add(sub);
            Grid.SetColumn(tx, 2); head.Children.Add(tx);
            var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            acts.Children.Add(Ui.Button("Abrir fora", "abrir", false, (_, __) => OpenDoc(d)));
            var save = Ui.Button("Salvar cópia", "exportar", false, (_, __) => SaveCopy(d)); save.Margin = new Thickness(8, 0, 0, 0); acts.Children.Add(save);
            var close = Ui.IconButton("fechar", "Fechar", (_, __) => ClosePreview(true)); close.Width = 34; close.Height = 34; close.Margin = new Thickness(8, 0, 0, 0);
            acts.Children.Add(close);
            Grid.SetColumn(acts, 3); head.Children.Add(acts);
            var headB = new Border { Child = head, BorderBrush = Ui.B("#14FFFFFF"), BorderThickness = new Thickness(0, 0, 0, 1) };
            panel.Children.Add(headB);

            var pages = new StackPanel { Margin = new Thickness(24, 20, 24, 28), HorizontalAlignment = HorizontalAlignment.Center };
            var loading = Ui.Muted("Carregando…", 13); loading.HorizontalAlignment = HorizontalAlignment.Center; loading.Margin = new Thickness(0, 60, 0, 0);
            pages.Children.Add(loading);
            var sv = new ScrollViewer { Content = pages, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Grid.SetRow(sv, 1); panel.Children.Add(sv);

            // entra da direita para a esquerda
            var tt = new TranslateTransform(Math.Max(300, Host.ActualWidth), 0);
            panel.RenderTransform = tt;
            Host.Children.Add(panel);
            _preview = panel;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
            panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(200)));

            _ = LoadPreviewAsync(d, pages, loading, gen);
        }

        void ClosePreview(bool animate)
        {
            var p = _preview;
            if (p == null) return;
            _preview = null;
            _previewGen++;
            if (!animate || !Host.Children.Contains(p)) { Host.Children.Remove(p); return; }
            var tt = p.RenderTransform as TranslateTransform ?? new TranslateTransform();
            p.RenderTransform = tt;
            var a = new DoubleAnimation(Math.Max(300, Host.ActualWidth), TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
            a.Completed += (_, __) => Host.Children.Remove(p);
            tt.BeginAnimation(TranslateTransform.XProperty, a);
            p.BeginAnimation(OpacityProperty, new DoubleAnimation(0.3, TimeSpan.FromMilliseconds(200)));
        }

        FrameworkElement PageImage(BitmapSource bmp)
        {
            var img = new Image { Source = bmp, Stretch = Stretch.Uniform, MaxWidth = Math.Min(bmp.PixelWidth, 980) };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return new Border
            {
                Child = img, Margin = new Thickness(0, 0, 0, 14), CornerRadius = new CornerRadius(4), ClipToBounds = true,
                BorderBrush = Ui.B("#22FFFFFF"), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 2, Opacity = 0.35, Color = Colors.Black }
            };
        }

        static BitmapImage ToBitmap(byte[] bytes)
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.StreamSource = new MemoryStream(bytes);
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

        async Task LoadPreviewAsync(Doc d, StackPanel pages, FrameworkElement loading, int gen)
        {
            var ext = Path.GetExtension(d.Name).ToLowerInvariant();
            try
            {
                var bytes = await Task.Run(() => Store.ReadDoc(d));
                if (gen != _previewGen) return;
                if (ext == ".pdf")
                {
                    using var ras = new InMemoryRandomAccessStream();
                    using (var w = new DataWriter(ras.GetOutputStreamAt(0))) { w.WriteBytes(bytes); await w.StoreAsync(); await w.FlushAsync(); w.DetachStream(); }
                    ras.Seek(0);
                    var pdf = await Windows.Data.Pdf.PdfDocument.LoadFromStreamAsync(ras);
                    int n = (int)Math.Min(pdf.PageCount, 40);
                    double width = Math.Max(800, Math.Min(1600, Host.ActualWidth * 1.4));
                    pages.Children.Remove(loading);
                    for (uint i = 0; i < n; i++)
                    {
                        if (gen != _previewGen) return;
                        using var page = pdf.GetPage(i);
                        using var ms = new InMemoryRandomAccessStream();
                        await page.RenderToStreamAsync(ms, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = (uint)width, BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255) });
                        var buf = new byte[ms.Size];
                        using (var r = new DataReader(ms.GetInputStreamAt(0))) { await r.LoadAsync((uint)ms.Size); r.ReadBytes(buf); }
                        if (gen != _previewGen) return;
                        pages.Children.Add(PageImage(ToBitmap(buf)));
                    }
                    if (pdf.PageCount > n)
                    {
                        var more = Ui.Muted($"Mostrando {n} de {pdf.PageCount} páginas. Use \"Abrir fora\" para ver tudo.", 12.5);
                        more.HorizontalAlignment = HorizontalAlignment.Center; pages.Children.Add(more);
                    }
                    return;
                }
                if (TextReader.IsImage(ext))
                {
                    BitmapImage bi = null;
                    try { bi = await Task.Run(() => ToBitmap(bytes)); } catch { }
                    if (gen != _previewGen) return;
                    pages.Children.Remove(loading);
                    if (bi != null) { pages.Children.Add(PageImage(bi)); return; }
                }
                else if (ext is ".txt" or ".docx")
                {
                    var tmp = Store.ExtractToTemp(d);
                    var text = await TextReader.ReadAsync(tmp, false);
                    if (gen != _previewGen) return;
                    pages.Children.Remove(loading);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        var tb = new TextBlock { Text = text.Trim(), TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("#E6E6E6"), FontSize = 13.5, LineHeight = 21, MaxWidth = 760 };
                        var c = Ui.Card(tb, new Thickness(28, 24, 28, 24)); c.MaxWidth = 820;
                        pages.Children.Add(c);
                        return;
                    }
                }
                pages.Children.Remove(loading);
                NoPreview(pages, d);
            }
            catch (Exception ex)
            {
                Log.Write("visualizar: " + ex.GetType().Name);
                if (gen != _previewGen) return;
                pages.Children.Remove(loading);
                NoPreview(pages, d);
            }
        }

        void NoPreview(StackPanel pages, Doc d)
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 60, 0, 0) };
            var t = Ui.T("Este arquivo não tem visualização aqui", 15, "#E6E6E6", FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            var b = Ui.Button("Abrir fora", "abrir", true, (_, __) => OpenDoc(d)); b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, 16, 0, 0);
            sp.Children.Add(b);
            pages.Children.Add(sp);
        }

        // ---------------- rolagem suave (a mesma do Vitals) ----------------

        // A roda do mouse não pula: cada clique da roda aumenta o destino e a lista desliza
        // até lá, rápida no começo e freando no fim (como no Windows 11).
        ScrollViewer _wheelSv;
        double _wheelTarget, _wheelPos;
        bool _wheelRunning;
        readonly Stopwatch _wheelClock = new();
        double _wheelLastMs;

        static T FindParent<T>(DependencyObject o) where T : DependencyObject
        {
            while (o != null && o is not T)
                o = o is Visual || o is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o);
            return o as T;
        }

        void OnSmoothWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.OriginalSource is DependencyObject src && FindParent<TextBox>(src) is TextBox tbx && tbx.AcceptsReturn) return;
            var sv = FindParent<ScrollViewer>(e.OriginalSource as DependencyObject);
            // lista interna que já chegou no fim: a roda passa para a lista de fora
            while (sv != null && sv.ScrollableHeight > 0 &&
                   ((e.Delta > 0 && sv.VerticalOffset <= 0) || (e.Delta < 0 && sv.VerticalOffset >= sv.ScrollableHeight)) &&
                   FindParent<ScrollViewer>(VisualTreeHelper.GetParent(sv)) is ScrollViewer outer)
                sv = outer;
            while (sv != null && sv.ScrollableHeight <= 0)
                sv = FindParent<ScrollViewer>(VisualTreeHelper.GetParent(sv));
            if (sv == null) return;
            e.Handled = true;
            if (sv != _wheelSv || !_wheelRunning) { _wheelSv = sv; _wheelTarget = _wheelPos = sv.VerticalOffset; }
            double step = e.Delta / 120.0 * 16 * Math.Max(1, SystemParameters.WheelScrollLines);
            _wheelTarget = Math.Round(Math.Max(0, Math.Min(sv.ScrollableHeight, _wheelTarget - step)));
            if (!_wheelRunning)
            {
                _wheelRunning = true;
                _wheelClock.Restart();
                _wheelLastMs = 0;
                CompositionTarget.Rendering += OnWheelFrame;
            }
        }

        void OnWheelFrame(object sender, EventArgs e)
        {
            var sv = _wheelSv;
            if (sv == null || !sv.IsLoaded) { StopWheel(); return; }
            double now = _wheelClock.Elapsed.TotalMilliseconds;
            double dt = Math.Min(50, Math.Max(1, now - _wheelLastMs));
            _wheelLastMs = now;
            _wheelTarget = Math.Min(_wheelTarget, sv.ScrollableHeight);
            double diff = _wheelTarget - _wheelPos;
            if (Math.Abs(diff) < 0.05) { _wheelPos = _wheelTarget; Place(sv, _wheelPos); StopWheel(); return; }
            // aproxima ~63% do caminho a cada 90 ms (desaceleração exponencial)
            _wheelPos += diff * (1 - Math.Exp(-dt / 90.0));
            Place(sv, _wheelPos);
        }

        // A lista só anda em pixels inteiros; a fração que sobra vai num deslocamento fino do conteúdo.
        static void Place(ScrollViewer sv, double pos)
        {
            double whole = Math.Floor(pos);
            sv.ScrollToVerticalOffset(whole);
            if (sv.Content is UIElement el)
            {
                if (el.RenderTransform is not TranslateTransform tt) el.RenderTransform = tt = new TranslateTransform();
                tt.Y = -(pos - whole);
            }
        }

        void StopWheel()
        {
            _wheelRunning = false;
            CompositionTarget.Rendering -= OnWheelFrame;
        }
    }
}
