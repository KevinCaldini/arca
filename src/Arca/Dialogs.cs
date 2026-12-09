using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Arca
{
    public partial class MainWindow
    {
        Action _dialogEsc;

        /// <summary>Diálogo dentro da janela, no estilo do Windows 11 (rodapé com os botões).</summary>
        void ShowDialog(FrameworkElement body, string title, double width, FrameworkElement extra = null, string titleGlyph = null, params Button[] buttons)
        {
            Overlay.Children.Clear();
            var dim = new Border { Background = Ui.B("#66000000") };
            Overlay.Children.Add(dim);
            var content = new StackPanel { Margin = new Thickness(24, 22, 24, 22) };
            if (title != null)
            {
                var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
                if (titleGlyph != null) { var gl = Ui.Glyph(titleGlyph, titleGlyph == "cadeado" ? "#6CCB5F" : "#4CC2FF", 20); gl.Margin = new Thickness(0, 0, 10, 0); h.Children.Add(gl); }
                h.Children.Add(Ui.Title(title, 19));
                content.Children.Add(h);
            }
            content.Children.Add(body);
            if (extra != null) { extra.Margin = new Thickness(0, 6, 0, 0); content.Children.Add(extra); }
            var stack = new StackPanel();
            stack.Children.Add(content);
            if (buttons != null && buttons.Length > 0)
            {
                var ug = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
                for (int i = 0; i < buttons.Length; i++) { buttons[i].Margin = new Thickness(i == 0 ? 0 : 4, 0, i == buttons.Length - 1 ? 0 : 4, 0); ug.Children.Add(buttons[i]); }
                stack.Children.Add(new Border { Background = Ui.B("#202022"), BorderBrush = Ui.B("#14FFFFFF"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(24, 20, 24, 20), Child = ug });
            }
            var box = new Border
            {
                Width = width, CornerRadius = new CornerRadius(8), Background = Ui.B("#2B2B2E"), BorderBrush = Ui.B("#20FFFFFF"), BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 40, ShadowDepth = 10, Opacity = 0.5, Color = Colors.Black }
            };
            box.Child = new Border { CornerRadius = new CornerRadius(8), Child = stack, ClipToBounds = true };
            Overlay.Children.Add(box);
            Overlay.Visibility = Visibility.Visible;
            dim.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
            var st = new ScaleTransform(0.96, 0.96);
            box.RenderTransformOrigin = new Point(0.5, 0.5);
            box.RenderTransform = st;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            box.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
            _dialogEsc = buttons != null && buttons.Length > 0 ? () => CloseDialog() : null;
            Overlay.Focusable = true;
            Overlay.Focus();
        }

        Button DialogButton(string text, bool accent, Action act)
        {
            var b = new Button { Content = text, Style = (Style)FindResource(accent ? "AccentBtn" : "Btn"), HorizontalAlignment = HorizontalAlignment.Stretch };
            b.Click += (_, __) => { CloseDialog(); act?.Invoke(); };
            return b;
        }

        void CloseDialog()
        {
            Overlay.Children.Clear();
            Overlay.Visibility = Visibility.Collapsed;
            _dialogEsc = null;
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Escape && Overlay.Visibility == Visibility.Visible && _dialogEsc != null) { _dialogEsc(); e.Handled = true; return; }
            if (e.Key == Key.Escape && _preview != null && Overlay.Visibility != Visibility.Visible) { ClosePreview(true); e.Handled = true; return; }
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && Store.IsOpen) { SearchBox.Focus(); e.Handled = true; return; }
            base.OnPreviewKeyDown(e);
        }

        void Info(string title, string text) =>
            ShowDialog(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("#D0D0D0"), FontSize = 13 }, title, 420, null, null, DialogButton("Ok", true, null));

        void Confirm(string title, string text, string ok, Action act) =>
            ShowDialog(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("#D0D0D0"), FontSize = 13 }, title, 440, null, null,
                DialogButton(ok, true, act), DialogButton("Cancelar", false, null));

        void AskText(string title, string label, string value, string ok, Action<string> act)
        {
            var sp = new StackPanel();
            var l = Ui.Muted(label, 12); l.Margin = new Thickness(0, 0, 0, 6); sp.Children.Add(l);
            var tb = new TextBox { Style = (Style)FindResource("Box"), Text = value ?? "" };
            sp.Children.Add(tb);
            void Done() { var v = tb.Text.Trim(); if (v.Length > 0) act(v); }
            var okB = DialogButton(ok, true, Done);
            tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) { CloseDialog(); Done(); } };
            ShowDialog(sp, title, 420, null, null, okB, DialogButton("Cancelar", false, null));
            Dispatcher.BeginInvoke(new Action(() => { tb.Focus(); tb.SelectAll(); }), System.Windows.Threading.DispatcherPriority.Input);
        }

        void AskDate(Doc d)
        {
            var sp = new StackPanel();
            var l = Ui.Muted("Data (dia/mês/ano)", 12); l.Margin = new Thickness(0, 0, 0, 6); sp.Children.Add(l);
            var tb = new TextBox { Style = (Style)FindResource("Box"), Text = d.Expiry?.ToString("dd/MM/yyyy") ?? "", Tag = "dd/mm/aaaa" };
            sp.Children.Add(tb);
            var gar = new CheckBox { Style = (Style)FindResource("Chk"), Content = "É o fim de uma garantia", IsChecked = d.ExpiryKind == "garantia", Margin = new Thickness(0, 12, 0, 0) };
            sp.Children.Add(gar);
            var err = Ui.T("", 12, "#FF7A7A"); err.Margin = new Thickness(0, 8, 0, 0); sp.Children.Add(err);
            void Save()
            {
                if (DateTime.TryParseExact(tb.Text.Trim(), new[] { "dd/MM/yyyy", "d/M/yyyy", "dd/MM/yy", "d/M/yy", "dd-MM-yyyy", "dd.MM.yyyy" }, new CultureInfo("pt-BR"), DateTimeStyles.None, out var dt))
                {
                    d.Expiry = dt; d.ExpiryKind = gar.IsChecked == true ? "garantia" : "vence"; d.Dismissed = false; d.LastNotice = null;
                    Store.Save(); Refresh();
                }
                else Info("Data inválida", "Use o formato dia/mês/ano, por exemplo 20/12/2026.");
            }
            tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) { CloseDialog(); Save(); } };
            ShowDialog(sp, "Vencimento de " + System.IO.Path.GetFileNameWithoutExtension(d.Name), 420, null, "calendario",
                DialogButton("Salvar", true, Save),
                DialogButton("Sem vencimento", false, () => { d.Expiry = null; d.ExpiryKind = null; Store.Save(); Refresh(); }),
                DialogButton("Cancelar", false, null));
            Dispatcher.BeginInvoke(new Action(() => { tb.Focus(); tb.SelectAll(); }), System.Windows.Threading.DispatcherPriority.Input);
        }

        /// <summary>Editar à mão o nome e o tipo (ícone e cor) de um documento.</summary>
        void EditDoc(Doc d)
        {
            string kind = d.Kind;
            var sp = new StackPanel();
            var l = Ui.Muted("Nome", 12); l.Margin = new Thickness(0, 0, 0, 6); sp.Children.Add(l);
            var tb = new TextBox { Style = (Style)FindResource("Box"), Text = System.IO.Path.GetFileNameWithoutExtension(d.Name) };
            sp.Children.Add(tb);
            var l2 = Ui.Muted("Tipo", 12); l2.Margin = new Thickness(0, 16, 0, 6); sp.Children.Add(l2);
            var kindBtn = new Button { Style = (Style)FindResource("Btn"), HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 220, Height = 34, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            void ShowKind()
            {
                var k = Catalog.Kind(kind);
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(Ui.Glyph(k.Glyph, k.Color, 15));
                var t = Ui.T(k.Label, 13); t.Margin = new Thickness(10, 0, 12, 0); Grid.SetColumn(t, 1); g.Children.Add(t);
                var ch = Ui.Glyph("baixo", "#A8A8A8", 10); Grid.SetColumn(ch, 2); g.Children.Add(ch);
                kindBtn.Content = g;
            }
            ShowKind();
            kindBtn.Click += (_, __) =>
            {
                var m = new ContextMenu { MaxHeight = 420 };
                foreach (var k in Catalog.AllKinds().OrderBy(k => k.Key == "outro").ThenBy(k => k.Label, StringComparer.CurrentCulture))
                {
                    var key = k.Key;
                    var it = Ui.Item(k.Label, k.Glyph, () => { kind = key; ShowKind(); }, k.Color);
                    if (key == kind) it.FontWeight = FontWeights.SemiBold;
                    m.Items.Add(it);
                }
                m.PlacementTarget = kindBtn; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true;
            };
            sp.Children.Add(kindBtn);
            void Save()
            {
                var n = Catalog.CleanName(tb.Text.Trim());
                var oldName = System.IO.Path.GetFileNameWithoutExtension(d.Name);
                if (n.Length > 0 && n != oldName)
                {
                    d.OriginalName ??= d.Name;
                    d.Name = Store.UniqueName(n, System.IO.Path.GetExtension(d.Name), d.PersonId, d.Category, d);
                    d.ManualName = true;
                }
                if (kind != d.Kind) { d.Kind = kind; d.ManualKind = true; }
                Store.Save(); Refresh();
            }
            tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) { CloseDialog(); Save(); } };
            ShowDialog(sp, "Editar documento", 460, null, "lapis", DialogButton("Salvar", true, Save), DialogButton("Cancelar", false, null));
            Dispatcher.BeginInvoke(new Action(() => { tb.Focus(); tb.SelectAll(); }), System.Windows.Threading.DispatcherPriority.Input);
        }

        /// <summary>Escolher o tipo do documento (CPF, Certidão...), criar um tipo novo ou editar nome e cor.</summary>
        void ChooseKind(Doc d)
        {
            string sel = d.Kind;
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            void Build()
            {
                grid.Children.Clear();
                foreach (var k in Catalog.AllKinds().OrderBy(k => k.Key == "outro").ThenBy(k => k.Label, StringComparer.CurrentCulture))
                {
                    var key = k.Key;
                    var g = new Grid { Margin = new Thickness(10, 0, 2, 0) };
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    g.ColumnDefinitions.Add(new ColumnDefinition());
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    g.Children.Add(Ui.Glyph(k.Glyph, k.Color, 15));
                    var t = Ui.T(k.Label, 12.5); t.Margin = new Thickness(10, 0, 6, 0); Grid.SetColumn(t, 1); g.Children.Add(t);
                    var edit = Ui.IconButton("lapis", "Editar nome e cor", null);
                    edit.Width = 26; edit.Height = 26; edit.Visibility = Visibility.Hidden;
                    edit.Click += (_, e) => { e.Handled = true; EditKind(key, nk => { if (nk == null && sel == key) sel = "outro"; ChooseKindReopen(d, sel); }); };
                    Grid.SetColumn(edit, 2); g.Children.Add(edit);
                    var b = new Button { Style = (Style)FindResource("NavBtn"), Height = 32, Content = g, Tag = key == sel ? "sel" : null, Margin = new Thickness(0, 0, 4, 2), HorizontalContentAlignment = HorizontalAlignment.Stretch };
                    b.MouseEnter += (_, __) => edit.Visibility = Visibility.Visible;
                    b.MouseLeave += (_, __) => edit.Visibility = Visibility.Hidden;
                    b.Click += (_, __) => { sel = key; Build(); };
                    grid.Children.Add(b);
                }
            }
            Build();
            ShowDialog(new ScrollViewer { Content = grid, MaxHeight = 380 }, "Tipo do documento", 520, null, "notas",
                DialogButton("Salvar", true, () => { if (d.Kind != sel) { d.Kind = sel; d.ManualKind = true; Store.Save(); Refresh(); } }),
                DialogButton("Novo tipo", false, () => EditKind(null, nk => ChooseKindReopen(d, nk ?? sel))),
                DialogButton("Cancelar", false, null));
        }


        void ChooseKindReopen(Doc d, string sel)
        {
            var old = d.Kind;
            d.Kind = sel;      // só para abrir já marcado; salva só no "Salvar"
            ChooseKind(d);
            d.Kind = old;
            Refresh();
        }

        /// <summary>Criar (key null) ou editar um tipo: nome e uma das cores da paleta.</summary>
        void EditKind(string key, Action<string> done)
        {
            var cur = key == null ? null : Catalog.Kind(key);
            string color = cur?.Color ?? Catalog.Palette[0];
            var sp = new StackPanel();
            var l = Ui.Muted("Nome", 12); l.Margin = new Thickness(0, 0, 0, 6); sp.Children.Add(l);
            var tb = new TextBox { Style = (Style)FindResource("Box"), Text = cur?.Label ?? "" };
            sp.Children.Add(tb);
            var l2 = Ui.Muted("Cor", 12); l2.Margin = new Thickness(0, 16, 0, 8); sp.Children.Add(l2);
            var pal = new System.Windows.Controls.Primitives.UniformGrid { Columns = 10, HorizontalAlignment = HorizontalAlignment.Left };
            void BuildPal()
            {
                pal.Children.Clear();
                foreach (var c in Catalog.Palette)
                {
                    var cc = c;
                    bool on = string.Equals(c, color, StringComparison.OrdinalIgnoreCase);
                    var dot = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Ui.B(c) };
                    var ring = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2), BorderBrush = on ? Ui.B("#F2F2F2") : Brushes.Transparent, Child = dot };
                    var b = new Button { Style = (Style)FindResource("IconBtn"), Width = 36, Height = 36, Content = ring, Margin = new Thickness(0, 0, 2, 2), Cursor = Cursors.Hand };
                    b.Click += (_, __) => { color = cc; BuildPal(); };
                    pal.Children.Add(b);
                }
            }
            BuildPal();
            sp.Children.Add(pal);

            void Save()
            {
                var name = tb.Text.Trim();
                if (name.Length == 0) { done(key); return; }
                var list = Store.Index.Kinds;
                var k = key;
                if (k == null)
                {
                    // já existe um tipo com esse nome? usa ele
                    var same = Catalog.AllKinds().FirstOrDefault(x => string.Equals(x.Label, name, StringComparison.CurrentCultureIgnoreCase));
                    k = same?.Key ?? "u" + Guid.NewGuid().ToString("N").Substring(0, 8);
                }
                var e = list.FirstOrDefault(x => x.Key == k);
                if (e == null) { e = new Catalog.KindEdit { Key = k }; list.Add(e); }
                e.Label = name; e.Color = color;
                Store.Save();
                done(k);
            }
            tb.KeyDown += (_, ev) => { if (ev.Key == Key.Enter) { CloseDialog(); Save(); } };
            var buttons = new List<Button> { DialogButton("Salvar", true, Save) };
            if (key != null && !Catalog.IsBuiltIn(key))
                buttons.Add(DialogButton("Excluir tipo", false, () =>
                {
                    Store.Index.Kinds.RemoveAll(x => x.Key == key);
                    foreach (var doc in Store.Index.Docs.Where(x => x.Kind == key)) doc.Kind = "outro";
                    Store.Save();
                    done(null);
                }));
            else if (key != null && Store.Index.Kinds.Any(x => x.Key == key))
                buttons.Add(DialogButton("Voltar ao padrão", false, () => { Store.Index.Kinds.RemoveAll(x => x.Key == key); Store.Save(); done(key); }));
            buttons.Add(DialogButton("Cancelar", false, () => done(key)));
            ShowDialog(sp, key == null ? "Novo tipo" : "Editar tipo", 440, null, "lapis", buttons.ToArray());
            Dispatcher.BeginInvoke(new Action(() => { tb.Focus(); tb.SelectAll(); }), System.Windows.Threading.DispatcherPriority.Input);
        }

        /// <summary>Escolher pessoa e pasta (ou criar novas).</summary>
        void ChooseDestination(Person curPerson, string curCat, List<Person> extraPeople, Action<Person, string> done)
        {
            var people = Store.Index.People.Concat(extraPeople ?? new List<Person>()).Distinct().ToList();
            Person selP = curPerson ?? people.FirstOrDefault(p => p.IsMe) ?? people.FirstOrDefault();
            string selC = curCat ?? Catalog.Outros;

            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new StackPanel(); var right = new StackPanel();
            var lh = Ui.Muted("Pessoa", 12); lh.Margin = new Thickness(2, 0, 0, 6); left.Children.Add(lh);
            var rh = Ui.Muted("Pasta", 12); rh.Margin = new Thickness(2, 0, 0, 6); right.Children.Add(rh);
            var pList = new StackPanel(); var cList = new StackPanel();
            var newP = new TextBox { Style = (Style)FindResource("Box"), Tag = "Nova pessoa", Margin = new Thickness(0, 6, 0, 0) };
            var newC = new TextBox { Style = (Style)FindResource("Box"), Tag = "Nova pasta", Margin = new Thickness(0, 6, 0, 0) };

            Button Opt(string glyph, string color, string text, bool sel, Action click)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 8, 0) };
                sp.Children.Add(Ui.Glyph(glyph, color, 15));
                var t = Ui.T(text, 12.5); t.Margin = new Thickness(10, 0, 0, 0); sp.Children.Add(t);
                var b = new Button { Style = (Style)FindResource("NavBtn"), Height = 30, Content = sp, Tag = sel ? "sel" : null };
                b.Click += (_, __) => click();
                return b;
            }
            void Build()
            {
                pList.Children.Clear(); cList.Children.Clear();
                foreach (var p in people) { var pp = p; pList.Children.Add(Opt("pessoa", "#D0D0D0", p.Name, p == selP && newP.Text.Length == 0, () => { selP = pp; newP.Text = ""; Build(); })); }
                var cats = Catalog.Categories.Select(c => c.Name).Concat(selP?.ExtraCategories ?? new List<string>())
                    .Concat(selP == null ? Enumerable.Empty<string>() : AllFoldersOf(selP)).Where(c => c != Catalog.CarroAntigo || (selP != null && AllFoldersOf(selP).Contains(c))).Distinct()
                    .OrderBy(c => Catalog.CategoryOrder(Catalog.Top(c))).ThenBy(c => c);
                foreach (var c in cats) { var cc = c; var ci = Catalog.Category(c); cList.Children.Add(Opt(ci.Glyph, ci.Color, Catalog.Disp(c), c == selC && newC.Text.Length == 0, () => { selC = cc; newC.Text = ""; Build(); })); }
            }
            newP.TextChanged += (_, __) => { if (newP.Text.Length <= 1) Build(); };
            newC.TextChanged += (_, __) => { if (newC.Text.Length <= 1) Build(); };
            Build();
            left.Children.Add(new ScrollViewer { Content = pList, MaxHeight = 300 });
            left.Children.Add(newP);
            right.Children.Add(new ScrollViewer { Content = cList, MaxHeight = 300 });
            right.Children.Add(newC);
            g.Children.Add(left);
            Grid.SetColumn(right, 2); g.Children.Add(right);

            ShowDialog(g, "Mover para", 520, null, "mover",
                DialogButton("Mover", true, () =>
                {
                    var p = selP;
                    var np = newP.Text.Trim();
                    if (np.Length > 0)
                    {
                        p = people.FirstOrDefault(x => string.Equals(x.Name, np, StringComparison.OrdinalIgnoreCase)) ?? new Person { Name = np };
                    }
                    if (p == null) return;
                    var c = Catalog.CleanName(newC.Text).Length > 0 ? Catalog.CleanName(newC.Text) : selC;
                    if (!Catalog.Categories.Any(x => x.Name == c) && !p.ExtraCategories.Contains(c)) p.ExtraCategories.Add(c);
                    done(p, c);
                }),
                DialogButton("Cancelar", false, null));
        }
    }

    /// <summary>Lixeira do Windows.</summary>
    public static class Shell
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

        const uint FO_DELETE = 3;
        const ushort FOF_SILENT = 0x4, FOF_NOCONFIRMATION = 0x10, FOF_ALLOWUNDO = 0x40, FOF_NOERRORUI = 0x400;

        /// <summary>Manda para a Lixeira. Volta quantos saíram de fato.</summary>
        public static int Recycle(IEnumerable<string> paths)
        {
            int ok = 0;
            foreach (var p in paths)
            {
                try
                {
                    var op = new SHFILEOPSTRUCT { wFunc = FO_DELETE, pFrom = p + "\0\0", fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI) };
                    if (SHFileOperation(ref op) == 0 && !op.fAnyOperationsAborted && !System.IO.File.Exists(p)) ok++;
                }
                catch { }
            }
            return ok;
        }
    }
}
