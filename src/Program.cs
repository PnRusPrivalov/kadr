using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Threading;

[assembly: AssemblyTitle("Кадр — просмотр изображений")]
[assembly: AssemblyDescription("Бесплатный просмотрщик изображений для Windows: без рекламы, телеметрии и интернет-зависимости.")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("Кадр")]
[assembly: AssemblyProduct("Кадр")]
[assembly: AssemblyCopyright("© 2026 Кадр. Лицензия MIT.")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace Kadr
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;

            AppSettings settings = AppSettings.Load();
            Theme.Apply(settings.DarkTheme, false);

            string initialPath = null;
            if (args != null && args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
            {
                initialPath = args[0];
            }

            var window = new MainWindow(settings, initialPath);
            app.MainWindow = window;
            app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
            {
                WriteErrorLog(e.Exception);
                var main = app.MainWindow as MainWindow;
                if (main != null)
                {
                    main.ShowUnexpectedError();
                    e.Handled = true;
                }
            };

            app.Run(window);
        }

        private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            WriteErrorLog(e.ExceptionObject as Exception);
        }

        public static void WriteErrorLog(Exception exception)
        {
            if (exception == null) return;
            try
            {
                Directory.CreateDirectory(AppSettings.SettingsDirectory);
                string logPath = Path.Combine(AppSettings.SettingsDirectory, "error.log");
                string entry = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "]\r\n" + exception + "\r\n\r\n";
                File.AppendAllText(logPath, entry, new UTF8Encoding(false));
            }
            catch
            {
                // Логирование не должно само приводить к падению.
            }
        }
    }
}
