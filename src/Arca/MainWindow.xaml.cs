using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Arca
{
    public partial class MainWindow : Window
    {
        // página atual: "tudo", "vencendo", "pessoa:<id>", "pasta:<id>|<categoria>", "busca", "config", "vazio", "varredura", "resultados"
        string _page = "tudo";
        bool _busy;          // varredura ou revisão em andamento (não troca de tela pelo menu)
        DispatcherTimer _idle;
        bool _unlocking;
        bool _updateChecked;
        public string PendingPage;

        public MainWindow()
        {
            InitializeComponent();
            TitleIcon.Content = Ui.Logo(16);
            MinBtn.Content = Ui.Glyph("minimizar", "#E0E0E0", 20, 1.0);
            MaxBtn.Content = Ui.Glyph("maximizar", "#E0E0E0", 20, 1.0);
            CloseBtn.Content = Ui.Glyph("fechar", "#E0E0E0", 20, 1.0);
            PreviewMouseWheel += OnSmoothWheel;
            Updater.UpdateReady += _ => Dispatcher.BeginInvoke(new Action(() => { if (Store.IsOpen) BuildNav(); }));
            SourceInitialized += (_, __) => ApplyBackdrop(new WindowInteropHelper(this).Handle);
            StateChanged += (_, __) =>
            {
                Frame.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
                MaxBtn.Content = Ui.Glyph(WindowState == WindowState.Maximized ? "restaurar" : "maximizar", "#E0E0E0", 20, 1.0);
            };
            Loaded += async (_, __) =>
            {
#if DEBUG
                if (Demo.On)
                {
                    LockLayer.Visibility = Visibility.Collapsed; Nav.Visibility = Visibility.Visible; ContentLayer.Visibility = Visibility.Visible;
                    Demo.Run(this);
                    return;
                }
#endif
                await System.Threading.Tasks.Task.Delay(250); await UnlockAsync();
            };
            Closed += (_, __) => Store.Close();
            SearchBox.TextChanged += (_, __) => { if (Store.IsOpen && !_busy) { if (SearchBox.Text.Trim().Length > 0) Go("busca"); else if (_page == "busca") Go("tudo"); } };
            SearchBox.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) SearchBox.Text = ""; };
            Drop += OnDrop;
            DragOver += (_, e) => { e.Effects = Store.IsOpen && !_busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            SystemEvents.SessionSwitch += OnSessionSwitch;
            Closed += (_, __) => SystemEvents.SessionSwitch -= OnSessionSwitch;
            ShowLocked();
        }

        // ---------------- janela ----------------

        void OnMin(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        void OnMax(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        void OnClose(object s, RoutedEventArgs e) => Close();

        void ApplyBackdrop(IntPtr h)
        {
            // sem os botões do Windows (minimizar, maximizar, X) desenhados por trás dos nossos
            SetWindowLong(h, -16, GetWindowLong(h, -16) & ~0x00080000 /* WS_SYSMENU */);
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(h, 20, ref dark, sizeof(int));
                int round = 2;
                DwmSetWindowAttribute(h, 33, ref round, sizeof(int));
                if (Environment.OSVersion.Version.Build >= 22621)
                {
                    var src = HwndSource.FromHwnd(h);
                    if (src?.CompositionTarget != null) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                    var m = new MARGINS { L = -1, R = -1, T = -1, B = -1 };
                    DwmExtendFrameIntoClientArea(h, ref m);
                    int type = 2; // Mica
                    if (DwmSetWindowAttribute(h, 38, ref type, sizeof(int)) == 0)
                    {
                        Background = Brushes.Transparent;
                        return;
                    }
                }
            }
            catch (Exception ex) { Log.Write("backdrop: " + ex.Message); }
            Background = Ui.B("#202020");
        }

        [StructLayout(LayoutKind.Sequential)] struct MARGINS { public int L, R, T, B; }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS m);

        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO lii);

        static TimeSpan IdleTime()
        {
            var l = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref l)) return TimeSpan.Zero;
            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - l.dwTime));
        }

        public void BringToFront()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Show();
            Activate();
            Topmost = true; Topmost = false;
        }

        // ---------------- bloqueio ----------------

        void ShowLocked()
        {
            Nav.Visibility = Visibility.Collapsed;
            ContentLayer.Visibility = Visibility.Collapsed;
            LockLayer.Visibility = Visibility.Visible;
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var logo = Ui.Logo(72);
            logo.Margin = new Thickness(0, 0, 0, 18);
            sp.Children.Add(logo);
            var t = Ui.Title("Arca está bloqueado", 20); t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            var b = Ui.Button("Desbloquear", "cadeado", true, async (_, __) => await UnlockAsync());
            b.Margin = new Thickness(0, 22, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Center; b.Padding = new Thickness(20, 0, 20, 0);
            sp.Children.Add(b);
            LockLayer.Children.Clear();
            LockLayer.Children.Add(sp);
            Ui.Enter(sp, 10);
        }

        public async System.Threading.Tasks.Task UnlockAsync()
        {
            if (_unlocking || Store.IsOpen) return;
            _unlocking = true;
            try
            {
                var r = await Auth.UnlockAsync(new WindowInteropHelper(this).Handle);
                if (r != Auth.Outcome.Ok) { Activate(); return; }
                try { Store.CleanTemp(); Store.Open(); }
                catch (Exception ex)
                {
                    Log.Write("abrir cofre: " + ex);
                    MessageBox.Show(this, "Não consegui abrir o cofre nesta conta do Windows.\n\n" + ex.Message, "Arca", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                LockLayer.Visibility = Visibility.Collapsed;
                Nav.Visibility = Visibility.Visible;
                ContentLayer.Visibility = Visibility.Visible;
                StartIdleTimer();
                Activate();
                var target = PendingPage ?? (Store.Index.Docs.Count == 0 ? "vazio" : "tudo");
                PendingPage = null;
                Go(target);
                var st = Store.Index.Settings;
                if (st.AutoUpdate && Updater.Ready == null && !_updateChecked) { _updateChecked = true; _ = Updater.BackgroundCheckAsync(); }
                if (Store.Index.Docs.Count > 0 && ((st.AutoName && (!st.AutoNamedOld || !st.AutoNamedV3)) || (!st.OwnersChecked && Store.Index.Docs.Any(d => Store.PersonById(d.PersonId) == null))))
                    _ = AutoNameVaultAsync(st.AutoName && !st.AutoNamedV3, false);
            }
            finally { _unlocking = false; }
        }

        public void Lock()
        {
            if (!Store.IsOpen) return;
            CancelScan();
            _busy = false;
            CloseDialog();
            Store.Close();
            Host.Children.Clear();
            NavList.Children.Clear();
            SearchBox.Text = "";
            _idle?.Stop();
            ShowLocked();
        }

        void StartIdleTimer()
        {
            _idle ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            _idle.Tick -= OnIdleTick;
            _idle.Tick += OnIdleTick;
            _idle.Start();
        }

        void OnIdleTick(object s, EventArgs e)
        {
            if (!Store.IsOpen || _busy) return;
            int min = Store.Index.Settings.LockMinutes;
            if (min > 0 && IdleTime().TotalMinutes >= min) Lock();
        }

        void OnSessionSwitch(object s, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect || e.Reason == SessionSwitchReason.RemoteDisconnect)
                Dispatcher.BeginInvoke(new Action(() => { if (!_busy) Lock(); }));
        }

        // ---------------- navegação ----------------

        public void Go(string page)
        {
            if (!Store.IsOpen) return;
            _page = page;
            BuildNav();
            FrameworkElement view;
            try
            {
                view = page switch
            {
                "vazio" => EmptyView(),
                "vencendo" => DueView(),
                "busca" => SearchView(SearchBox.Text.Trim()),
                "config" => SettingsView(),
                _ when page.StartsWith("pessoa:") => AllView(page.Substring(7)),
                _ when page.StartsWith("pasta:") => FolderView(page.Substring(6)),
                _ => Store.Index.Docs.Count == 0 && Store.Index.People.Count == 0 ? EmptyView() : AllView(null),
            };
            }
            catch (Exception ex)
            {
                // nunca deixa o clique "não fazer nada": mostra o erro na tela
                Log.Write("tela " + page + ": " + ex);
                var sp = new StackPanel { Margin = new Thickness(32, 26, 32, 26) };
                sp.Children.Add(Ui.Title("Não deu para abrir esta tela", 18));
                var msg = new TextBlock { Text = ex.GetType().Name + ": " + ex.Message, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("#A8A8A8"), Margin = new Thickness(0, 8, 0, 0) };
                sp.Children.Add(msg);
                view = sp;
            }
            Show(view);
        }

        public void Refresh() => Go(_page);

        void Show(FrameworkElement view)
        {
            _preview = null; _previewGen++;
            StopWheel();
            Host.Children.Clear();
            Host.Children.Add(view);
            Ui.Enter(view, 12, 200);
        }

        Grid NavContent(string glyph, string text, UIElement right, double indent, string glyphColor, bool small)
        {
            var g = new Grid { Margin = new Thickness(10 + indent, 0, 10, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Ui.Glyph(glyph, glyphColor, small ? 16 : 17));
            var t = Ui.T(text, small ? 13.5 : 14, small ? "#E2E2E2" : "#F0F0F0", indent == 0 && small == false && glyph == "pessoa" ? FontWeights.SemiBold : FontWeights.Normal);
            t.Margin = new Thickness(11, 0, 6, 0);
            Grid.SetColumn(t, 1); g.Children.Add(t);
            if (right != null) { Grid.SetColumn(right, 2); g.Children.Add(right); }
            return g;
        }

        Button NavItem(string glyph, string text, string page, UIElement right = null, double indent = 0, string glyphColor = "#D0D0D0", bool small = false)
        {
            var b = new Button { Content = NavContent(glyph, text, right, indent, glyphColor, small), Style = (Style)FindResource("NavBtn"), Height = small ? 32 : 36, Tag = _page == page ? "sel" : null };
            b.Click += (_, __) => { if (_busy) return; if (SearchBox.Text.Length > 0) SearchBox.Text = ""; Go(page); };
            return b;
        }

        static TextBlock Count(int n) => Ui.T(n.ToString(), 11.5, "#9C9C9C");

        void BuildNav()
        {
            NavList.Children.Clear();
            var idx = Store.Index;
            NavList.Children.Add(NavItem("tudo", "Tudo", "tudo", Count(idx.Docs.Count)));
            int due = idx.Docs.Count(d => Reminders.IsDue(d, idx.Settings.AlertDays));
            NavList.Children.Add(NavItem("sino", "Vencendo", "vencendo", due > 0 ? Ui.Badge(due.ToString(), "#FFB04C") : Count(0)));

            var headG = new Grid { Margin = new Thickness(10, 12, 4, 2) };
            headG.ColumnDefinitions.Add(new ColumnDefinition());
            headG.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var head = Ui.T("Pessoas", 12.5, "#9C9C9C", FontWeights.SemiBold);
            headG.Children.Add(head);
            var addP = Ui.IconButton("mais", "Nova pessoa", (_, __) => { if (!_busy) NewPerson(); });
            addP.Width = 26; addP.Height = 26; addP.Cursor = System.Windows.Input.Cursors.Hand;
            Grid.SetColumn(addP, 1); headG.Children.Add(addP);
            NavList.Children.Add(headG);
            if (idx.People.Count == 0)
            {
                var none = Ui.T("Nenhuma ainda", 12, "#8A8A8A"); none.Margin = new Thickness(10, 2, 10, 0);
                NavList.Children.Add(none);
            }
            foreach (var p in OrderedPeople())
            {
                var docs = idx.Docs.Where(d => d.PersonId == p.Id).ToList();
                var chevron = new Button { Style = (Style)FindResource("IconBtn"), Width = 22, Height = 22, Content = Ui.Glyph(p.Collapsed ? "direita" : "baixo", "#9C9C9C", 11) };
                var person = p;
                chevron.Click += (_, e) => { person.Collapsed = !person.Collapsed; Store.Save(); BuildNav(); e.Handled = true; };
                var pb = NavItem("pessoa", p.Name, "pessoa:" + p.Id, chevron);
                pb.ContextMenu = PersonMenu(p);
                NavList.Children.Add(pb);
                if (p.Collapsed) continue;
                foreach (var cat in CategoriesOf(p))
                {
                    var ci = Catalog.Category(cat);
                    var cb = NavItem(ci.Glyph, cat, "pasta:" + p.Id + "|" + cat, Count(docs.Count(d => Catalog.Under(d.Category, cat))), 22, ci.Color, true);
                    cb.ContextMenu = CategoryMenu(p, cat);
                    MakeDropTarget(cb, p, cat);
                    NavList.Children.Add(cb);
                }
            }
            var orphans = idx.Docs.Count(d => Store.PersonById(d.PersonId) == null);
            if (orphans > 0) NavList.Children.Add(NavItem("pessoa", "Sem dono", "pessoa:", Count(orphans), 0, "#8A8A8A"));

            NavBottom.Children.Clear();
            if (Updater.Ready != null)
            {
                var up = NavAction("exportar", "Atualizar para a " + $"{Updater.Ready.Version.Major}.{Updater.Ready.Version.Minor}.{Updater.Ready.Version.Build}", InstallUpdate);
                up.Foreground = Ui.B("#4CC2FF");
                NavBottom.Children.Add(up);
            }
            NavBottom.Children.Add(NavAction("zip", "Baixar tudo (.zip)", ExportAll));
            NavBottom.Children.Add(NavItem("engrenagem", "Configurações", "config"));
            var lockRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 8, 10, 2) };
            lockRow.Children.Add(Ui.Glyph("cadeado", "#6CCB5F", 13));
            var lt = Ui.T(Auth.UsesHello ? "Protegido pelo Windows Hello" : "Protegido pela conta do Windows", 11.5, "#9C9C9C");
            lt.Margin = new Thickness(8, 0, 0, 0);
            lockRow.Children.Add(lt);
            var lockBtn = new Button { Content = lockRow, Style = (Style)FindResource("NavBtn"), Height = 30, ToolTip = "Bloquear agora" };
            lockBtn.Click += (_, __) => Lock();
            NavBottom.Children.Add(lockBtn);
        }

        void InstallUpdate()
        {
            if (_busy) { Info("Espere terminar", "Termine de guardar os documentos antes de atualizar."); return; }
            if (Updater.Install()) { Lock(); Application.Current.Shutdown(); }
            else Info("Atualização não instalada", "O Windows não deu permissão para instalar. Tente de novo quando quiser.");
        }

        Button NavAction(string glyph, string text, Action act)
        {
            var b = new Button { Content = NavContent(glyph, text, null, 0, "#D0D0D0", false), Style = (Style)FindResource("NavBtn"), Height = 34 };
            b.Click += (_, __) => { if (!_busy) act(); };
            return b;
        }

        public IEnumerable<Person> OrderedPeople() =>
            Store.Index.People.OrderByDescending(p => p.IsMe).ThenByDescending(p => Store.Index.Docs.Count(d => d.PersonId == p.Id)).ThenBy(p => p.Name);

        /// <summary>Subpastas diretas de uma pasta.</summary>
        public static List<string> SubfoldersOf(Person p, string cat) =>
            Store.Index.Docs.Where(d => d.PersonId == p.Id).Select(d => d.Category).Concat(p.ExtraCategories)
                .Where(c => c != null && c.StartsWith(cat + "/"))
                .Select(c => cat + "/" + c.Substring(cat.Length + 1).Split('/')[0]).Distinct().OrderBy(c => c).ToList();

        /// <summary>Todas as pastas e subpastas de uma pessoa (para mover).</summary>
        public static List<string> AllFoldersOf(Person p)
        {
            var set = new HashSet<string>();
            foreach (var c in Store.Index.Docs.Where(d => d.PersonId == p.Id).Select(d => d.Category).Concat(p.ExtraCategories))
            {
                if (c == null) continue;
                var parts = c.Split('/');
                for (int i = 1; i <= parts.Length; i++) set.Add(string.Join("/", parts.Take(i)));
            }
            return set.OrderBy(c => Catalog.CategoryOrder(Catalog.Top(c))).ThenBy(c => c).ToList();
        }

        public static List<string> CategoriesOf(Person p)
        {
            var cats = Store.Index.Docs.Where(d => d.PersonId == p.Id).Select(d => d.Category).Concat(p.ExtraCategories).Select(Catalog.Top).Distinct().ToList();
            return cats.OrderBy(Catalog.CategoryOrder).ThenBy(c => c).ToList();
        }

        ContextMenu PersonMenu(Person p)
        {
            var m = new ContextMenu();
            m.Items.Add(Ui.Item("Renomear…", "lapis", () => AskText("Renomear pessoa", "Nome", p.Name, "Renomear", name =>
            {
                p.Name = name; Store.Save(); Refresh();
            })));
            m.Items.Add(Ui.Item("Nova pasta…", "mais", () => AskText("Nova pasta para " + p.Name, "Nome da pasta", "", "Criar", input =>
            {
                var name = Catalog.CleanName(input); if (name.Length == 0) return;
                if (!p.ExtraCategories.Contains(name)) p.ExtraCategories.Add(name);
                Store.Save(); Go("pasta:" + p.Id + "|" + name);
            })));
            if (Store.Index.People.Count > 1)
                m.Items.Add(Ui.Item("Juntar com outra pessoa…", "mover", () => JoinPerson(p)));
            m.Items.Add(Ui.Item(p.IsMe ? "Sou eu ✓" : "Sou eu", "pessoa", () =>
            {
                foreach (var x in Store.Index.People) x.IsMe = false;
                p.IsMe = true; Store.Save(); Refresh();
            }));
            m.Items.Add(Ui.Item("Baixar documentos (.zip)", "zip", () => ExportZip(Store.Index.Docs.Where(d => d.PersonId == p.Id).ToList(), "Arca-" + p.Name, false)));
            m.Items.Add(new Separator());
            m.Items.Add(Ui.Item("Remover pessoa", "lixeira", () =>
            {
                int n = Store.Index.Docs.Count(d => d.PersonId == p.Id);
                Confirm("Remover " + p.Name + "?",
                    n == 0 ? "A pessoa sai da lista." : $"Os {Ui.Plural(n, "documento", "documentos")} continuam no cofre, em \"Sem dono\".",
                    "Remover", () =>
                    {
                        Store.Index.People.Remove(p);
                        foreach (var d in Store.Index.Docs.Where(d => d.PersonId == p.Id)) d.PersonId = null;
                        Store.Save(); Go("tudo");
                    });
            }, "#FF7A7A"));
            return m;
        }

        /// <summary>Menu de uma pasta: renomear, baixar, remover (se vazia).</summary>
        public ContextMenu CategoryMenu(Person p, string cat)
        {
            var m = new ContextMenu();
            m.Items.Add(Ui.Item("Renomear pasta…", "lapis", () => RenameCategory(p, cat)));
            m.Items.Add(Ui.Item("Nova subpasta…", "mais", () => NewSubfolder(p, cat)));
            var docs = Store.Index.Docs.Where(d => d.PersonId == p.Id && Catalog.Under(d.Category, cat)).ToList();
            if (docs.Count > 0)
                m.Items.Add(Ui.Item("Baixar pasta (.zip)", "zip", () => ExportZip(docs, "Arca-" + p.Name + "-" + cat, false)));
            else
            {
                m.Items.Add(new Separator());
                m.Items.Add(Ui.Item("Remover pasta", "lixeira", () =>
                {
                    p.ExtraCategories.RemoveAll(c => Catalog.Under(c, cat)); Store.Save();
                    Go(cat.Contains('/') ? "pasta:" + p.Id + "|" + cat.Substring(0, cat.LastIndexOf('/')) : "pessoa:" + p.Id);
                }, "#FF7A7A"));
            }
            return m;
        }

        public void RenameCategory(Person p, string cat)
        {
            AskText("Renomear pasta", "Nome da pasta", Catalog.Leaf(cat), "Renomear", input =>
            {
                var leaf = Catalog.CleanName(input);
                if (leaf.Length == 0) return;
                var parent = cat.Contains('/') ? cat.Substring(0, cat.LastIndexOf('/')) + "/" : "";
                var name = parent + leaf;
                if (name == cat) return;
                string Swap(string c) => c == cat ? name : name + c.Substring(cat.Length);
                foreach (var d in Store.Index.Docs.Where(d => d.PersonId == p.Id && Catalog.Under(d.Category, cat))) d.Category = Swap(d.Category);
                for (int i = 0; i < p.ExtraCategories.Count; i++) if (Catalog.Under(p.ExtraCategories[i], cat)) p.ExtraCategories[i] = Swap(p.ExtraCategories[i]);
                if (!p.ExtraCategories.Contains(name) && !Store.Index.Docs.Any(d => d.PersonId == p.Id && d.Category == name)) p.ExtraCategories.Add(name);
                p.ExtraCategories = p.ExtraCategories.Distinct().ToList();
                Store.Save();
                Go("pasta:" + p.Id + "|" + name);
            });
        }

        public void NewSubfolder(Person p, string cat)
        {
            AskText("Nova subpasta em " + Catalog.Leaf(cat), "Nome da subpasta", "", "Criar", input =>
            {
                var leaf = Catalog.CleanName(input);
                if (leaf.Length == 0) return;
                var name = cat + "/" + leaf;
                if (!p.ExtraCategories.Contains(name)) p.ExtraCategories.Add(name);
                Store.Save();
                Go("pasta:" + p.Id + "|" + name);
            });
        }

        /// <summary>Junta duas pessoas: os documentos de uma passam para a outra.</summary>
        void JoinPerson(Person p)
        {
            var list = new StackPanel();
            var t = new TextBlock { Text = $"Os documentos de {p.Name} passam para a pessoa escolhida, e {p.Name} sai da lista.", TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("#D0D0D0"), FontSize = 13, Margin = new Thickness(0, 0, 0, 12) };
            list.Children.Add(t);
            foreach (var o in OrderedPeople().Where(x => x != p))
            {
                var other = o;
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 8, 0) };
                sp.Children.Add(Ui.Glyph("pessoa", "#D0D0D0", 15));
                var nt = Ui.T(o.Name, 13); nt.Margin = new Thickness(10, 0, 0, 0); sp.Children.Add(nt);
                var b = new Button { Style = (Style)FindResource("NavBtn"), Height = 32, Content = sp };
                b.Click += (_, __) =>
                {
                    CloseDialog();
                    foreach (var d in Store.Index.Docs.Where(d => d.PersonId == p.Id)) d.PersonId = other.Id;
                    foreach (var a in p.Aliases) if (!other.Aliases.Contains(a)) other.Aliases.Add(a);
                    foreach (var c in p.ExtraCategories) if (!other.ExtraCategories.Contains(c)) other.ExtraCategories.Add(c);
                    Store.Index.People.Remove(p);
                    Store.Save();
                    Go("pessoa:" + other.Id);
                };
                list.Children.Add(b);
            }
            ShowDialog(new ScrollViewer { Content = list, MaxHeight = 380 }, "Juntar " + p.Name + " com…", 420, null, "pessoa", DialogButton("Cancelar", false, null));
        }

        // ---------------- arrastar arquivos para dentro ----------------

        void OnDrop(object sender, DragEventArgs e)
        {
            if (!Store.IsOpen || _busy || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var files = ((string[])e.Data.GetData(DataFormats.FileDrop))
                .Where(f => System.IO.File.Exists(f)).ToList();
            if (files.Count == 0) return;
            string person = null, cat = null;
            if (_page.StartsWith("pasta:")) { var p = _page.Substring(6).Split('|'); person = p[0]; cat = p[1]; }
            _ = AddFilesAsync(files, person, cat);
        }
    }
}
