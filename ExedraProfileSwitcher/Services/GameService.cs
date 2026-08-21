using System;
using System.Diagnostics;

namespace ExedraProfileSwitcher.Services
{
    public sealed class GameService
    {
        private const string ProcessName =
            "MadokaExedra";

        private const string SteamUri =
            "steam://rungameid/2987800";

        public bool IsGameRunning()
        {
            Process[] processes =
                Array.Empty<Process>();

            try
            {
                processes =
                    Process.GetProcessesByName(
                        ProcessName
                    );

                return processes.Length > 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                foreach (Process process in processes)
                {
                    process.Dispose();
                }
            }
        }

        public bool LaunchViaSteam(
            out string errorMessage)
        {
            try
            {
                Process.Start(
                    new ProcessStartInfo
                    {
                        FileName = SteamUri,
                        UseShellExecute = true
                    }
                );

                errorMessage = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }
    }
}