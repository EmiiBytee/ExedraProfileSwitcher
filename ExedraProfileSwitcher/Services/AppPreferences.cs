using System;
using System.IO;

namespace ExedraProfileSwitcher.Services
{
    public sealed class AppPreferences
    {
        private readonly string configDirectory;

        private string AccountLinkWarningPath =>
            Path.Combine(
                configDirectory,
                "show_account_link_warning.txt"
            );

        public AppPreferences()
        {
            configDirectory =
                Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "ExedraProfileSwitcher"
                );
        }

        public bool GetShowAccountLinkWarning()
        {
            if (!File.Exists(AccountLinkWarningPath))
                return true;

            try
            {
                string value =
                    File.ReadAllText(
                        AccountLinkWarningPath
                    ).Trim();

                if (bool.TryParse(
                    value,
                    out bool enabled))
                {
                    return enabled;
                }
            }
            catch
            {
                // If this gets corrupted, show the warning again
            }

            return true;
        }

        public void SetShowAccountLinkWarning(
            bool enabled)
        {
            Directory.CreateDirectory(
                configDirectory
            );

            File.WriteAllText(
                AccountLinkWarningPath,
                enabled.ToString()
            );
        }
    }
}