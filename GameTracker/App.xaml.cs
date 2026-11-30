using Microsoft.UI.Xaml;
using System;
using System.IO;

namespace GameTracker
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    public partial class App : Application
    {
        private Window? _window;

        public App()
        {
            InitializeComponent();

            UnhandledException += App_UnhandledException;
        }

        protected override void OnLaunched(
            Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            try
            {
                _window = new MainWindow();
                _window.Activate();
            }
            catch (Exception ex)
            {
                CrashLogger.Log("Startup failure", ex);
                throw;
            }
        }

        private static void App_UnhandledException(
            object sender,
            Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
        {
            CrashLogger.Log("Unhandled UI exception", e.Exception);
        }
    }

    internal static class CrashLogger
    {
        public static void Log(string context, Exception? exception)
        {
            try
            {
                string path = Path.Combine(
                    Path.GetTempPath(),
                    "gametracker-crash.txt");

                File.AppendAllText(
                    path,
                    $"[{DateTime.Now:O}] {context}{Environment.NewLine}" +
                    $"{exception}{Environment.NewLine}{Environment.NewLine}");
            }
            catch
            {
                // Logging must never throw.
            }
        }
    }
}
