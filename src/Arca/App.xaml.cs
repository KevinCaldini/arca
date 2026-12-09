using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using Microsoft.Toolkit.Uwp.Notifications;

namespace Arca
{
    public partial class App : Application
    {
        public static string Version
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                return v == null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
            }
        }

        Mutex _mutex;
        EventWaitHandle _show;

        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += (_, ex) => { Log.Write("erro: " + ex.Exception); ex.Handled = true; };
#if DEBUG
            if (Environment.GetEnvironmentVariable("ARCA_DEMO") == "1") Console.WriteLine("demo");
#endif
            AppDomain.CurrentDomain.UnhandledException += (_, ex) => Log.Write("erro fatal: " + ex.ExceptionObject);

            // tarefa agendada: só confere os vencimentos e mostra a notificação
            if (e.Args.Contains("--avisos"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                Reminders.RunBackground();
                Shutdown();
                return;
            }

            bool toast = false;
            try { toast = ToastNotificationManagerCompat.WasCurrentProcessToastActivated(); } catch { }

            _mutex = new Mutex(true, @"Local\Arca.Instancia", out bool first);
            _show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Arca.Mostrar", out _);
            if (!first)
            {
                // já está aberto: só traz a janela para a frente
                _show.Set();
                Shutdown();
                return;
            }

            base.OnStartup(e);
            var w = new MainWindow();
            if (toast) w.PendingPage = "vencendo";
            MainWindow = w;
            w.Show();

            try
            {
                ToastNotificationManagerCompat.OnActivated += args => Dispatcher.Invoke(() =>
                {
                    w.BringToFront();
                    if (Store.IsOpen) w.Go("vencendo");
                    else { w.PendingPage = "vencendo"; _ = w.UnlockAsync(); }
                });
            }
            catch (Exception ex) { Log.Write("toast: " + ex.Message); }

            var t = new Thread(() =>
            {
                while (true)
                {
                    try { _show.WaitOne(); } catch { return; }
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        w.BringToFront();
                        if (!Store.IsOpen) _ = w.UnlockAsync();
                    }));
                }
            }) { IsBackground = true };
            t.Start();
        }
    }
}
