#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Arca
{
    /// <summary>Só na versão de desenvolvimento: abre sem desbloqueio, com dados de exemplo, e salva prints das telas.</summary>
    static class Demo
    {
        public static bool On => Environment.GetEnvironmentVariable("ARCA_DEMO") == "1";

        public static void Run(MainWindow w)
        {
            Store.Open();
            if (Store.Index.Docs.Count == 0)
            {
                var me = new Person { Name = "Kevin", IsMe = true };
                var pai = new Person { Name = "Pai", Relation = "Pai" };
                Store.Index.People.Add(me); Store.Index.People.Add(pai);
                var tmp = Path.Combine(Path.GetTempPath(), "arca-demo.pdf");
                File.WriteAllText(tmp, "demo");
                void Add(string name, string kind, Person p, string cat, int? days, string ek = "vence", string info = null)
                {
                    Store.AddFile(tmp, new Doc { Name = name, Kind = kind, PersonId = p.Id, Category = cat, Expiry = days == null ? null : DateTime.Today.AddDays(days.Value), ExpiryKind = days == null ? null : ek, Info = info, FileDate = DateTime.Today.AddDays(-20) });
                }
                Add("CNH-digital.pdf", "cnh", me, "Pessoais", 95);
                Add("RG frente e verso.jpg", "rg", me, "Pessoais", null);
                Add("IPTU 2026 — parcela 12.pdf", "iptu", me, "Casa", 11);
                Add("Escritura apartamento.pdf", "escritura", me, "Casa", null, info: "endereço: Rua das Acácias, 120");
                Add("Conta de luz novembro.pdf", "comprovante", me, "Casa", -20);
                Add("NF notebook Dell.pdf", "notafiscal", me, "Garantias", 68, "garantia");
                Add("CNH — Pai.pdf", "cnh", pai, "Pessoais", -5);
                Add("Escritura casa Campinas.pdf", "escritura", pai, "Casa", null, info: "endereço: Av. Brasil, 845");
                Add("Exame de sangue.pdf", "saude", pai, "Saúde", null);
                Store.Save();
            }
            var pages = (Environment.GetEnvironmentVariable("ARCA_PAGES") ?? "tudo").Split(',');
            int i = 0;
            var me2 = Store.Index.People.First(p => p.IsMe);
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            t.Tick += (_, __) =>
            {
                if (i > 0) Shot(w, pages[i - 1]);
                if (i >= pages.Length) { t.Stop(); Application.Current.Shutdown(); return; }
                var pg = pages[i].Replace("ME", me2.Id);
                Log.Write("demo: indo para " + pg);
                try { w.Go(pg); } catch (Exception ex) { Log.Write("demo erro: " + ex); }
                i++;
            };
            t.Start();
        }

        static void Shot(Window w, string name)
        {
            try
            {
                var el = (FrameworkElement)w.Content;
                var bmp = new RenderTargetBitmap((int)el.ActualWidth, (int)el.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                var bg = new DrawingVisual();
                using (var dc = bg.RenderOpen()) dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20)), null, new Rect(0, 0, el.ActualWidth, el.ActualHeight));
                bmp.Render(bg);
                bmp.Render(el);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                var safe = string.Concat(name.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
                using var fs = File.Create(Path.Combine(Environment.GetEnvironmentVariable("ARCA_SHOTS") ?? Path.GetTempPath(), "shot-" + safe + ".png"));
                enc.Save(fs);
            }
            catch (Exception ex) { Log.Write("shot: " + ex.Message); }
        }
    }
}
#endif
