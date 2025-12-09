using System;
using System.IO;
using System.Windows;

namespace ChessLoader
{
    public partial class App : Application
    {
        private static readonly string LogFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChessOverlay", "app.log");

        public App()
        {
            Log("App constructor called");

            // Global exception handlers
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                Log($"UNHANDLED EXCEPTION: {e.ExceptionObject}");
            };

            DispatcherUnhandledException += (s, e) =>
            {
                Log($"DISPATCHER EXCEPTION: {e.Exception}");
                e.Handled = true;
            };
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            Log("OnStartup called");
            base.OnStartup(e);
            Log("OnStartup completed");
        }

        private static void Log(string message)
        {
            try
            {
                var dir = Path.GetDirectoryName(LogFile);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                File.AppendAllText(LogFile, $"[{timestamp}] {message}{Environment.NewLine}");
            }
            catch { }
        }
    }
}
