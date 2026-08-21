using System;
using System.IO;
using System.Text;

namespace ExedraProfileSwitcher.Services
{
    public static class AppLogger
    {
        private static readonly object syncRoot =
            new();

        public static string LogDirectory =>
            Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "ExedraProfileSwitcher",
                "Logs"
            );

        private static string CurrentLogPath =>
            Path.Combine(
                LogDirectory,
                $"{DateTime.Now:yyyy-MM-dd}.log"
            );

        public static void Log(string message)
        {
            try
            {
                lock (syncRoot)
                {
                    Directory.CreateDirectory(
                        LogDirectory
                    );

                    string line =
                        $"[{DateTime.Now:HH:mm:ss}] {message}" +
                        Environment.NewLine;

                    File.AppendAllText(
                        CurrentLogPath,
                        line,
                        Encoding.UTF8
                    );
                }
            }
            catch
            {
                // Logging must never break the app
            }
        }

        public static void LogError(
            string context,
            Exception exception)
        {
            Log(
                $"{context}: " +
                $"{exception.GetType().Name}: " +
                $"{exception.Message}"
            );
        }
    }
}