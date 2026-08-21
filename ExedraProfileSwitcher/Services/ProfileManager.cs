using System;
using System.IO;
using ExedraProfileSwitcher.Models;

namespace ExedraProfileSwitcher.Services
{
    public sealed class ProfileManager
    {
        public string RootPath { get; }

        public string ActivePath =>
            Path.Combine(RootPath, "MadokaExedra");

        public string GlobalPath =>
            Path.Combine(RootPath, "MadokaExedra_GLOBAL");

        public string JapanPath =>
            Path.Combine(RootPath, "MadokaExedra_JP");

        private readonly string configDirectory;

        private string StatePath =>
            Path.Combine(configDirectory, "active_profile.txt");

        public ProfileManager(string? customRootPath = null)
        {
            RootPath = customRootPath ?? Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.UserProfile),
                "AppData",
                "LocalLow",
                "Aniplex"
            );

            configDirectory = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "ExedraProfileSwitcher"
            );
        }

        public bool ActiveProfileExists =>
            Directory.Exists(ActivePath);

        public bool GlobalProfileExists =>
            Directory.Exists(GlobalPath);

        public bool JapanProfileExists =>
            Directory.Exists(JapanPath);

        public ProfileRegion GetSavedRegion()
        {
            if (!File.Exists(StatePath))
                return ProfileRegion.Unknown;

            try
            {
                string value = File
                    .ReadAllText(StatePath)
                    .Trim();

                if (Enum.TryParse(
                    value,
                    ignoreCase: true,
                    out ProfileRegion region))
                {
                    return region;
                }
            }
            catch
            {
                // If this gets corrupted somehow, just make it unknown
            }

            return ProfileRegion.Unknown;
        }

        public void SaveRegion(ProfileRegion region)
        {
            Directory.CreateDirectory(configDirectory);

            File.WriteAllText(
                StatePath,
                region.ToString()
            );
        }

        public bool IsPending(ProfileRegion region)
        {
            return region == ProfileRegion.PendingGlobal ||
                   region == ProfileRegion.PendingJapan;
        }

        private string GetParkedPath(ProfileRegion region)
        {
            return region switch
            {
                ProfileRegion.Global => GlobalPath,
                ProfileRegion.Japan => JapanPath,
                _ => throw new InvalidOperationException(
                    "Unknown profile region.")
            };
        }

        private ProfileRegion GetPendingRegion(ProfileRegion region)
        {
            return region switch
            {
                ProfileRegion.Global =>
                    ProfileRegion.PendingGlobal,

                ProfileRegion.Japan =>
                    ProfileRegion.PendingJapan,

                _ => throw new InvalidOperationException(
                    "Unknown profile region.")
            };
        }

        private string GetUnconfirmedPath(ProfileRegion region)
        {
            string suffix = region switch
            {
                ProfileRegion.PendingGlobal => "GLOBAL",
                ProfileRegion.PendingJapan => "JP",
                _ => "UNKNOWN"
            };

            string basePath =
                Path.Combine(
                    RootPath,
                    $"MadokaExedra_UNCONFIRMED_{suffix}");

            if (!Directory.Exists(basePath))
                return basePath;

            int number = 1;

            while (Directory.Exists(
                $"{basePath}_{number}"))
            {
                number++;
            }

            return $"{basePath}_{number}";
        }

        public ProfileSwitchResult BeginFreshProfileSetup(
            ProfileRegion target)
        {
            if (target != ProfileRegion.Global &&
                target != ProfileRegion.Japan)
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "Invalid target profile."
                );
            }

            if (Directory.Exists(ActivePath))
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "An active MadokaExedra profile already exists."
                );
            }

            if (GlobalProfileExists ||
                JapanProfileExists)
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "Existing saved profiles were found. " +
                    "Activate one of them first."
                );
            }

            bool folderCreated = false;

            try
            {
                Directory.CreateDirectory(
                    ActivePath
                );

                folderCreated = true;

                SaveRegion(
                    GetPendingRegion(target)
                );

                return new ProfileSwitchResult(
                    true,
                    true,
                    $"Fresh {target} profile prepared."
                );
            }
            catch (Exception ex)
            {
                try
                {
                    if (folderCreated &&
                        Directory.Exists(ActivePath) &&
                        Directory.GetFileSystemEntries(
                            ActivePath).Length == 0)
                    {
                        Directory.Delete(
                            ActivePath,
                            false
                        );
                    }
                }
                catch
                {
                }

                return new ProfileSwitchResult(
                    false,
                    false,
                    $"Could not prepare profile: {ex.Message}"
                );
            }
        }

        public ProfileSwitchResult ActivateParkedProfile(
            ProfileRegion target)
        {
            if (target != ProfileRegion.Global &&
                target != ProfileRegion.Japan)
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "Invalid target profile."
                );
            }

            if (Directory.Exists(ActivePath))
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "An active MadokaExedra profile already exists."
                );
            }

            string targetParked =
                GetParkedPath(target);

            if (!Directory.Exists(targetParked))
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    $"{target} profile could not be found."
                );
            }

            bool profileActivated = false;

            try
            {
                Directory.Move(
                    targetParked,
                    ActivePath
                );

                profileActivated = true;

                SaveRegion(target);

                return new ProfileSwitchResult(
                    true,
                    false,
                    $"{target} profile activated."
                );
            }
            catch (Exception ex)
            {
                try
                {
                    if (profileActivated &&
                        Directory.Exists(ActivePath) &&
                        !Directory.Exists(targetParked))
                    {
                        Directory.Move(
                            ActivePath,
                            targetParked
                        );
                    }
                }
                catch
                {
                    return new ProfileSwitchResult(
                        false,
                        false,
                        "Activation failed and automatic rollback also failed. " +
                        "Check the profile folder manually."
                    );
                }

                return new ProfileSwitchResult(
                    false,
                    false,
                    $"Could not activate profile: {ex.Message}"
                );
            }
        }

        public ProfileSwitchResult SwitchProfile(
            ProfileRegion target)
        {
            if (target != ProfileRegion.Global &&
                target != ProfileRegion.Japan)
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "Invalid target profile."
                );
            }

            ProfileRegion current =
                GetSavedRegion();

            if (IsPending(current))
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "Finish or cancel the current profile setup first."
                );
            }

            if (current == ProfileRegion.Unknown)
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "The active profile has not been identified."
                );
            }

            if (current == target)
            {
                return new ProfileSwitchResult(
                    true,
                    false,
                    $"{target} is already active."
                );
            }

            if (!Directory.Exists(ActivePath))
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "The active MadokaExedra folder was not found."
                );
            }

            string currentParked =
                GetParkedPath(current);

            string targetParked =
                GetParkedPath(target);

            if (Directory.Exists(currentParked))
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    $"Safety stop: {Path.GetFileName(currentParked)} already exists."
                );
            }

            bool currentWasParked = false;
            bool targetWasRestored = false;
            bool newProfileWasCreated = false;

            try
            {
                Directory.Move(
                    ActivePath,
                    currentParked
                );

                currentWasParked = true;

                if (Directory.Exists(targetParked))
                {
                    Directory.Move(
                        targetParked,
                        ActivePath
                    );

                    targetWasRestored = true;

                    SaveRegion(target);

                    return new ProfileSwitchResult(
                        true,
                        false,
                        $"Switched to {target}."
                    );
                }

                Directory.CreateDirectory(
                    ActivePath
                );

                newProfileWasCreated = true;

                SaveRegion(
                    GetPendingRegion(target)
                );

                return new ProfileSwitchResult(
                    true,
                    true,
                    $"Fresh {target} profile prepared."
                );
            }
            catch (Exception ex)
            {
                try
                {
                    if (targetWasRestored &&
                        Directory.Exists(ActivePath) &&
                        !Directory.Exists(targetParked))
                    {
                        Directory.Move(
                            ActivePath,
                            targetParked
                        );
                    }

                    if (newProfileWasCreated &&
                        Directory.Exists(ActivePath) &&
                        Directory.GetFileSystemEntries(
                            ActivePath).Length == 0)
                    {
                        Directory.Delete(
                            ActivePath,
                            false
                        );
                    }

                    if (currentWasParked &&
                        Directory.Exists(currentParked) &&
                        !Directory.Exists(ActivePath))
                    {
                        Directory.Move(
                            currentParked,
                            ActivePath
                        );
                    }
                }
                catch
                {
                    return new ProfileSwitchResult(
                        false,
                        false,
                        "The switch failed and automatic rollback also failed. " +
                        "Check the profile folder manually."
                    );
                }

                return new ProfileSwitchResult(
                    false,
                    false,
                    $"Profile switch failed: {ex.Message}"
                );
            }
        }

        public ProfileSwitchResult ConfirmPendingProfile()
        {
            ProfileRegion current =
                GetSavedRegion();

            ProfileRegion confirmed =
                current switch
                {
                    ProfileRegion.PendingGlobal =>
                        ProfileRegion.Global,

                    ProfileRegion.PendingJapan =>
                        ProfileRegion.Japan,

                    _ => ProfileRegion.Unknown
                };

            if (confirmed == ProfileRegion.Unknown)
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "There is no pending profile setup."
                );
            }

            if (!Directory.Exists(ActivePath))
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "The active MadokaExedra folder was not found."
                );
            }

            SaveRegion(confirmed);

            return new ProfileSwitchResult(
                true,
                false,
                $"{confirmed} profile setup completed."
            );
        }

        public ProfileSwitchResult CancelPendingProfile()
        {
            ProfileRegion current =
                GetSavedRegion();

            if (!IsPending(current))
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "There is no pending profile setup."
                );
            }

            if (!Directory.Exists(ActivePath))
            {
                return new ProfileSwitchResult(
                    false,
                    false,
                    "The pending MadokaExedra folder was not found."
                );
            }

            ProfileRegion previous =
                current == ProfileRegion.PendingJapan
                    ? ProfileRegion.Global
                    : ProfileRegion.Japan;

            string previousParked =
                GetParkedPath(previous);

            string unconfirmedPath =
                GetUnconfirmedPath(current);

            bool pendingWasMoved = false;
            bool pendingWasDeleted = false;
            bool previousWasRestored = false;

            try
            {
                bool pendingIsEmpty =
                    Directory.GetFileSystemEntries(
                        ActivePath
                    ).Length == 0;

                if (pendingIsEmpty)
                {
                    Directory.Delete(
                        ActivePath,
                        false
                    );

                    pendingWasDeleted = true;
                }
                else
                {
                    Directory.Move(
                        ActivePath,
                        unconfirmedPath
                    );

                    pendingWasMoved = true;
                }

                if (Directory.Exists(previousParked))
                {
                    Directory.Move(
                        previousParked,
                        ActivePath
                    );

                    previousWasRestored = true;

                    SaveRegion(previous);

                    return new ProfileSwitchResult(
                        true,
                        false,
                        pendingIsEmpty
                            ? $"Setup cancelled. Empty profile removed and {previous} restored."
                            : $"Setup cancelled. Unconfirmed data preserved and {previous} restored."
                    );
                }

                SaveRegion(
                    ProfileRegion.Unknown
                );

                return new ProfileSwitchResult(
                    true,
                    false,
                    pendingIsEmpty
                        ? "Setup cancelled. Empty profile removed."
                        : "Setup cancelled. The unconfirmed profile was preserved."
                );
            }
            catch (Exception ex)
            {
                try
                {
                    if (previousWasRestored &&
                        Directory.Exists(ActivePath) &&
                        !Directory.Exists(previousParked))
                    {
                        Directory.Move(
                            ActivePath,
                            previousParked
                        );
                    }

                    if (pendingWasMoved &&
                        Directory.Exists(unconfirmedPath) &&
                        !Directory.Exists(ActivePath))
                    {
                        Directory.Move(
                            unconfirmedPath,
                            ActivePath
                        );
                    }

                    if (pendingWasDeleted &&
                        !Directory.Exists(ActivePath))
                    {
                        Directory.CreateDirectory(
                            ActivePath
                        );
                    }
                }
                catch
                {
                    return new ProfileSwitchResult(
                        false,
                        false,
                        "Cancellation failed and automatic rollback also failed. " +
                        "Check the profile folder manually."
                    );
                }

                return new ProfileSwitchResult(
                    false,
                    false,
                    $"Could not cancel setup: {ex.Message}"
                );
            }
        }
    }
}