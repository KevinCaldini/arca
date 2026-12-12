using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Arca
{
    public partial class MainWindow
    {
        static readonly string Orange = "#FFB04C", Red = "#FF7A7A", Blue = "#4CC2FF", Green = "#6CCB5F";

        // ---------------- moldura das páginas ----------------

        static ScrollViewer Page(UIElement content, Thickness? pad = null) =>
            new() { Content = new Border { Padding = pad ?? new Thickness(32, 26, 32, 28), Child = content } };

        static Grid HeaderRow(UIElement left, params UIElement[] right)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(left);
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var r in right) { if (r is FrameworkElement fe) fe.Margin = new Thickness(8, 0, 0, 0); sp.Children.Add(r); }
            Grid.SetColumn(sp, 1); g.Children.Add(sp);
            return g;
        }

        static FrameworkElement Section(string text, string color = "#B8B8B8", UIElement icon = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 22, 0, 8) };
            if (icon != null) { ((FrameworkElement)icon).Margin = new Thickness(0, 0, 8, 0); sp.Children.Add(icon); }
            sp.Children.Add(Ui.T(text, 15, color, FontWeights.SemiBold));
            return sp;
        }

        static string ExpiryText(Doc d)
        {
            if (d.Expiry == null) return null;
            var date = d.Expiry.Value.ToString("dd/MM/yyyy");
            if (d.ExpiryKind == "garantia") return "garantia até " + date;
            return (Reminders.DaysLeft(d) < 0 ? "venceu em " : "vence em ") + date;
        }

        static readonly System.Globalization.CultureInfo PtBr = new("pt-BR");

        // ---------------- linha de documento ----------------

        FrameworkElement DocRow(Doc d, bool showWhere = false)
        {
            var kind = Catalog.Kind(d.Kind);
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Ui.KindTile(d.Kind, 36));

            var mid = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(Ui.T(d.Name, 13));
            var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            sub.Children.Add(Ui.T(kind.Label, 11.5, kind.Color, FontWeights.SemiBold));
            var parts = new List<string>();
            if (showWhere) parts.Add(Store.PersonName(d.PersonId) + " › " + Catalog.Disp(d.Category));
            var et = ExpiryText(d);
            if (et != null) parts.Add(et);
            if (d.Info != null) parts.Add(d.Info);
            foreach (var p in parts.Take(2)) { sub.Children.Add(Ui.Dot()); sub.Children.Add(Ui.Muted(p, 11.5)); }
            mid.Children.Add(sub);
            Grid.SetColumn(mid, 1); g.Children.Add(mid);

            // à direita: etiqueta de prazo; sob o mouse, as ações
            FrameworkElement info;
            int alert = Store.Index.Settings.AlertDays;
            if (Reminders.IsDue(d, alert)) info = Ui.Badge(Reminders.WhenText(d), Reminders.DaysLeft(d) < 0 ? Red : Orange);
            else if (Reminders.IsUpcoming(d, alert)) info = Ui.Badge(Reminders.WhenText(d), Blue);
            else if (d.Expiry == null) info = Ui.Muted((d.FileDate ?? d.Added).ToString("MMM/yyyy", PtBr), 11.5);
            else info = Ui.Muted(Reminders.DaysLeft(d) < 0 ? "pago / vencido" : d.Expiry.Value.ToString("MMM/yyyy", PtBr), 11.5);
            var acts = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
            acts.Children.Add(Ui.IconButton("abrir", "Abrir com o programa do Windows", (_, e) => { OpenDoc(d); e.Handled = true; }));
            acts.Children.Add(Ui.IconButton("lapis", "Editar nome e tipo", (_, e) => { EditDoc(d); e.Handled = true; }));
            acts.Children.Add(Ui.IconButton("mover", "Mover para outra pasta", (_, e) => { MoveDoc(d); e.Handled = true; }));
            var more = Ui.IconButton("reticencias", "Mais opções", null);
            more.Click += (_, e) => { var m = DocMenu(d); m.PlacementTarget = more; m.Placement = PlacementMode.Bottom; m.IsOpen = true; e.Handled = true; };
            acts.Children.Add(more);
            var right = new Grid { VerticalAlignment = VerticalAlignment.Center, MinHeight = 32 };
            right.Children.Add(info); right.Children.Add(acts);
            info.HorizontalAlignment = HorizontalAlignment.Right; info.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(right, 2); g.Children.Add(right);

            var b = new Button { Content = g, Style = (Style)FindResource("CardBtn"), Margin = new Thickness(0, 0, 0, 5), Padding = new Thickness(12, 9, 10, 9), Cursor = System.Windows.Input.Cursors.Hand };
            b.MouseEnter += (_, __) => { acts.Visibility = Visibility.Visible; info.Visibility = Visibility.Hidden; };
            b.MouseLeave += (_, __) => { acts.Visibility = Visibility.Collapsed; info.Visibility = Visibility.Visible; };
            b.Click += (_, __) => { if (_dragged) { _dragged = false; return; } ShowPreview(d); };
            b.ContextMenu = DocMenu(d);
            MakeDraggable(b, d);
            return b;
        }

        ContextMenu DocMenu(Doc d)
        {
            var m = new ContextMenu();
            m.Items.Add(Ui.Item("Visualizar", "busca", () => ShowPreview(d)));
            m.Items.Add(Ui.Item("Abrir com o programa do Windows", "abrir", () => OpenDoc(d)));
            m.Items.Add(Ui.Item("Mover para…", "mover", () => MoveDoc(d)));
            m.Items.Add(Ui.Item("Editar nome e tipo…", "lapis", () => EditDoc(d)));
            if (d.OriginalName != null && d.OriginalName != d.Name)
                m.Items.Add(Ui.Item("Voltar ao nome original", "voltar", () =>
                {
                    d.Name = Store.UniqueName(Path.GetFileNameWithoutExtension(d.OriginalName), Path.GetExtension(d.OriginalName), d.PersonId, d.Category, d);
                    d.ManualName = true; Store.Save(); Refresh();
                }));
            m.Items.Add(Ui.Item("Tipos e cores…", "notas", () => ChooseKind(d)));
            m.Items.Add(Ui.Item("Definir vencimento…", "calendario", () => AskDate(d)));
            if (d.Expiry != null)
                m.Items.Add(Ui.Item(d.Dismissed ? "Voltar a avisar" : "Não avisar mais", d.Dismissed ? "sino" : "sinoOff", () => { d.Dismissed = !d.Dismissed; Store.Save(); Refresh(); }));
            m.Items.Add(Ui.Item("Salvar uma cópia…", "exportar", () => SaveCopy(d)));
            m.Items.Add(new Separator());
            m.Items.Add(Ui.Item("Remover do cofre", "lixeira", () => Confirm("Remover " + d.Name + "?",
                "O arquivo é apagado do cofre. Se ainda precisar dele, salve uma cópia antes.", "Remover",
                () => { Store.RemoveDoc(d); Store.Save(); Refresh(); }), Red));
            return m;
        }

        void OpenDoc(Doc d)
        {
            try
            {
                var p = Store.ExtractToTemp(d);
                Process.Start(new ProcessStartInfo(p) { UseShellExecute = true });
            }
            catch (Exception ex) { Log.Write("abrir: " + ex.Message); Info("Não deu para abrir", ex.Message); }
        }

        void SaveCopy(Doc d)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { FileName = d.Name, InitialDirectory = Scanner.DownloadsPath(), Filter = "Arquivo|*" + Path.GetExtension(d.Name) };
            if (dlg.ShowDialog(this) != true) return;
            try { Store.ExportFile(d, dlg.FileName); }
            catch (Exception ex) { Info("Não deu para salvar", ex.Message); }
        }

        void MoveDoc(Doc d)
        {
            ChooseDestination(Store.PersonById(d.PersonId), d.Category, null, (p, cat) =>
            {
                if (!Store.Index.People.Contains(p)) Store.Index.People.Add(p);
                d.PersonId = p.Id; d.Category = cat; Store.Save(); Refresh();
            });
        }

        // ---------------- arrastar documento para outra pasta ----------------

        const string DragFormat = "ArcaDoc";
        bool _dragged;

        void MakeDraggable(Button b, Doc d)
        {
            Point? start = null;
            b.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(this);
            b.PreviewMouseLeftButtonUp += (_, __) => start = null;
            b.PreviewMouseMove += (_, e) =>
            {
                if (start == null || e.LeftButton != System.Windows.Input.MouseButtonState.Pressed || _busy) return;
                var pos = e.GetPosition(this);
                if (Math.Abs(pos.X - start.Value.X) < SystemParameters.MinimumHorizontalDragDistance * 2 &&
                    Math.Abs(pos.Y - start.Value.Y) < SystemParameters.MinimumVerticalDragDistance * 2) return;
                start = null;
                _dragged = true;
                b.ReleaseMouseCapture();
                b.Opacity = 0.5;
                try { DragDrop.DoDragDrop(b, new DataObject(DragFormat, d.Id), DragDropEffects.Move); }
                finally { b.Opacity = 1; }
                // o clique que vem depois do arrasto não abre o documento
                Dispatcher.BeginInvoke(new Action(() => _dragged = false), DispatcherPriority.Input);
            };
        }

        /// <summary>Pasta que aceita documento arrastado (e arquivos soltos do Windows). Pessoa não aceita: só pastas.</summary>
        void MakeDropTarget(Button b, Person p, string cat)
        {
            b.AllowDrop = true;
            object oldTag = null;
            bool lit = false;
            bool Accepts(DragEventArgs e) =>
                Store.IsOpen && !_busy && (e.Data.GetDataPresent(DragFormat) || e.Data.GetDataPresent(DataFormats.FileDrop));
            void Light(bool on)
            {
                if (on == lit) return;
                lit = on;
                if (on) { oldTag = b.Tag; b.Tag = "drop"; } else b.Tag = oldTag;
            }
            b.DragEnter += (_, e) => { var ok = Accepts(e); e.Effects = ok ? (e.Data.GetDataPresent(DragFormat) ? DragDropEffects.Move : DragDropEffects.Copy) : DragDropEffects.None; Light(ok); e.Handled = true; };
            b.DragOver += (_, e) => { var ok = Accepts(e); e.Effects = ok ? (e.Data.GetDataPresent(DragFormat) ? DragDropEffects.Move : DragDropEffects.Copy) : DragDropEffects.None; Light(ok); e.Handled = true; };
            b.DragLeave += (_, e) => { Light(false); e.Handled = true; };
            b.Drop += (_, e) =>
            {
                Light(false);
                e.Handled = true;
                if (!Accepts(e)) return;
                if (e.Data.GetDataPresent(DragFormat))
                {
                    var id = e.Data.GetData(DragFormat) as string;
                    var d = Store.Index.Docs.FirstOrDefault(x => x.Id == id);
                    if (d == null || (d.PersonId == p.Id && d.Category == cat)) return;
                    if (!Store.Index.People.Contains(p)) Store.Index.People.Add(p);
                    d.Name = Store.UniqueName(Path.GetFileNameWithoutExtension(d.Name), Path.GetExtension(d.Name), p.Id, cat, d);
                    d.PersonId = p.Id; d.Category = cat;
                    Store.Save();
                    Dispatcher.BeginInvoke(new Action(Refresh), DispatcherPriority.Background);
                }
                else
                {
                    var files = ((string[])e.Data.GetData(DataFormats.FileDrop)).Where(File.Exists).ToList();
                    if (files.Count > 0) _ = AddFilesAsync(files, p.Id, cat);
                }
            };
        }

        // ---------------- Tudo / pessoa ----------------

        FrameworkElement AllView(string personId)
        {
            var idx = Store.Index;
            var root = new StackPanel();
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            Person only = personId == null ? null : Store.PersonById(personId);
            left.Children.Add(Ui.Title(personId == null ? "Cofre" : only?.Name ?? "Sem dono"));
            var cnt = personId == null
                ? $"{Ui.Plural(idx.Docs.Count, "documento", "documentos")} · {Ui.Plural(idx.People.Count, "pessoa", "pessoas")}"
                : Ui.Plural(idx.Docs.Count(d => only == null ? Store.PersonById(d.PersonId) == null : d.PersonId == personId), "documento", "documentos");
            var c = Ui.Muted(cnt, 12.5); c.Margin = new Thickness(12, 6, 0, 0);
            left.Children.Add(c);
            if (personId == null)
                root.Children.Add(HeaderRow(left,
                    Ui.Button("Nova pessoa", "pessoa", false, (_, __) => NewPerson()),
                    Ui.Button("Adicionar", "mais", false, (_, __) => PickFiles(null, null)),
                    Ui.Button("Procurar no PC", "busca", false, (_, __) => Go("vazio"))));
            else
                root.Children.Add(HeaderRow(left,
                    Ui.Button("Adicionar", "mais", false, (_, __) => PickFiles(only?.Id, null)),
                    Ui.Button("Procurar no PC", "busca", false, (_, __) => Go("vazio"))));

            if (personId == "" || (personId != null && only == null))
            {
                root.Children.Add(SectionWithSort("Documentos sem dono"));
                foreach (var d in SortDocs(idx.Docs.Where(d => Store.PersonById(d.PersonId) == null))) root.Children.Add(DocRow(d));
                return Page(root);
            }

            foreach (var p in OrderedPeople().Where(p => only == null || p == only))
            {
                var docs = idx.Docs.Where(d => d.PersonId == p.Id).ToList();
                var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 24, 0, 10) };
                head.Children.Add(new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Ui.B("#14FFFFFF"), Child = Ui.Glyph("pessoa", "#D0D0D0", 16) });
                var hn = Ui.T(p.Name, 17, "#F2F2F2", FontWeights.SemiBold); hn.Margin = new Thickness(10, 0, 8, 0);
                head.Children.Add(hn);
                head.Children.Add(Ui.Muted(Ui.Plural(docs.Count, "documento", "documentos"), 13));
                root.Children.Add(head);

                var grid = new UniformGrid { Columns = 4 };
                foreach (var cat in CategoriesOf(p))
                {
                    var cd = docs.Where(d => Catalog.Under(d.Category, cat)).ToList();
                    grid.Children.Add(FolderCard(p, cat, cd));
                }
                var add = new Button { Style = (Style)FindResource("CardBtn"), Margin = new Thickness(0, 0, 8, 8), Height = 92, Opacity = 0.8 };
                var addSp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                addSp.Children.Add(Ui.Glyph("mais", "#A8A8A8", 14));
                var at = Ui.Muted("Nova pasta", 12.5); at.Margin = new Thickness(8, 0, 0, 0); addSp.Children.Add(at);
                add.Content = addSp;
                var person = p;
                add.Click += (_, __) => AskText("Nova pasta para " + person.Name, "Nome da pasta", "", "Criar", input =>
                {
                    var name = Catalog.CleanName(input); if (name.Length == 0) return;
                    if (!person.ExtraCategories.Contains(name)) person.ExtraCategories.Add(name);
                    Store.Save(); Go("pasta:" + person.Id + "|" + name);
                });
                grid.Children.Add(add);
                root.Children.Add(grid);
            }

            var orphans = idx.Docs.Where(d => Store.PersonById(d.PersonId) == null).ToList();
            if (only == null && orphans.Count > 0)
            {
                root.Children.Add(Section("Sem dono"));
                foreach (var d in orphans) root.Children.Add(DocRow(d));
            }
            return Page(root);
        }

        /// <summary>Cria uma pessoa à mão (já com a pasta Pessoais) e abre a página dela.</summary>
        void NewPerson()
        {
            AskText("Nova pessoa", "Nome", "", "Criar", input =>
            {
                var name = input.Trim();
                if (name.Length == 0) return;
                var ex = Store.Index.People.FirstOrDefault(p => string.Equals(Classifier.Norm(p.Name), Classifier.Norm(name), StringComparison.Ordinal));
                if (ex != null) { Go("pessoa:" + ex.Id); return; }
                var p = new Person { Name = name };
                var key = Classifier.NameKey(name);
                if (key.Contains(' ')) p.Aliases.Add(key);
                p.ExtraCategories.Add(Catalog.Pessoais);
                Store.Index.People.Add(p);
                Store.Save();
                Go("pessoa:" + p.Id);
            });
        }

        FrameworkElement FolderCard(Person p, string cat, List<Doc> docs)
        {
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var top = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRowSpan(top, 2);
            top.Children.Add(Ui.CategoryTile(cat, 38));
            var tx = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 170 };
            tx.Children.Add(Ui.T(Catalog.Leaf(cat), 15, "#F2F2F2", FontWeights.SemiBold));
            var subs = SubfoldersOf(p, cat).Count;
            tx.Children.Add(Ui.Muted(Ui.Plural(docs.Count, "documento", "documentos") + (subs > 0 ? " · " + Ui.Plural(subs, "subpasta", "subpastas") : ""), 12.5));
            top.Children.Add(tx);
            g.Children.Add(top);
            int alert = Store.Index.Settings.AlertDays;
            var due = docs.Where(d => Reminders.IsDue(d, alert)).OrderBy(Reminders.DaysLeft).ToList();
            if (due.Count > 0)
            {
                bool late = due.Any(d => Reminders.DaysLeft(d) < 0);
                var bt = due.Count == 1
                    ? (late ? Catalog.Kind(due[0].Kind).Label + " vencido" : Catalog.Kind(due[0].Kind).Label + " " + Reminders.WhenText(due[0]))
                    : $"{due.Count} vencendo";
                if (bt.Length > 24) bt = due.Count == 1 ? (late ? "1 vencido" : "1 vencendo") : bt;
                var badge = Ui.Badge(bt, late ? Red : Orange);
                badge.HorizontalAlignment = HorizontalAlignment.Right;
                Grid.SetRow(badge, 1); g.Children.Add(badge);
            }
            var b = new Button { Content = g, Style = (Style)FindResource("CardBtn"), Margin = new Thickness(0, 0, 8, 8), Height = 92 };
            b.Click += (_, __) => Go("pasta:" + p.Id + "|" + cat);
            b.ContextMenu = CategoryMenu(p, cat);
            MakeDropTarget(b, p, cat);
            return b;
        }

        // ---------------- pasta ----------------

        FrameworkElement FolderView(string key)
        {
            var bar = key.IndexOf('|');
            var p = Store.PersonById(bar < 0 ? key : key.Substring(0, bar));
            var cat = bar < 0 ? Catalog.Outros : key.Substring(bar + 1);
            if (p == null) return AllView(null);
            var docs = Store.Index.Docs.Where(d => d.PersonId == p.Id && d.Category == cat).ToList();
            var all = Store.Index.Docs.Where(d => d.PersonId == p.Id && Catalog.Under(d.Category, cat)).ToList();
            var root = new StackPanel();

            // caminho: Kevin › Veículos › Moto
            var crumb = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            Button Crumb(string text, string page)
            {
                var b = new Button { Style = (Style)FindResource("IconBtn"), Width = double.NaN, Height = 22, Padding = new Thickness(4, 0, 4, 0), Content = Ui.Muted(text, 12.5), Cursor = System.Windows.Input.Cursors.Hand };
                b.Click += (_, __) => Go(page);
                return b;
            }
            crumb.Children.Add(Crumb(p.Name, "pessoa:" + p.Id));
            var segs = cat.Split('/');
            for (int i = 0; i < segs.Length - 1; i++)
            {
                crumb.Children.Add(Ui.Glyph("direita", "#7A7A7A", 10));
                crumb.Children.Add(Crumb(segs[i], "pasta:" + p.Id + "|" + string.Join("/", segs.Take(i + 1))));
            }
            crumb.Children.Add(Ui.Glyph("direita", "#7A7A7A", 10));
            root.Children.Add(crumb);

            var left = new StackPanel { Orientation = Orientation.Horizontal };
            left.Children.Add(Ui.CategoryTile(cat, 34));
            var t = Ui.Title(Catalog.Leaf(cat)); t.Margin = new Thickness(12, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(t);
            var ren = Ui.IconButton("lapis", "Renomear pasta", (_, __) => RenameCategory(p, cat));
            ren.Margin = new Thickness(6, 0, 0, 0); ren.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(ren);
            root.Children.Add(HeaderRow(left,
                Ui.Button("Nova subpasta", "pasta", false, (_, __) => NewSubfolder(p, cat)),
                Ui.Button("Adicionar", "mais", false, (_, __) => PickFiles(p.Id, cat)),
                Ui.Button("Baixar (.zip)", "zip", false, (_, __) => ExportZip(all, "Arca-" + p.Name + "-" + Catalog.Leaf(cat), false))));

            var subs = SubfoldersOf(p, cat);
            if (subs.Count > 0)
            {
                root.Children.Add(Section("Pastas"));
                var grid = new UniformGrid { Columns = 4 };
                foreach (var sc in subs) grid.Children.Add(FolderCard(p, sc, Store.Index.Docs.Where(d => d.PersonId == p.Id && Catalog.Under(d.Category, sc)).ToList()));
                root.Children.Add(grid);
            }

            if (docs.Count == 0)
            {
                if (subs.Count == 0)
                {
                    var e = Ui.Muted("Nenhum documento aqui ainda. Arraste arquivos para esta janela ou use Adicionar.", 13);
                    e.Margin = new Thickness(2, 28, 0, 0);
                    root.Children.Add(e);
                }
                return Page(root);
            }
            int alert = Store.Index.Settings.AlertDays;
            if (Store.Index.Settings.SortBy != "padrao")
            {
                root.Children.Add(SectionWithSort("Documentos"));
                foreach (var d in SortDocs(docs)) root.Children.Add(DocRow(d));
                return Page(root);
            }
            var due = docs.Where(d => Reminders.IsDue(d, alert)).OrderBy(Reminders.DaysLeft).ToList();
            var rest = docs.Except(due).OrderBy(d => d.Expiry == null).ThenBy(d => d.Expiry).ThenByDescending(d => d.FileDate ?? d.Added).ToList();
            if (due.Count > 0)
            {
                root.Children.Add(SectionWithSort("Vencendo"));
                foreach (var d in due) root.Children.Add(DocRow(d));
            }
            root.Children.Add(due.Count > 0 ? Section("Em dia") : SectionWithSort("Documentos"));
            foreach (var d in rest) root.Children.Add(DocRow(d));
            return Page(root);
        }

        // ---------------- ordem dos documentos ----------------

        static readonly (string key, string label)[] SortOptions =
            { ("padrao", "Vencimento"), ("nome", "Nome"), ("tipo", "Tipo"), ("extensao", "Extensão"), ("data", "Data") };

        /// <summary>Ordem natural: "Parcela 2" vem antes de "Parcela 10"; sem diferença de maiúscula e acento.</summary>
        public static int NaturalCompare(string a, string b)
        {
            a ??= ""; b ??= "";
            var ra = System.Text.RegularExpressions.Regex.Split(a, @"(\d+)");
            var rb = System.Text.RegularExpressions.Regex.Split(b, @"(\d+)");
            for (int i = 0; i < Math.Min(ra.Length, rb.Length); i++)
            {
                int c;
                bool na = ra[i].Length > 0 && char.IsDigit(ra[i][0]), nb = rb[i].Length > 0 && char.IsDigit(rb[i][0]);
                if (na && nb)
                {
                    var ta = ra[i].TrimStart('0'); var tb = rb[i].TrimStart('0');
                    c = ta.Length != tb.Length ? ta.Length.CompareTo(tb.Length) : string.CompareOrdinal(ta, tb);
                }
                else c = PtBr.CompareInfo.Compare(ra[i], rb[i], System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace);
                if (c != 0) return c;
            }
            return ra.Length.CompareTo(rb.Length);
        }

        static List<Doc> SortDocs(IEnumerable<Doc> docs)
        {
            var s = Store.Index.Settings;
            var cmp = Comparer<string>.Create(NaturalCompare);
            IOrderedEnumerable<Doc> o = s.SortBy switch
            {
                "tipo" => docs.OrderBy(d => Catalog.Kind(d.Kind).Label, cmp).ThenBy(d => d.Name, cmp),
                "extensao" => docs.OrderBy(d => Path.GetExtension(d.Name).ToLowerInvariant(), cmp).ThenBy(d => d.Name, cmp),
                "data" => docs.OrderBy(d => d.FileDate ?? d.Added).ThenBy(d => d.Name, cmp),
                "nome" => docs.OrderBy(d => d.Name, cmp),
                _ => docs.OrderBy(d => d.Expiry == null).ThenBy(d => d.Expiry).ThenBy(d => d.Name, cmp),
            };
            var l = o.ToList();
            if (s.SortDesc) l.Reverse();
            return l;
        }

        /// <summary>"Ordenar: Nome ▾" e a seta de crescente/decrescente, à direita do título da seção.</summary>
        FrameworkElement SectionWithSort(string title)
        {
            var s = Store.Index.Settings;
            var g = new Grid { Margin = new Thickness(2, 20, 0, 14) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = Ui.T(title, 15, "#B8B8B8", FontWeights.SemiBold); t.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(t);
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var lbl = Ui.Muted("Ordenar por", 12); lbl.Margin = new Thickness(0, 0, 8, 0); lbl.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(lbl);
            var cur = SortOptions.FirstOrDefault(o => o.key == s.SortBy).label ?? "Vencimento";
            var bsp = new StackPanel { Orientation = Orientation.Horizontal };
            bsp.Children.Add(Ui.T(cur, 12.5));
            var ch = Ui.Glyph("baixo", "#A8A8A8", 10); ch.Margin = new Thickness(8, 0, 0, 0); bsp.Children.Add(ch);
            var by = new Button { Style = (Style)FindResource("Btn"), Height = 30, Padding = new Thickness(12, 0, 10, 0), Content = bsp };
            by.Click += (_, __) =>
            {
                var m = new ContextMenu();
                foreach (var (key, label) in SortOptions)
                {
                    var k = key;
                    m.Items.Add(Ui.Item(label, k == s.SortBy ? "check" : null, () => { s.SortBy = k; Store.Save(); Refresh(); }));
                }
                m.PlacementTarget = by; m.Placement = PlacementMode.Bottom; m.IsOpen = true;
            };
            sp.Children.Add(by);
            if (s.SortBy != "padrao")
            {
                // mesmo estilo do seletor ao lado (fundo e hover iguais)
                var dir = new Button
                {
                    Style = (Style)FindResource("Btn"), Width = 30, Height = 30, Padding = new Thickness(0), Margin = new Thickness(6, 0, 0, 0),
                    Content = Ui.Glyph(s.SortDesc ? "baixo" : "cima", "#D0D0D0", 12),
                    ToolTip = s.SortDesc ? "Decrescente (Z → A, 9 → 0)" : "Crescente (A → Z, 0 → 9)"
                };
                dir.Click += (_, __) => { s.SortDesc = !s.SortDesc; Store.Save(); Refresh(); };
                sp.Children.Add(dir);
            }
            Grid.SetColumn(sp, 1); g.Children.Add(sp);
            return g;
        }

        // ---------------- vencendo ----------------

        FrameworkElement DueView()
        {
            var idx = Store.Index;
            int alert = idx.Settings.AlertDays;
            var root = new StackPanel();
            var pill = Ui.Button($"Avisar {alert} dias antes", "sino", false, null);
            pill.Click += (_, __) =>
            {
                var m = new ContextMenu();
                foreach (var n in new[] { 7, 15, 30, 60, 90 })
                    m.Items.Add(Ui.Item($"{n} dias antes", n == alert ? "check" : null, () => { idx.Settings.AlertDays = n; Store.Save(); Refresh(); }));
                m.PlacementTarget = pill; m.Placement = PlacementMode.Bottom; m.IsOpen = true;
            };
            root.Children.Add(HeaderRow(Ui.Title("Vencendo"), pill));

            var due = idx.Docs.Where(d => Reminders.IsDue(d, alert)).OrderBy(Reminders.DaysLeft).ToList();
            var late = due.Where(d => Reminders.DaysLeft(d) < 0).ToList();
            var soon = due.Except(late).ToList();
            var later = idx.Docs.Where(d => Reminders.IsUpcoming(d, alert)).OrderBy(Reminders.DaysLeft).ToList();
            if (due.Count == 0 && later.Count == 0)
            {
                var sp = new StackPanel { Margin = new Thickness(0, 80, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                var ok = Ui.Tile("check", Green, 48); ok.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(ok);
                var tt = Ui.T("Nada vencendo", 15, "#F2F2F2", FontWeights.SemiBold); tt.Margin = new Thickness(0, 14, 0, 4); tt.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(tt);
                var ms = Ui.Muted("Nos próximos 90 dias não vence nenhum documento, boleto ou garantia.", 12.5); ms.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(ms);
                root.Children.Add(sp);
                return Page(root);
            }
            if (late.Count > 0) { root.Children.Add(Section("Vencidos", Red)); foreach (var d in late) root.Children.Add(DocRow(d, true)); }
            if (soon.Count > 0) { root.Children.Add(Section($"Próximos {alert} dias")); foreach (var d in soon) root.Children.Add(DocRow(d, true)); }
            if (later.Count > 0) { root.Children.Add(Section("Próximos 90 dias")); foreach (var d in later) root.Children.Add(DocRow(d, true)); }
            return Page(root);
        }

        // ---------------- busca ----------------

        FrameworkElement SearchView(string q)
        {
            var nq = Classifier.Norm(q);
            var words = nq.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var hits = Store.Index.Docs.Where(d =>
            {
                var hay = Classifier.Norm($"{d.Name} {d.OriginalName} {Catalog.Kind(d.Kind).Label} {Store.PersonName(d.PersonId)} {d.Category} {d.Info}");
                return words.All(w => hay.Contains(w));
            }).OrderBy(d => d.Name).ToList();
            var root = new StackPanel();
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            left.Children.Add(Ui.Title("Resultados"));
            var c = Ui.Muted(Ui.Plural(hits.Count, "documento", "documentos"), 12.5); c.Margin = new Thickness(12, 6, 0, 0);
            left.Children.Add(c);
            root.Children.Add(left);
            var sp = new StackPanel { Margin = new Thickness(0, 18, 0, 0) };
            foreach (var d in hits.Take(200)) sp.Children.Add(DocRow(d, true));
            if (hits.Count == 0) sp.Children.Add(Ui.Muted("Nada encontrado para \"" + q + "\".", 13));
            root.Children.Add(sp);
            return Page(root);
        }

        // ---------------- vazio / onde procurar ----------------

        FrameworkElement EmptyView()
        {
            bool empty = Store.Index.Docs.Count == 0;
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, empty ? 40 : 10, 0, 0), MaxWidth = 600 };
            var logo = Ui.Logo(empty ? 76 : 60); logo.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(logo);
            var t = Ui.Title(empty ? "Seu cofre está vazio" : "Procurar documentos no PC", 20);
            t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 18, 0, 8);
            sp.Children.Add(t);
            var d = new TextBlock
            {
                Text = "Procure no PC por documentos pessoais, comprovantes, boletos, notas fiscais, contratos e escrituras. Tudo é separado por pessoa e por tipo.",
                TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = Ui.B("#A8A8A8"), FontSize = 13, MaxWidth = 480, LineHeight = 19
            };
            sp.Children.Add(d);

            var kinds = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) };
            foreach (var (k, n) in new[] { ("id", "Documentos"), ("casa", "Comprovantes"), ("boleto", "Boletos"), ("nota", "Notas fiscais"), ("contrato", "Contratos"), ("escritura", "Escrituras") })
            {
                var col = new StackPanel { Width = 86 };
                var colors = new Dictionary<string, string> { ["id"] = "#4CC2FF", ["casa"] = "#6CCB5F", ["boleto"] = "#FFB04C", ["nota"] = "#2DD4BF", ["contrato"] = "#C9A0FF", ["escritura"] = "#F2C94C" };
                var tile = Ui.Tile(k, colors[k], 40); tile.HorizontalAlignment = HorizontalAlignment.Center;
                col.Children.Add(tile);
                var l = Ui.T(n, 11.5, "#BDBDBD"); l.HorizontalAlignment = HorizontalAlignment.Center; l.Margin = new Thickness(0, 7, 0, 0);
                col.Children.Add(l);
                kinds.Children.Add(col);
            }
            sp.Children.Add(kinds);

            // onde procurar
            var roots = Scanner.DefaultRoots();
            var wrap = new WrapPanel();
            void AddRoot(ScanRoot r)
            {
                var cb = new CheckBox { Style = (Style)FindResource("Chk"), IsChecked = r.Checked };
                var lbl = new StackPanel { Orientation = Orientation.Horizontal };
                lbl.Children.Add(Ui.Glyph("pasta", r.Color, 14));
                var lt = Ui.T(r.Name, 12.5, "#E6E6E6"); lt.Margin = new Thickness(6, 0, 0, 0); lbl.Children.Add(lt);
                cb.Content = lbl;
                cb.ToolTip = r.Path;
                cb.Checked += (_, __) => r.Checked = true;
                cb.Unchecked += (_, __) => r.Checked = false;
                var pill = new Border { CornerRadius = new CornerRadius(4), Background = Ui.B("#0FFFFFFF"), BorderBrush = Ui.B("#1AFFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(9, 5, 11, 5), Margin = new Thickness(0, 0, 8, 8), Child = cb };
                wrap.Children.Insert(Math.Max(0, wrap.Children.Count - 1), pill);
            }
            var pick = new Button { Style = (Style)FindResource("Btn"), Height = 30, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(10, 0, 12, 0) };
            var pickSp = new StackPanel { Orientation = Orientation.Horizontal };
            pickSp.Children.Add(Ui.Glyph("mais", "#D0D0D0", 13));
            var pt = Ui.T("Escolher pasta…", 12.5, "#E6E6E6"); pt.Margin = new Thickness(6, 0, 0, 0); pickSp.Children.Add(pt);
            pick.Content = pickSp;
            pick.Click += (_, __) =>
            {
                var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Escolher pasta para procurar", Multiselect = true };
                if (dlg.ShowDialog(this) != true) return;
                foreach (var f in dlg.FolderNames)
                {
                    if (roots.Any(r => string.Equals(r.Path, f, StringComparison.OrdinalIgnoreCase))) continue;
                    var r = new ScanRoot { Name = System.IO.Path.GetFileName(f.TrimEnd('\\')) is { Length: > 0 } nm ? nm : f, Path = f, Color = "#F2B532", Checked = true };
                    roots.Add(r); AddRoot(r);
                }
            };
            wrap.Children.Add(pick);
            foreach (var r in roots) AddRoot(r);
            var card = new StackPanel();
            card.Children.Add(Ui.T("Onde procurar", 13, "#F2F2F2", FontWeights.SemiBold));
            wrap.Margin = new Thickness(0, 12, 0, -8);
            card.Children.Add(wrap);
            var cardB = Ui.Card(card, new Thickness(18, 16, 18, 16));
            cardB.Margin = new Thickness(0, 26, 0, 0); cardB.Width = 580;
            sp.Children.Add(cardB);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) };
            var go = Ui.Button("Procurar no PC", "busca", true, (_, __) =>
            {
                var sel = roots.Where(r => r.Checked).Select(r => r.Path).ToList();
                if (sel.Count > 0) StartScan(sel);
            });
            go.Padding = new Thickness(20, 0, 20, 0);
            btns.Children.Add(go);
            var add = Ui.Button("Adicionar arquivos", "mais", false, (_, __) => PickFiles(null, null));
            add.Margin = new Thickness(8, 0, 0, 0);
            btns.Children.Add(add);
            sp.Children.Add(btns);
            return Page(sp, new Thickness(32, 30, 32, 30));
        }

        // ---------------- varredura ----------------

        CancellationTokenSource _scanCts;

        void CancelScan() { try { _scanCts?.Cancel(); } catch { } }

        static readonly (string name, string glyph, string color, string[] kinds)[] Groups =
        {
            ("Documentos", "id", "#4CC2FF", new[] { "rg", "cnh", "cpf", "passaporte", "certidao", "titulo", "diploma", "reservista", "sus", "pis", "conselho", "estrangeiro", "estudante", "docpessoal" }),
            ("Casa", "casa", "#6CCB5F", new[] { "comprovante", "iptu", "condominio", "escritura" }),
            ("Boletos", "boleto", "#FFB04C", new[] { "boleto", "ipva", "multa", "pagamento", "extrato" }),
            ("Notas", "nota", "#2DD4BF", new[] { "notafiscal", "garantia" }),
            ("Contratos", "contrato", "#C9A0FF", new[] { "contrato", "apolice", "crlv" }),
            ("Outros", "saude", "#FF7A7A", new[] { "saude", "trabalho", "imposto", "curso", "escolar", "outro" }),
        };

        async void StartScan(List<string> roots, List<string> files = null, string presetPerson = null, string presetCat = null)
        {
            _busy = true;
            _scanCts = new CancellationTokenSource();
            var prog = new ScanProgress();
            var root = new StackPanel();
            var title = Ui.Title(files != null ? "Lendo os arquivos…" : "Procurando documentos…");
            var current = Ui.Muted("Listando as pastas…", 12.5); current.Margin = new Thickness(0, 6, 0, 0);
            var leftHead = new StackPanel(); leftHead.Children.Add(title); leftHead.Children.Add(current);
            var stop = Ui.Button("Parar", null, false, (_, __) => CancelScan());
            root.Children.Add(HeaderRow(leftHead, stop));

            var barRow = new Grid { Margin = new Thickness(0, 18, 0, 0) };
            barRow.ColumnDefinitions.Add(new ColumnDefinition());
            barRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var track = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Ui.B("#1FFFFFFF"), VerticalAlignment = VerticalAlignment.Center };
            var ind = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Ui.B(Blue), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            var trackGrid = new Grid(); trackGrid.Children.Add(track); trackGrid.Children.Add(ind);
            barRow.Children.Add(trackGrid);
            var count = Ui.T("", 12, "#BDBDBD"); count.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetColumn(count, 1); barRow.Children.Add(count);
            root.Children.Add(barRow);

            var counters = new UniformGrid { Columns = 6, Margin = new Thickness(0, 22, 0, 0) };
            var nums = new Dictionary<string, TextBlock>();
            foreach (var g in Groups)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(Ui.Tile(g.glyph, g.color, 32));
                var tx = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                var n = Ui.T("0", 18, "#F2F2F2", FontWeights.SemiBold); nums[g.name] = n;
                tx.Children.Add(n); tx.Children.Add(Ui.Muted(g.name, 11.5));
                sp.Children.Add(tx);
                var card = Ui.Card(sp, new Thickness(12, 10, 8, 10)); card.Margin = new Thickness(0, 0, 8, 0);
                counters.Children.Add(card);
            }
            root.Children.Add(counters);
            root.Children.Add(Section("Encontrados agora"));
            var recent = new StackPanel();
            root.Children.Add(recent);
            Show(Page(root));

            var found = new List<Found>();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            timer.Tick += (_, __) =>
            {
                int done, total; string cur;
                lock (prog) { done = prog.Done; total = prog.Total; cur = prog.Current; }
                if (total > 0)
                {
                    count.Text = $"{done:N0} de {total:N0} arquivos".Replace(",", ".");
                    ind.Width = Math.Max(0, trackGrid.ActualWidth * done / Math.Max(1, total));
                    if (cur != null) current.Text = "Lendo " + ShortPath(cur);
                }
                while (prog.NewFound.TryDequeue(out var f))
                {
                    found.Add(f);
                    var g = Groups.FirstOrDefault(x => x.kinds.Contains(f.Kind));
                    if (g.name != null) nums[g.name].Text = found.Count(x => g.kinds.Contains(x.Kind)).ToString();
                    recent.Children.Insert(0, FoundMini(f));
                    if (recent.Children.Count > 7) recent.Children.RemoveAt(7);
                    for (int i = 0; i < recent.Children.Count; i++) recent.Children[i].Opacity = i < 4 ? 1 : 1 - (i - 3) * 0.22;
                }
            };
            timer.Start();

            List<Found> result;
            try
            {
                result = await Scanner.RunAsync(roots, files, prog, _scanCts.Token);
            }
            catch (OperationCanceledException)
            {
                // parou: fica com o que já achou
                result = found.GroupBy(f => f.Hash).Select(g => g.First()).ToList();
                People.Assign(result);
            }
            catch (Exception ex)
            {
                Log.Write("varredura: " + ex);
                result = found.GroupBy(f => f.Hash).Select(g => g.First()).ToList();
                People.Assign(result);
            }
            finally { timer.Stop(); }

            if (!Store.IsOpen) { _busy = false; return; }

            if (presetPerson != null)
            {
                var p = Store.PersonById(presetPerson);
                foreach (var f in result) { f.Person = p; f.Category = presetCat ?? f.Category; f.Selected = true; }
                await ImportAsync(result);
                return;
            }
            ShowResults(result);
        }

        static string ShortPath(string p)
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (p.StartsWith(home, StringComparison.OrdinalIgnoreCase)) p = p.Substring(home.Length).TrimStart('\\');
            return p.Replace("\\", " › ");
        }

        static string WhereText(Found f)
        {
            var dir = System.IO.Path.GetDirectoryName(f.Path) ?? "";
            return ShortPath(dir);
        }

        FrameworkElement FoundMini(Found f)
        {
            var k = Catalog.Kind(f.Kind);
            var g = new StackPanel { Orientation = Orientation.Horizontal };
            g.Children.Add(Ui.KindTile(f.Kind, 32));
            var tx = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tx.Children.Add(Ui.T(f.Name, 13));
            var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            sub.Children.Add(Ui.T(k.Label, 11.5, k.Color, FontWeights.SemiBold));
            sub.Children.Add(Ui.Dot());
            sub.Children.Add(Ui.Muted(WhereText(f), 11.5));
            tx.Children.Add(sub);
            g.Children.Add(tx);
            var c = Ui.Card(g, new Thickness(12, 8, 12, 8)); c.Margin = new Thickness(0, 0, 0, 5);
            Ui.Enter(c, 8, 180);
            return c;
        }

        // ---------------- resultados ----------------

        readonly List<(Found, CheckBox)> _foundChecks = new();

        void ShowResults(List<Found> list)
        {
            _busy = true;
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(64) });
            var root = new StackPanel();

            if (list.Count == 0)
            {
                _busy = false;
                var sp = new StackPanel { Margin = new Thickness(0, 90, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                var t = Ui.Title("Nenhum documento novo encontrado", 18); t.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(t);
                var m = Ui.Muted("Tente outras pastas ou adicione os arquivos à mão.", 13); m.HorizontalAlignment = HorizontalAlignment.Center; m.Margin = new Thickness(0, 8, 0, 18);
                sp.Children.Add(m);
                var back = Ui.Button("Voltar", null, false, (_, __) => Go(Store.Index.Docs.Count == 0 ? "vazio" : "tudo"));
                back.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(back);
                Show(Page(sp));
                return;
            }

            root.Children.Add(Ui.Title(list.Count == 1 ? "Encontramos 1 documento" : $"Encontramos {list.Count} documentos"));
            var subt = Ui.Muted("Confira onde cada um vai ficar antes de guardar.", 13); subt.Margin = new Thickness(0, 6, 0, 0);
            root.Children.Add(subt);

            var footerCount = Ui.Muted("", 12.5);
            footerCount.VerticalAlignment = VerticalAlignment.Center;
            _foundChecks.Clear();
            Button toggle = null;
            void UpdateCount()
            {
                int n = list.Count(f => f.Selected);
                footerCount.Text = $"{n} de {list.Count} selecionados";
                if (toggle != null) toggle.Content = n == list.Count ? "Desmarcar tudo" : "Selecionar tudo";
            }

            var me = Store.Index.People.FirstOrDefault(p => p.IsMe);
            var groups = list.GroupBy(f => (f.Person, f.Category))
                .OrderBy(g => g.Key.Person == null)
                .ThenByDescending(g => g.Key.Person?.IsMe == true)
                .ThenBy(g => g.Key.Person?.Name)
                .ThenBy(g => Catalog.CategoryOrder(g.Key.Category));
            foreach (var g in groups)
            {
                var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 20, 0, 8) };
                var ci = Catalog.Category(g.Key.Category);
                if (g.Key.Person == null)
                {
                    head.Children.Add(Ui.Glyph("pessoa", "#B8B8B8", 16));
                    var h = Ui.T("Sem dono definido", 14.5, "#D0D0D0", FontWeights.SemiBold); h.Margin = new Thickness(8, 0, 0, 0); head.Children.Add(h);
                    var hc = Ui.Muted($" · {Catalog.Disp(g.Key.Category)}", 12.5); head.Children.Add(hc);
                }
                else
                {
                    head.Children.Add(Ui.Glyph(ci.Glyph, ci.Color, 16));
                    var h = Ui.T($"{g.Key.Person.Name}  ›  {Catalog.Disp(g.Key.Category)}", 14.5, "#D0D0D0", FontWeights.SemiBold); h.Margin = new Thickness(8, 0, 0, 0); head.Children.Add(h);
                }
                var cnt = Ui.Muted($" · {g.Count()}", 12.5); cnt.Margin = new Thickness(4, 0, 0, 0); head.Children.Add(cnt);
                root.Children.Add(head);
                foreach (var f in g.OrderBy(f => f.Name)) root.Children.Add(FoundRow(f, list, UpdateCount));
            }
            var scroll = Page(root);
            grid.Children.Add(scroll);

            var footer = new Border { BorderBrush = Ui.B("#12FFFFFF"), BorderThickness = new Thickness(0, 1, 0, 0), Background = Ui.B("#1A000000"), Padding = new Thickness(32, 0, 32, 0) };
            var fg = new Grid();
            fg.ColumnDefinitions.Add(new ColumnDefinition());
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            toggle = Ui.Button("Desmarcar tudo", null, false, (_, __) =>
            {
                bool all = list.All(f => f.Selected);
                foreach (var (f, c) in _foundChecks) { f.Selected = !all; c.IsChecked = !all; }
                UpdateCount();
            });
            toggle.MinWidth = 130;
            left.Children.Add(toggle);
            footerCount.Margin = new Thickness(14, 0, 0, 0);
            left.Children.Add(footerCount);
            fg.Children.Add(left);
            var fb = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            fb.Children.Add(Ui.Button("Ignorar todos", null, false, (_, __) => { _busy = false; Go(Store.Index.Docs.Count == 0 ? "vazio" : "tudo"); }));
            var save = Ui.Button("Guardar no cofre", null, true, async (_, __) => await ImportAsync(list));
            save.Margin = new Thickness(8, 0, 0, 0);
            fb.Children.Add(save);
            Grid.SetColumn(fb, 1); fg.Children.Add(fb);
            footer.Child = fg;
            Grid.SetRow(footer, 1); grid.Children.Add(footer);
            UpdateCount();
            Show(grid);
        }

        FrameworkElement FoundRow(Found f, List<Found> all, Action changed)
        {
            var k = Catalog.Kind(f.Kind);
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var cb = new CheckBox { Style = (Style)FindResource("Chk"), IsChecked = f.Selected, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            g.Children.Add(cb);
            var tile = Ui.KindTile(f.Kind, 32); Grid.SetColumn(tile, 1); g.Children.Add(tile);
            var mid = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(Ui.T(f.Name, 13));
            var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            sub.Children.Add(Ui.T(k.Label, 11.5, k.Color, FontWeights.SemiBold));
            string extra = f.Expiry != null
                ? (f.ExpiryKind == "garantia" ? "garantia até " : "vence em ") + f.Expiry.Value.ToString("dd/MM/yyyy")
                : f.Info ?? (f.PersonName != null ? "nome no documento: " + f.PersonName : null);
            if (extra != null) { sub.Children.Add(Ui.Dot()); sub.Children.Add(Ui.Muted(extra, 11.5)); }
            mid.Children.Add(sub);
            // de onde veio: pasta onde está + nome real do arquivo
            var src = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
            src.Children.Add(Ui.Glyph("pasta", "#8A8A8A", 11));
            var folder = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(f.Path) ?? "") ?? "";
            var srcT = Ui.Muted((folder.Length > 0 ? folder + " › " : "") + (f.FileName ?? System.IO.Path.GetFileName(f.Path)), 11.5);
            srcT.Margin = new Thickness(6, 0, 0, 0);
            src.Children.Add(srcT);
            mid.Children.Add(src);
            Grid.SetColumn(mid, 2); g.Children.Add(mid);

            var destText = Ui.T(Dest(f), 12, "#E6E6E6");
            var destSp = new StackPanel { Orientation = Orientation.Horizontal };
            destSp.Children.Add(Ui.Glyph("pasta", "#B8B8B8", 13));
            destText.Margin = new Thickness(7, 0, 7, 0); destText.MaxWidth = 220;
            destSp.Children.Add(destText);
            destSp.Children.Add(Ui.Glyph("baixo", "#A8A8A8", 10));
            var dest = new Button { Style = (Style)FindResource("Btn"), Height = 28, Padding = new Thickness(10, 0, 10, 0), Content = destSp };
            dest.Click += (_, __) =>
            {
                var m = new ContextMenu();
                var people = Store.Index.People.Concat(all.Select(x => x.Person).Where(p => p != null)).Distinct().ToList();
                var opts = new List<(Person, string)>();
                foreach (var p in people)
                {
                    var cats = AllFoldersOf(p)
                        .Concat(all.Where(x => x.Person == p).Select(x => x.Category)).Append(f.Category).Distinct().OrderBy(c => Catalog.CategoryOrder(Catalog.Top(c))).ThenBy(c => c);
                    foreach (var c in cats) opts.Add((p, c));
                }
                foreach (var (p, c) in opts.Take(20))
                {
                    var ci = Catalog.Category(c);
                    bool cur = f.Person == p && f.Category == c;
                    m.Items.Add(Ui.Item($"{p.Name} › {Catalog.Disp(c)}", ci.Glyph, () => { f.Person = p; f.Category = c; f.Selected = true; cb.IsChecked = true; destText.Text = Dest(f); changed(); }, ci.Color));
                    if (cur) ((MenuItem)m.Items[^1]).FontWeight = FontWeights.SemiBold;
                }
                if (opts.Count > 0) m.Items.Add(new Separator());
                m.Items.Add(Ui.Item("Outra pasta ou pessoa…", "mais", () => ChooseDestination(f.Person, f.Category, all.Select(x => x.Person).Where(p => p != null).Distinct().ToList(), (p, c) =>
                {
                    f.Person = p; f.Category = c; f.Selected = true; cb.IsChecked = true; destText.Text = Dest(f); changed();
                })));
                m.PlacementTarget = dest; m.Placement = PlacementMode.Bottom; m.IsOpen = true;
            };
            var showB = Ui.IconButton("abrir", "Mostrar na pasta do Windows", (_, e) =>
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + f.Path + "\"") { UseShellExecute = true }); } catch { }
                e.Handled = true;
            });
            showB.Margin = new Thickness(0, 0, 6, 0); showB.VerticalAlignment = VerticalAlignment.Center;
            var rightSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            rightSp.Children.Add(showB);
            rightSp.Children.Add(dest);
            Grid.SetColumn(rightSp, 3); g.Children.Add(rightSp);

            _foundChecks.Add((f, cb));
            cb.Checked += (_, __) => { f.Selected = true; changed(); };
            cb.Unchecked += (_, __) => { f.Selected = false; changed(); };
            var card = new Button { Content = g, Style = (Style)FindResource("CardBtn"), Margin = new Thickness(0, 0, 0, 5), Padding = new Thickness(12, 9, 10, 9) };
            // o clique do próprio quadradinho (ou de outro botão da linha) sobe até aqui: só o clique no cartão alterna
            card.Click += (_, e) => { if (e.OriginalSource == card) cb.IsChecked = !(cb.IsChecked == true); };
            card.MouseDoubleClick += (_, e) => { try { Process.Start(new ProcessStartInfo(f.Path) { UseShellExecute = true }); } catch { } e.Handled = true; };
            card.ToolTip = f.Path;
            return card;
        }

        static string Dest(Found f) => f.Person == null ? "Escolher pasta" : $"{f.Person.Name} › {Catalog.Disp(f.Category)}";

        // ---------------- guardar ----------------

        async Task ImportAsync(List<Found> list)
        {
            var sel = list.Where(f => f.Selected).ToList();
            if (sel.Count == 0) { _busy = false; Go(Store.Index.Docs.Count == 0 ? "vazio" : "tudo"); return; }
            _busy = true;
            var label = Ui.Muted("", 12.5);
            ShowDialog(Ui.T("Guardando no cofre…", 13), null, 380, label);
            var docs = new List<Doc>();
            var fails = 0;
            foreach (var f in sel)
                if (f.Person != null && !Store.Index.People.Contains(f.Person)) Store.Index.People.Add(f.Person);
            var batch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await Task.Run(() =>
            {
                int i = 0;
                foreach (var f in sel)
                {
                    i++;
                    var n = i;
                    Dispatcher.BeginInvoke(new Action(() => label.Text = $"{n} de {sel.Count}"));
                    try
                    {
                        var d = new Doc
                        {
                            Name = Store.UniqueName(Path.GetFileNameWithoutExtension(f.Name), Path.GetExtension(f.Name), f.Person?.Id, f.Category ?? Catalog.Outros, null,
                                batch.Where(x => x.StartsWith((f.Person?.Id ?? "-") + "|" + (f.Category ?? Catalog.Outros) + "|")).Select(x => x.Substring(x.LastIndexOf('|') + 1))),
                            OriginalName = f.FileName, Kind = f.Kind, PersonId = f.Person?.Id, Category = f.Category ?? Catalog.Outros, Expiry = f.Expiry,
                            ExpiryKind = f.ExpiryKind, Info = f.Info, Hash = f.Hash, FileDate = f.FileDate,
                            Originals = new List<string> { f.Path }.Concat(f.Duplicates).ToList(), OriginalsPending = true
                        };
                        Store.AddFile(f.Path, d);
                        batch.Add((d.PersonId ?? "-") + "|" + d.Category + "|" + d.Name);
                        docs.Add(d);
                    }
                    catch (Exception ex) { fails++; Log.Write("guardar: " + ex.GetType().Name); }
                }
                Store.Save();
            });
            CloseDialog();
            _busy = false;
            if (!Store.IsOpen) return;
            Go("tudo");
            if (docs.Count > 0) AskOriginals(docs, fails);
            else Info("Nada foi guardado", "Não consegui ler os arquivos escolhidos.");
        }

        void PickFiles(string personId, string cat)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Multiselect = true, Title = "Adicionar ao cofre",
                Filter = "Documentos|*.pdf;*.jpg;*.jpeg;*.png;*.docx;*.doc;*.xlsx;*.bmp;*.tif;*.tiff;*.webp;*.heic;*.txt|Todos os arquivos|*.*"
            };
            if (dlg.ShowDialog(this) != true) return;
            _ = AddFilesAsync(dlg.FileNames.ToList(), personId, cat);
        }

        Task AddFilesAsync(List<string> files, string personId, string cat)
        {
            StartScan(null, files, personId, cat);
            return Task.CompletedTask;
        }

        // ---------------- atualização ----------------

        async Task CheckUpdateNow()
        {
            ShowDialog(Ui.Muted("Procurando versão nova…", 13), null, 380);
            var (r, info) = await Updater.CheckAsync();
            if (r == Updater.Result.Found)
            {
                ShowDialog(Ui.Muted($"Baixando a versão {info.Version.Major}.{info.Version.Minor}.{info.Version.Build}…", 13), null, 380);
                bool ok = await Updater.DownloadAsync(info);
                CloseDialog();
                if (!ok) { Info("Não consegui baixar", "Verifique a internet e tente de novo."); return; }
                var notes = string.IsNullOrWhiteSpace(info.Notes) ? "" : "\n\n" + info.Notes.Trim();
                Confirm($"Versão {info.Version.Major}.{info.Version.Minor}.{info.Version.Build} pronta", "O Arca fecha, instala e abre de novo. O cofre continua igual." + notes, "Atualizar agora", InstallUpdate);
                return;
            }
            CloseDialog();
            if (r == Updater.Result.Offline) Info("Sem conexão", "Não consegui falar com o GitHub agora. Tente de novo mais tarde.");
            else Info("Tudo em dia", "Você já está com a versão mais nova do Arca.");
            if (Store.IsOpen) Refresh();
        }

        // ---------------- nome pelo conteúdo ----------------

        bool _naming;

        /// <summary>Lê os documentos do cofre e dá nome pelo conteúdo. all=false: só os que ainda não passaram por isso.</summary>
        async Task AutoNameVaultAsync(bool all, bool visible)
        {
            if (_naming || !Store.IsOpen) return;
            _naming = true;
            var idx = Store.Index;
            bool naming = idx.Settings.AutoName || visible;
            var docs = idx.Docs.Where(d => (naming && !d.ManualName && (all || d.OriginalName == null)) || Store.PersonById(d.PersonId) == null).ToList();
            var nameIndex = People.NameIndex();
            Namer.SetKnownNames(idx.People.Select(p => p.Name).Append(People.WindowsDisplayName()));
            int changed = 0, owners = 0;
            bool complete = true;
            TextBlock label = null;
            if (visible)
            {
                label = Ui.Muted("", 12.5);
                ShowDialog(Ui.T("Lendo os documentos para dar nome…", 13), null, 400, label);
            }
            try
            {
                int i = 0;
                foreach (var d in docs)
                {
                    i++;
                    if (!Store.IsOpen || Store.Index != idx) { complete = false; break; }
                    if (label != null) label.Text = $"{i} de {docs.Count}";
                    string title = null, newKind = null, mention = null;
                    try
                    {
                        var tmp = Store.ExtractToTemp(d);
                        var kind = d.Kind;
                        var fname = d.OriginalName ?? d.Name;
                        var pid = d.PersonId;
                        var manualKind = d.ManualKind;
                        var pname = Store.PersonById(pid)?.Name;
                        var res = await Task.Run(async () =>
                        {
                            var text = await TextReader.ReadAsync(tmp, true);
                            try { File.Delete(tmp); } catch { }
                            text ??= "";
                            // relê o tipo também (um histórico salvo como certificado volta a ser histórico)
                            var r = manualKind ? null : Classifier.Classify(fname, text, "") ?? (kind == "outro" ? Classifier.Classify(fname, text, "", 3) : null);
                            if (string.IsNullOrWhiteSpace(text) && r == null) return ((string)null, (string)null, (string)null);
                            var k = r?.Kind ?? kind;
                            return (Namer.Build(k, text, fname, pname), k, pid == null || Store.PersonById(pid) == null ? People.FindMention(text, nameIndex) : null);
                        });
                        title = res.Item1;
                        newKind = res.Item2;
                        mention = res.Item3;
                    }
                    catch (Exception ex) { Log.Write("nome automático: " + ex.GetType().Name); }
                    if (!Store.IsOpen || Store.Index != idx) { complete = false; break; }
                    if (!idx.Docs.Contains(d)) continue;
                    // sem dono, mas com o nome de alguém do cofre escrito no documento
                    if (mention != null && Store.PersonById(d.PersonId) == null)
                    {
                        var owner = mention == "me" ? idx.People.FirstOrDefault(p => p.IsMe) : Store.PersonById(mention);
                        if (owner != null)
                        {
                            d.PersonId = owner.Id;
                            var used = idx.Docs.Where(x => x != d && x.PersonId == owner.Id && x.Kind == d.Kind && x.Category != null).GroupBy(x => x.Category).OrderByDescending(g => g.Count()).FirstOrDefault();
                            if (used != null) d.Category = used.Key;
                            d.Name = Store.UniqueName(Path.GetFileNameWithoutExtension(d.Name), Path.GetExtension(d.Name), d.PersonId, d.Category, d);
                            owners++;
                        }
                    }
                    if (d.ManualName || !naming) continue;
                    d.OriginalName ??= d.Name;
                    bool kindChanged = false;
                    if (newKind != null && newKind != d.Kind && !d.ManualKind && newKind != "outro") { d.Kind = newKind; kindChanged = true; }
                    var nn = title == null ? d.Name : Store.UniqueName(title, Path.GetExtension(d.Name).ToLowerInvariant(), d.PersonId, d.Category, d);
                    bool nameChanged = !string.Equals(nn, d.Name, StringComparison.Ordinal);
                    if (nameChanged) d.Name = nn;
                    if (kindChanged || nameChanged) changed++;
                }
                if (complete && Store.IsOpen && Store.Index == idx)
                {
                    idx.Settings.AutoNamedOld = true;
                    if (naming) idx.Settings.AutoNamedV3 = true;
                    idx.Settings.OwnersChecked = true;
                    Store.Save();
                }
            }
            finally
            {
                _naming = false;
                if (visible && Store.IsOpen) CloseDialog();
            }
            if (!Store.IsOpen || Store.Index != idx) return;
            if (!_busy) Refresh();
            if ((changed > 0 || owners > 0) && Overlay.Visibility != Visibility.Visible)
            {
                var parts = new List<string>();
                if (owners > 0) parts.Add(Ui.Plural(owners, "documento sem dono foi para a pasta da pessoa", "documentos sem dono foram para a pasta da pessoa") + " cujo nome aparece escrito nele.");
                if (changed > 0) parts.Add("Os nomes agora dizem o que é cada documento, pelo que está escrito nele. Se algum não ficou bom, clique com o botão direito nele e escolha \"Voltar ao nome original\".");
                Info(owners > 0 && changed == 0 ? "Documentos organizados" : Ui.Plural(changed + owners, "documento atualizado", "documentos atualizados"), string.Join("\n\n", parts));
            }
            else if (visible)
                Info("Nomes em dia", "Nenhum documento precisou de nome novo.");
        }

        // ---------------- originais no Windows ----------------

        void AskOriginals(List<Doc> docs, int fails)
        {
            var body = new StackPanel();
            var q = new TextBlock { Text = "O que fazer com os arquivos originais que estão espalhados no Windows?", TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("#D0D0D0"), FontSize = 13, Margin = new Thickness(0, 0, 0, 16) };
            body.Children.Add(q);
            RadioButton Opt(string t, string d, string glyph, string color, bool on)
            {
                var sp = new StackPanel();
                var h = new StackPanel { Orientation = Orientation.Horizontal };
                h.Children.Add(Ui.Glyph(glyph, color, 14));
                var ht = Ui.T(t, 13, "#F2F2F2", FontWeights.SemiBold); ht.Margin = new Thickness(8, 0, 0, 0); h.Children.Add(ht);
                sp.Children.Add(h);
                sp.Children.Add(new TextBlock { Text = d, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("#A8A8A8"), FontSize = 12, Margin = new Thickness(0, 4, 0, 0) });
                return new RadioButton { Style = (Style)FindResource("Radio"), Content = sp, IsChecked = on, GroupName = "orig", Margin = new Thickness(0, 0, 0, 8) };
            }
            var del = Opt("Excluir do Windows", "Os originais vão para a Lixeira. Só o cofre fica com eles, protegido pela sua conta.", "lixeira", Red, true);
            var keep = Opt("Manter no Windows", "Os arquivos continuam onde estão. O cofre guarda uma cópia.", "pasta", "#F2B532", false);
            body.Children.Add(del); body.Children.Add(keep);

            // aviso do zip, com a árvore de pastas de verdade
            var info = new Grid();
            info.ColumnDefinitions.Add(new ColumnDefinition());
            info.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            var it = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
            var ih = new StackPanel { Orientation = Orientation.Horizontal };
            ih.Children.Add(Ui.Glyph("zip", Blue, 14));
            var iht = Ui.T("Dá para baixar tudo de volta", 12.5, "#F2F2F2", FontWeights.SemiBold); iht.Margin = new Thickness(8, 0, 0, 0); ih.Children.Add(iht);
            it.Children.Add(ih);
            it.Children.Add(new TextBlock { Text = "A qualquer momento, em \"Baixar tudo\", o Arca gera um .zip já organizado com as mesmas pastas do cofre.", TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("#BDBDBD"), FontSize = 12, Margin = new Thickness(0, 5, 0, 0), LineHeight = 17 });
            info.Children.Add(it);
            var tree = new StackPanel();
            FrameworkElement Line(int depth, string text, string glyph, string color)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(depth * 14, 0, 0, 0), Height = 19 };
                sp.Children.Add(Ui.Glyph(glyph, color, 12));
                var tt = Ui.T(text, 11.5, "#D6D6D6"); tt.Margin = new Thickness(6, 0, 0, 0); tt.MaxWidth = 130; sp.Children.Add(tt);
                return sp;
            }
            tree.Children.Add(Line(0, "Arca-cofre.zip", "zip", "#C9A0FF"));
            int lines = 1;
            foreach (var pg in Store.Index.Docs.GroupBy(d => d.PersonId).OrderByDescending(g => Store.PersonById(g.Key)?.IsMe == true))
            {
                if (lines >= 8) break;
                tree.Children.Add(Line(1, Store.PersonName(pg.Key), "pasta", "#F2B532")); lines++;
                foreach (var c in pg.Select(d => d.Category).Distinct().OrderBy(Catalog.CategoryOrder))
                {
                    if (lines >= 8) break;
                    tree.Children.Add(Line(2, c, "pasta", "#F2B532")); lines++;
                }
            }
            var treeB = new Border { Background = Ui.B("#40000000"), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 6, 8, 6), Child = tree, VerticalAlignment = VerticalAlignment.Top };
            Grid.SetColumn(treeB, 1); info.Children.Add(treeB);
            body.Children.Add(new Border { Margin = new Thickness(0, 4, 0, 0), Padding = new Thickness(14, 12, 12, 12), CornerRadius = new CornerRadius(6), Background = Ui.Alpha(Blue, 0x14), BorderBrush = Ui.Alpha(Blue, 0x38), BorderThickness = new Thickness(1), Child = info });
            if (fails > 0) body.Children.Add(new TextBlock { Text = $"{Ui.Plural(fails, "arquivo não pôde", "arquivos não puderam")} ser lidos e ficaram de fora.", Foreground = Ui.B(Orange), FontSize = 12, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap });

            var title = docs.Count == 1 ? "1 documento guardado" : $"{docs.Count} documentos guardados";
            Button primary = null;
            primary = DialogButton("Excluir originais", true, () =>
            {
                if (del.IsChecked == true) DeleteOriginals(docs);
                else { foreach (var d in docs) d.OriginalsPending = false; Store.Save(); }
            });
            del.Checked += (_, __) => primary.Content = "Excluir originais";
            keep.Checked += (_, __) => primary.Content = "Manter originais";
            ShowDialog(body, title, 520, null, "cadeado", primary, DialogButton("Decidir depois", false, () => { }));
        }

        public void DeleteOriginals(List<Doc> docs)
        {
            var paths = new List<string>();
            foreach (var d in docs)
            {
                foreach (var p in d.Originals)
                {
                    try
                    {
                        // só apaga se o arquivo ainda for exatamente o que foi guardado
                        if (File.Exists(p) && string.Equals(Store.HashFile(p), d.Hash, StringComparison.OrdinalIgnoreCase)) paths.Add(p);
                    }
                    catch { }
                }
                d.OriginalsPending = false;
            }
            int ok = paths.Count == 0 ? 0 : Shell.Recycle(paths);
            Store.Save();
            Refresh();
            if (paths.Count > 0)
                Info(ok == paths.Count ? "Originais na Lixeira" : "Alguns originais ficaram",
                     ok == paths.Count ? $"{Ui.Plural(ok, "arquivo foi", "arquivos foram")} para a Lixeira do Windows."
                                       : $"{ok} de {paths.Count} arquivos foram para a Lixeira. Os outros estavam abertos ou sem permissão.");
        }

        // ---------------- exportar ----------------

        void ExportAll() => ExportZip(Store.Index.Docs.ToList(), "Arca-cofre-" + DateTime.Today.ToString("yyyy-MM-dd"), true);

        async void ExportZip(List<Doc> docs, string name, bool withPerson)
        {
            if (docs.Count == 0) { Info("Nada para baixar", "Ainda não tem documentos aqui."); return; }
            var dlg = new Microsoft.Win32.SaveFileDialog { FileName = Store.SafeName(name) + ".zip", InitialDirectory = Scanner.DownloadsPath(), Filter = "Arquivo zip|*.zip" };
            if (dlg.ShowDialog(this) != true) return;
            var dest = dlg.FileName;
            ShowDialog(Ui.T("Gerando o .zip…", 13), null, 360);
            string err = null;
            await Task.Run(() =>
            {
                try
                {
                    Store.ExportZip(docs, dest, withPerson);
                }
                catch (Exception ex) { err = ex.Message; }
            });
            CloseDialog();
            if (err != null) { Info("Não deu para gerar o .zip", err); return; }
            var body = new TextBlock { Text = $"{Ui.Plural(docs.Count, "documento", "documentos")} em {System.IO.Path.GetFileName(dest)}, separados por pasta.", TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("#D0D0D0"), FontSize = 13 };
            ShowDialog(body, ".zip pronto", 420, null, "zip",
                DialogButton("Mostrar na pasta", true, () => { try { Process.Start("explorer.exe", "/select,\"" + dest + "\""); } catch { } }),
                DialogButton("Fechar", false, () => { }));
        }

        // ---------------- configurações ----------------

        FrameworkElement SettingsView()
        {
            var s = Store.Index.Settings;
            var root = new StackPanel();
            root.Children.Add(Ui.Title("Configurações"));

            FrameworkElement Row(string glyph, string title, string desc, FrameworkElement right)
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(Ui.Glyph(glyph, "#D0D0D0", 18));
                var tx = new StackPanel { Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
                tx.Children.Add(Ui.T(title, 13));
                if (desc != null) { var d = Ui.Muted(desc, 11.5); d.TextWrapping = TextWrapping.Wrap; d.Margin = new Thickness(0, 2, 0, 0); tx.Children.Add(d); }
                Grid.SetColumn(tx, 1); g.Children.Add(tx);
                if (right != null) { right.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(right, 2); g.Children.Add(right); }
                var c = Ui.Card(g, new Thickness(16, 14, 16, 14)); c.Margin = new Thickness(0, 0, 0, 5);
                return c;
            }
            Button Pick(string text, (string label, Action act, bool cur)[] opts)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
                var ch = Ui.Glyph("baixo", "#A8A8A8", 10); ch.Margin = new Thickness(10, 0, 0, 0); sp.Children.Add(ch);
                var b = new Button { Style = (Style)FindResource("Btn"), Content = sp, MinWidth = 120 };
                b.Click += (_, __) =>
                {
                    var m = new ContextMenu();
                    foreach (var o in opts) m.Items.Add(Ui.Item(o.label, o.cur ? "check" : null, o.act));
                    m.PlacementTarget = b; m.Placement = PlacementMode.Bottom; m.IsOpen = true;
                };
                return b;
            }

            root.Children.Add(Section("Avisos"));
            var sw = new CheckBox { Style = (Style)FindResource("Switch"), IsChecked = s.Notifications };
            sw.Checked += (_, __) => { s.Notifications = true; Store.Save(); };
            sw.Unchecked += (_, __) => { s.Notifications = false; Store.Save(); };
            root.Children.Add(Row("sino", "Notificações do Windows", "Avisa quando um documento, boleto ou garantia está vencendo, mesmo com o Arca fechado.", sw));
            root.Children.Add(Row("calendario", "Avisar com antecedência", null,
                Pick($"{s.AlertDays} dias antes", new[] { 7, 15, 30, 60, 90 }.Select(n => ($"{n} dias antes", (Action)(() => { s.AlertDays = n; Store.Save(); Refresh(); }), n == s.AlertDays)).ToArray())));

            root.Children.Add(Section("Nomes"));
            var swn = new CheckBox { Style = (Style)FindResource("Switch"), IsChecked = s.AutoName };
            swn.Checked += (_, __) => { s.AutoName = true; Store.Save(); };
            swn.Unchecked += (_, __) => { s.AutoName = false; Store.Save(); };
            root.Children.Add(Row("lapis", "Dar nome pelo conteúdo", "O que é, um detalhe e o período, como \"Seguro da moto – Suhai – 2024\". Nomes que você trocou à mão ficam como estão.", swn));
            root.Children.Add(Row("notas", "Renomear o cofre agora", null, Ui.Button("Renomear", null, false, (_, __) => _ = AutoNameVaultAsync(true, true))));

            root.Children.Add(Section("Segurança"));
            root.Children.Add(Row("cadeado", "Bloquear sozinho", "Sem mexer no PC por esse tempo, o Arca pede o Windows Hello de novo. Também bloqueia junto com o Windows.",
                Pick(s.LockMinutes == 0 ? "Nunca" : $"Depois de {s.LockMinutes} min", new[] { 1, 5, 15, 30, 0 }.Select(n => (n == 0 ? "Nunca" : $"Depois de {n} min", (Action)(() => { s.LockMinutes = n; Store.Save(); Refresh(); }), n == s.LockMinutes)).ToArray())));
            root.Children.Add(Row("cadeado", "Bloquear agora", null, Ui.Button("Bloquear", null, false, (_, __) => Lock())));

            var pending = Store.Index.Docs.Where(d => d.OriginalsPending && d.Originals.Any(File.Exists)).ToList();
            root.Children.Add(Section("Cofre"));
            if (pending.Count > 0)
                root.Children.Add(Row("lixeira", $"{Ui.Plural(pending.Count, "original ainda está", "originais ainda estão")} no Windows", "Arquivos já guardados no cofre que continuam nas pastas do PC.",
                    Ui.Button("Excluir originais", null, false, (_, __) => Confirm("Excluir os originais?", "Os arquivos vão para a Lixeira do Windows. O cofre continua com todos eles.", "Excluir", () => DeleteOriginals(pending)))));
            root.Children.Add(Row("busca", "Procurar documentos no PC", null, Ui.Button("Procurar", null, false, (_, __) => Go("vazio"))));
            root.Children.Add(Row("zip", "Baixar tudo (.zip)", "Um .zip com as mesmas pastas do cofre: pessoa e categoria.", Ui.Button("Baixar", null, false, (_, __) => ExportAll())));

            root.Children.Add(Section("Atualizações"));
            var swu = new CheckBox { Style = (Style)FindResource("Switch"), IsChecked = s.AutoUpdate };
            swu.Checked += (_, __) => { s.AutoUpdate = true; Store.Save(); };
            swu.Unchecked += (_, __) => { s.AutoUpdate = false; Store.Save(); };
            root.Children.Add(Row("exportar", "Baixar atualizações sozinho", "Quando sair uma versão nova, o Arca baixa e avisa no menu ao lado. Instalar é com você.", swu));
            root.Children.Add(Row("check", "Arca " + App.Version, null, Updater.Ready != null
                ? Ui.Button("Atualizar agora", null, true, (_, __) => InstallUpdate())
                : Ui.Button("Procurar atualização", null, false, async (_, __) => await CheckUpdateNow())));

            root.Children.Add(Section("Notas de atualização"));
            foreach (var e in ReleaseNotes.All().Take(5))
            {
                var sp = new StackPanel();
                sp.Children.Add(Ui.T("Versão " + e.Version, 13, "#F2F2F2", FontWeights.SemiBold));
                foreach (var it in e.Items)
                    sp.Children.Add(new TextBlock { Text = "•  " + it, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("#BDBDBD"), FontSize = 12, Margin = new Thickness(0, 5, 0, 0) });
                var c = Ui.Card(sp, new Thickness(16, 14, 16, 14)); c.Margin = new Thickness(0, 0, 0, 5);
                root.Children.Add(c);
            }
            var ver = Ui.Muted("Arca " + App.Version, 11.5); ver.Margin = new Thickness(2, 14, 0, 0);
            root.Children.Add(ver);
            return Page(root);
        }
    }
}
