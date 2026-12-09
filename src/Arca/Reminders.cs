using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Toolkit.Uwp.Notifications;

namespace Arca
{
    /// <summary>O que está vencendo, e a notificação do Windows (roda pela tarefa agendada, mesmo com o app fechado).</summary>
    public static class Reminders
    {
        public static int DaysLeft(Doc d) => d.Expiry == null ? int.MaxValue : (int)(d.Expiry.Value.Date - DateTime.Today).TotalDays;

        /// <summary>Entra na lista "Vencendo"? Contas já vencidas não entram (provavelmente já foram pagas).</summary>
        public static bool IsDue(Doc d, int alertDays)
        {
            if (d.Expiry == null || d.Dismissed) return false;
            int left = DaysLeft(d);
            if (Catalog.Kind(d.Kind).Bill) return left >= 0 && left <= alertDays;
            return left <= alertDays && left >= -365;
        }

        /// <summary>Aparece na lista "Vencendo" de 90 dias.</summary>
        public static bool IsUpcoming(Doc d, int alertDays) =>
            d.Expiry != null && !d.Dismissed && !IsDue(d, alertDays) && DaysLeft(d) > alertDays && DaysLeft(d) <= 90;

        public static string WhenText(Doc d)
        {
            int left = DaysLeft(d);
            if (left == 0) return d.ExpiryKind == "garantia" ? "garantia acaba hoje" : "vence hoje";
            if (left == 1) return "amanhã";
            if (left > 1) return $"em {left} dias";
            if (left == -1) return "venceu ontem";
            return $"há {-left} dias";
        }

        static int Stage(int left) => left < 0 ? -1 : left == 0 ? 0 : left <= 1 ? 1 : left <= 7 ? 7 : 30;

        /// <summary>Chamado com --avisos. Mostra uma notificação com o que mudou de faixa desde o último aviso.</summary>
        public static void RunBackground()
        {
            try
            {
                var idx = Store.PeekIndex(out var key);
                if (idx == null || !idx.Settings.Notifications) return;
                var today = DateTime.Today.ToString("yyyy-MM-dd");
                var news = new List<Doc>();
                foreach (var d in idx.Docs.Where(d => IsDue(d, idx.Settings.AlertDays)))
                {
                    var tag = Stage(DaysLeft(d)).ToString();
                    if (d.LastNotice != null && d.LastNotice.EndsWith("|" + tag)) continue;
                    d.LastNotice = today + "|" + tag;
                    news.Add(d);
                }
                if (news.Count == 0) return;
                Store.SaveIndexWith(key, idx);

                string Pn(string id) => idx.People.FirstOrDefault(p => p.Id == id)?.Name ?? "Sem dono";
                news = news.OrderBy(DaysLeft).ToList();
                string title, body;
                var first = news[0];
                var nm = Path.GetFileNameWithoutExtension(first.Name);
                if (news.Count == 1)
                {
                    int left = DaysLeft(first);
                    title = left < 0 ? $"{nm} venceu {WhenText(first)}"
                          : left == 0 ? $"{nm} vence hoje"
                          : first.ExpiryKind == "garantia" ? $"Garantia de {nm} acaba {WhenText(first)}"
                          : $"{nm} vence {WhenText(first)}";
                    body = $"{Pn(first.PersonId)} › {Catalog.Disp(first.Category)} · {first.Expiry:dd/MM/yyyy}";
                }
                else
                {
                    title = $"{news.Count} documentos vencendo";
                    body = string.Join(", ", news.Take(3).Select(d => Path.GetFileNameWithoutExtension(d.Name))) + (news.Count > 3 ? "…" : "");
                }
                var b = new ToastContentBuilder()
                    .AddArgument("abrir", "vencendo")
                    .AddText(title)
                    .AddText(body)
                    .AddButton(new ToastButton().SetContent("Abrir no cofre").AddArgument("abrir", "vencendo"))
                    .AddButton(new ToastButtonDismiss("Ok"));
                var logo = Path.Combine(AppContext.BaseDirectory, "arca.png");
                if (File.Exists(logo)) b.AddAppLogoOverride(new Uri(logo));
                b.Show();
                System.Threading.Thread.Sleep(1500);
            }
            catch (Exception ex) { Log.Write("avisos: " + ex.Message); }
        }
    }
}
