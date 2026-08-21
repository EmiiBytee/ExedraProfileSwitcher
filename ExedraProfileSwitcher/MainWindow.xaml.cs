using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using ExedraProfileSwitcher.Models;
using ExedraProfileSwitcher.Services;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;
using WinRT;
using WinRT.Interop;

namespace ExedraProfileSwitcher
{
    public sealed partial class MainWindow : Window
    {
        private const string AppDisplayVersion =
            "0.1.0-alpha";

        private const string AccountLinkReminderMessage =
            "Remember to link your account to not lose any progress!";

        private const string TikTokUrl =
            "https://www.tiktok.com/@emii_in_gensokyo";

        private const string TwitterUrl =
            "https://x.com/emii_in_gensoky";

        private const string GitHubUrl =
            "https://github.com/EmiiBytee";

        private const float DarkTintOpacity =
            120f / 255f;

        private const float LightTintOpacity =
            200f / 255f;

        private readonly ProfileManager profileManager =
            new();

        private readonly GameService gameService =
            new();

        private readonly AppPreferences appPreferences =
            new();

        private readonly DispatcherTimer gameStatusTimer =
            new();

        private readonly HashSet<InfoBar> infoBarsAnimatingClose =
            new();

        private readonly HashSet<InfoBar> infoBarsAllowedToClose =
            new();

        private DesktopAcrylicController? acrylicController;

        private SystemBackdropConfiguration? backdropConfiguration;

        private bool firstLoadCompleted = false;
        private bool isSwitching = false;
        private bool pendingDialogOpen = false;
        private bool preferencesLoaded = false;

        public MainWindow()
        {
            InitializeComponent();

            Title =
                "Exedra Profile Switcher";

            VersionText.Text =
                $"Version {AppDisplayVersion}";

            ExtendsContentIntoTitleBar =
                true;

            SetTitleBar(
                AppTitleBar
            );

            ConfigureWindow();

            ConfigureCustomAcrylic();

            DataFolderPathText.Text =
                profileManager.RootPath;

            preferencesLoaded =
                false;

            AccountLinkWarningToggle.IsOn =
                appPreferences.GetShowAccountLinkWarning();

            preferencesLoaded =
                true;

            gameStatusTimer.Interval =
                TimeSpan.FromSeconds(1);

            gameStatusTimer.Tick +=
                GameStatusTimer_Tick;

            Closed +=
                MainWindow_Closed;

            AttachButtonAnimations(
                ProfileSwitchButton
            );

            AttachButtonAnimations(
                PendingSetupButton
            );

            AttachButtonAnimations(
                LaunchButton
            );

            AttachButtonAnimations(
                OpenProfilesFolderButton
            );

            AttachButtonAnimations(
                ReidentifyProfileButton
            );

            AttachButtonAnimations(
                OpenLogsFolderButton
            );

            AttachSocialButtonAnimations(
                TikTokButton
            );

            AttachSocialButtonAnimations(
                TwitterButton
            );

            AttachSocialButtonAnimations(
                GitHubButton
            );

            AppLogger.Log(
                $"Application started. Version {AppDisplayVersion}."
            );
        }

        private void ConfigureWindow()
        {
            IntPtr windowHandle =
                WindowNative.GetWindowHandle(
                    this
                );

            var windowId =
                Win32Interop.GetWindowIdFromWindow(
                    windowHandle
                );

            AppWindow appWindow =
                AppWindow.GetFromWindowId(
                    windowId
                );

            DisplayArea displayArea =
                DisplayArea.GetFromWindowId(
                    windowId,
                    DisplayAreaFallback.Primary
                );

            RectInt32 workArea =
                displayArea.WorkArea;

            const int preferredWidth =
                1920;

            const int preferredHeight =
                1080;

            const double maxScreenUsage =
                0.90;

            int maxWidth =
                (int)(
                    workArea.Width *
                    maxScreenUsage
                );

            int maxHeight =
                (int)(
                    workArea.Height *
                    maxScreenUsage
                );

            double scale =
                Math.Min(
                    1.0,
                    Math.Min(
                        (double)maxWidth /
                        preferredWidth,

                        (double)maxHeight /
                        preferredHeight
                    )
                );

            int width =
                (int)(
                    preferredWidth *
                    scale
                );

            int height =
                (int)(
                    preferredHeight *
                    scale
                );

            appWindow.Resize(
                new SizeInt32(
                    width,
                    height
                )
            );

            int x =
                workArea.X +
                (workArea.Width - width) / 2;

            int y =
                workArea.Y +
                (workArea.Height - height) / 2;

            appWindow.Move(
                new PointInt32(
                    x,
                    y
                )
            );
        }

        private void ConfigureCustomAcrylic()
        {
            RootGrid.ActualThemeChanged +=
                RootGrid_ActualThemeChanged;

            if (!DesktopAcrylicController.IsSupported())
            {
                ApplyFallbackBackground();
                return;
            }

            DispatcherQueue.EnsureSystemDispatcherQueue();

            backdropConfiguration =
                new SystemBackdropConfiguration
                {
                    IsInputActive = true
                };

            UpdateBackdropTheme();

            acrylicController =
                new DesktopAcrylicController
                {
                    Kind =
                        DesktopAcrylicKind.Base
                };

            bool targetAdded =
                acrylicController.AddSystemBackdropTarget(
                    this.As<ICompositionSupportsSystemBackdrop>()
                );

            if (!targetAdded)
            {
                acrylicController.Dispose();

                acrylicController =
                    null;

                backdropConfiguration =
                    null;

                ApplyFallbackBackground();

                return;
            }

            acrylicController.SetSystemBackdropConfiguration(
                backdropConfiguration
            );

            ApplyExplorerStyleAcrylic();

            Activated +=
                MainWindow_Activated;
        }

        private void UpdateBackdropTheme()
        {
            if (backdropConfiguration == null)
                return;

            backdropConfiguration.Theme =
                RootGrid.ActualTheme switch
                {
                    ElementTheme.Dark =>
                        SystemBackdropTheme.Dark,

                    ElementTheme.Light =>
                        SystemBackdropTheme.Light,

                    _ =>
                        SystemBackdropTheme.Default
                };
        }

        private void ApplyExplorerStyleAcrylic()
        {
            if (acrylicController == null)
                return;

            acrylicController.ResetProperties();

            acrylicController.Kind =
                DesktopAcrylicKind.Base;

            if (RootGrid.ActualTheme ==
                ElementTheme.Light)
            {
                acrylicController.TintColor =
                    Colors.White;

                acrylicController.TintOpacity =
                    LightTintOpacity;
            }
            else
            {
                acrylicController.TintColor =
                    Colors.Black;

                acrylicController.TintOpacity =
                    DarkTintOpacity;
            }

            RootGrid.Background =
                new SolidColorBrush(
                    Colors.Transparent
                );
        }

        private void ApplyFallbackBackground()
        {
            if (RootGrid.ActualTheme ==
                ElementTheme.Light)
            {
                RootGrid.Background =
                    new SolidColorBrush(
                        ColorHelper.FromArgb(
                            255,
                            245,
                            245,
                            245
                        )
                    );
            }
            else
            {
                RootGrid.Background =
                    new SolidColorBrush(
                        ColorHelper.FromArgb(
                            255,
                            32,
                            32,
                            32
                        )
                    );
            }
        }

        private void RootGrid_ActualThemeChanged(
            FrameworkElement sender,
            object args)
        {
            if (acrylicController == null)
            {
                ApplyFallbackBackground();
                return;
            }

            UpdateBackdropTheme();

            ApplyExplorerStyleAcrylic();
        }

        private void MainWindow_Activated(
            object sender,
            WindowActivatedEventArgs args)
        {
            if (backdropConfiguration == null)
                return;

            backdropConfiguration.IsInputActive =
                args.WindowActivationState !=
                WindowActivationState.Deactivated;
        }

        private async void RootGrid_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            if (firstLoadCompleted)
                return;

            firstLoadCompleted =
                true;

            await HandleStartupStateAsync();

            SyncProfileSelectorToCurrent();

            RefreshUI();

            gameStatusTimer.Start();

            AppLogger.Log(
                $"Startup profile state: " +
                $"{profileManager.GetSavedRegion()}."
            );

            await AnimateViewInAsync(
                DashboardView
            );

            ProfileRegion current =
                profileManager.GetSavedRegion();

            if (profileManager.IsPending(current) &&
                profileManager.ActiveProfileExists)
            {
                await ShowPendingSetupDialogAsync();
            }
        }

        private async void MainNavigationView_SelectionChanged(
            NavigationView sender,
            NavigationViewSelectionChangedEventArgs args)
        {
            if (!firstLoadCompleted)
            {
                if (args.IsSettingsSelected)
                {
                    DashboardView.Visibility =
                        Visibility.Collapsed;

                    SettingsView.Visibility =
                        Visibility.Visible;
                }
                else
                {
                    DashboardView.Visibility =
                        Visibility.Visible;

                    SettingsView.Visibility =
                        Visibility.Collapsed;
                }

                return;
            }

            if (args.IsSettingsSelected)
            {
                await SwitchViewAsync(
                    SettingsView,
                    DashboardView
                );

                return;
            }

            if (args.SelectedItemContainer
                    is NavigationViewItem item &&
                item.Tag?.ToString() == "home")
            {
                await SwitchViewAsync(
                    DashboardView,
                    SettingsView
                );
            }
        }

        private async Task HandleStartupStateAsync()
        {
            bool activeExists =
                profileManager.ActiveProfileExists;

            bool globalExists =
                profileManager.GlobalProfileExists;

            bool japanExists =
                profileManager.JapanProfileExists;

            ProfileRegion region =
                profileManager.GetSavedRegion();

            if (activeExists)
            {
                if (region ==
                    ProfileRegion.Unknown)
                {
                    await ShowFirstRunDialogAsync();
                }

                return;
            }

            if (globalExists ||
                japanExists)
            {
                await ShowNoActiveProfileDialogAsync();
                return;
            }

            await ShowNoProfilesDialogAsync();
        }

        private async Task ShowFirstRunDialogAsync()
        {
            ContentDialog dialog =
                new()
                {
                    XamlRoot =
                        RootGrid.XamlRoot,

                    Title =
                        "Existing profile found",

                    Content =
                        "Exedra Profile Switcher found an existing " +
                        "MadokaExedra profile.\n\n" +
                        "Which server does this profile belong to?\n\n" +
                        "This only identifies the profile. " +
                        "No game data will be modified.",

                    PrimaryButtonText =
                        "Global",

                    SecondaryButtonText =
                        "Japan",

                    CloseButtonText =
                        "Cancel",

                    DefaultButton =
                        ContentDialogButton.None
                };

            PrepareDialogAnimation(
                dialog
            );

            ContentDialogResult result =
                await dialog.ShowAsync();

            if (result ==
                ContentDialogResult.Primary)
            {
                profileManager.SaveRegion(
                    ProfileRegion.Global
                );

                AppLogger.Log(
                    "Initial active profile identified as Global."
                );
            }
            else if (result ==
                     ContentDialogResult.Secondary)
            {
                profileManager.SaveRegion(
                    ProfileRegion.Japan
                );

                AppLogger.Log(
                    "Initial active profile identified as Japan."
                );
            }
        }

        private async Task ShowNoProfilesDialogAsync()
        {
            ContentDialog dialog =
                new()
                {
                    XamlRoot =
                        RootGrid.XamlRoot,

                    Title =
                        "No profiles found",

                    Content =
                        "No existing Magia Exedra profiles were found.\n\n" +
                        "Which profile would you like to initialize first?\n\n" +
                        "A clean local profile will be prepared. " +
                        "You will confirm the setup after Magia Exedra initializes it.",

                    PrimaryButtonText =
                        "Global",

                    SecondaryButtonText =
                        "Japan",

                    CloseButtonText =
                        "Cancel",

                    DefaultButton =
                        ContentDialogButton.None
                };

            PrepareDialogAnimation(
                dialog
            );

            ContentDialogResult result =
                await dialog.ShowAsync();

            ProfileRegion selected =
                result switch
                {
                    ContentDialogResult.Primary =>
                        ProfileRegion.Global,

                    ContentDialogResult.Secondary =>
                        ProfileRegion.Japan,

                    _ =>
                        ProfileRegion.Unknown
                };

            if (selected ==
                ProfileRegion.Unknown)
            {
                return;
            }

            AppLogger.Log(
                $"Fresh profile setup requested: {selected}."
            );

            ProfileSwitchResult setupResult =
                profileManager.BeginFreshProfileSetup(
                    selected
                );

            ShowResult(
                setupResult
            );
        }

        private async Task ShowNoActiveProfileDialogAsync()
        {
            bool hasGlobal =
                profileManager.GlobalProfileExists;

            bool hasJapan =
                profileManager.JapanProfileExists;

            if (!hasGlobal &&
                !hasJapan)
            {
                await ShowNoProfilesDialogAsync();
                return;
            }

            ProfileRegion primaryRegion;

            ProfileRegion secondaryRegion =
                ProfileRegion.Unknown;

            string primaryText;

            string secondaryText =
                string.Empty;

            if (hasGlobal &&
                hasJapan)
            {
                primaryRegion =
                    ProfileRegion.Global;

                secondaryRegion =
                    ProfileRegion.Japan;

                primaryText =
                    "Global";

                secondaryText =
                    "Japan";
            }
            else if (hasGlobal)
            {
                primaryRegion =
                    ProfileRegion.Global;

                primaryText =
                    "Global";
            }
            else
            {
                primaryRegion =
                    ProfileRegion.Japan;

                primaryText =
                    "Japan";
            }

            ContentDialog dialog =
                new()
                {
                    XamlRoot =
                        RootGrid.XamlRoot,

                    Title =
                        "No active profile",

                    Content =
                        "Saved Magia Exedra profile data was found, " +
                        "but no active MadokaExedra folder exists.\n\n" +
                        "Choose which saved profile you want to activate.\n\n" +
                        "No profile data will be deleted.",

                    PrimaryButtonText =
                        primaryText,

                    CloseButtonText =
                        "Cancel",

                    DefaultButton =
                        ContentDialogButton.None
                };

            if (secondaryRegion !=
                ProfileRegion.Unknown)
            {
                dialog.SecondaryButtonText =
                    secondaryText;
            }

            PrepareDialogAnimation(
                dialog
            );

            ContentDialogResult result =
                await dialog.ShowAsync();

            ProfileRegion selected =
                ProfileRegion.Unknown;

            if (result ==
                ContentDialogResult.Primary)
            {
                selected =
                    primaryRegion;
            }
            else if (result ==
                     ContentDialogResult.Secondary)
            {
                selected =
                    secondaryRegion;
            }

            if (selected ==
                ProfileRegion.Unknown)
            {
                return;
            }

            AppLogger.Log(
                $"Parked profile activation requested: {selected}."
            );

            ProfileSwitchResult activationResult =
                profileManager.ActivateParkedProfile(
                    selected
                );

            ShowResult(
                activationResult
            );
        }

        private bool IsActualServerSwitch(
            ProfileRegion current,
            ProfileRegion target)
        {
            if (!profileManager.ActiveProfileExists)
                return false;

            if (profileManager.IsPending(current))
                return false;

            if (current ==
                ProfileRegion.Unknown)
            {
                return false;
            }

            if (current ==
                target)
            {
                return false;
            }

            bool validCurrent =
                current ==
                ProfileRegion.Global ||
                current ==
                ProfileRegion.Japan;

            bool validTarget =
                target ==
                ProfileRegion.Global ||
                target ==
                ProfileRegion.Japan;

            return validCurrent &&
                   validTarget;
        }

        private async Task<bool> ShowAccountLinkWarningAsync()
        {
            CheckBox dontShowAgainCheckBox =
                new()
                {
                    Content =
                        "Do not show again"
                };

            TextBlock warningText =
                new()
                {
                    Text =
                        AccountLinkReminderMessage,

                    FontSize =
                        14,

                    FontWeight =
                        Microsoft.UI.Text.FontWeights.SemiBold,

                    TextWrapping =
                        TextWrapping.Wrap
                };

            TextBlock explanationText =
                new()
                {
                    Text =
                        "Make sure your current account is linked " +
                        "before switching servers so your progress can " +
                        "be recovered if needed.",

                    FontSize =
                        12,

                    Opacity =
                        0.65,

                    TextWrapping =
                        TextWrapping.Wrap
                };

            StackPanel content =
                new()
                {
                    Spacing =
                        16
                };

            content.Children.Add(
                warningText
            );

            content.Children.Add(
                explanationText
            );

            content.Children.Add(
                dontShowAgainCheckBox
            );

            ContentDialog dialog =
                new()
                {
                    XamlRoot =
                        RootGrid.XamlRoot,

                    Title =
                        "Before switching servers",

                    Content =
                        content,

                    PrimaryButtonText =
                        "Continue switching",

                    CloseButtonText =
                        "Cancel",

                    DefaultButton =
                        ContentDialogButton.Primary
                };

            PrepareDialogAnimation(
                dialog
            );

            AppLogger.Log(
                "Account link reminder displayed."
            );

            ContentDialogResult result =
                await dialog.ShowAsync();

            if (result !=
                ContentDialogResult.Primary)
            {
                AppLogger.Log(
                    "Server switch cancelled from account link reminder."
                );

                return false;
            }

            if (dontShowAgainCheckBox.IsChecked ==
                true)
            {
                appPreferences.SetShowAccountLinkWarning(
                    false
                );

                preferencesLoaded =
                    false;

                AccountLinkWarningToggle.IsOn =
                    false;

                preferencesLoaded =
                    true;

                AppLogger.Log(
                    "Account link reminder disabled by user."
                );
            }

            return true;
        }

        private async Task ShowPendingSetupDialogAsync()
        {
            if (pendingDialogOpen)
                return;

            ProfileRegion current =
                profileManager.GetSavedRegion();

            if (!profileManager.IsPending(current))
                return;

            if (!profileManager.ActiveProfileExists)
                return;

            pendingDialogOpen =
                true;

            TextBlock descriptionText =
                new()
                {
                    TextWrapping =
                        TextWrapping.Wrap
                };

            TextBlock launchStatusText =
                new()
                {
                    TextWrapping =
                        TextWrapping.Wrap,

                    Opacity =
                        0.7
                };

            Button launchButton =
                new()
                {
                    Content =
                        "▶  Launch via Steam",

                    HorizontalAlignment =
                        HorizontalAlignment.Stretch
                };

            AttachButtonAnimations(
                launchButton
            );

            if (current ==
                ProfileRegion.PendingJapan)
            {
                descriptionText.Text =
                    "A clean Japanese profile has been prepared.\n\n" +
                    "Initialize it in Magia Exedra. " +
                    "When you have confirmed that the correct Japanese " +
                    "profile was created, close the game and return here.";
            }
            else
            {
                descriptionText.Text =
                    "A clean Global profile has been prepared.\n\n" +
                    "Initialize it in Magia Exedra. " +
                    "When you have confirmed that the correct Global " +
                    "profile was created, close the game and return here.";
            }

            StackPanel content =
                new()
                {
                    Spacing =
                        16
                };

            content.Children.Add(
                descriptionText
            );

            content.Children.Add(
                launchButton
            );

            content.Children.Add(
                launchStatusText
            );

            ContentDialog dialog =
                new()
                {
                    XamlRoot =
                        RootGrid.XamlRoot,

                    Title =
                        "Finish profile setup",

                    Content =
                        content,

                    PrimaryButtonText =
                        "Confirm setup",

                    SecondaryButtonText =
                        "Cancel setup",

                    CloseButtonText =
                        "Not now",

                    DefaultButton =
                        ContentDialogButton.Primary
                };

            PrepareDialogAnimation(
                dialog
            );

            launchButton.Click +=
                (sender, args) =>
                {
                    if (gameService.IsGameRunning())
                    {
                        launchStatusText.Text =
                            "Magia Exedra is already running.";

                        return;
                    }

                    bool launched =
                        gameService.LaunchViaSteam(
                            out string errorMessage
                        );

                    if (launched)
                    {
                        AppLogger.Log(
                            "Steam launch requested from pending setup."
                        );

                        launchStatusText.Text =
                            "Launch request sent to Steam. " +
                            "Return here after setup and close the game " +
                            "before confirming.";
                    }
                    else
                    {
                        AppLogger.Log(
                            $"Steam launch failed during pending setup: " +
                            $"{errorMessage}"
                        );

                        launchStatusText.Text =
                            $"Could not open Steam: {errorMessage}";
                    }

                    RefreshUI();
                };

            dialog.PrimaryButtonClick +=
                (sender, args) =>
                {
                    if (gameService.IsGameRunning())
                    {
                        args.Cancel =
                            true;

                        launchStatusText.Text =
                            "Close Magia Exedra before confirming the profile.";
                    }
                };

            dialog.SecondaryButtonClick +=
                (sender, args) =>
                {
                    if (gameService.IsGameRunning())
                    {
                        args.Cancel =
                            true;

                        launchStatusText.Text =
                            "Close Magia Exedra before cancelling the setup.";
                    }
                };

            ContentDialogResult result;

            try
            {
                result =
                    await dialog.ShowAsync();
            }
            finally
            {
                pendingDialogOpen =
                    false;
            }

            if (result ==
                ContentDialogResult.Primary)
            {
                AppLogger.Log(
                    $"Pending setup confirmation requested: {current}."
                );

                ProfileSwitchResult confirmResult =
                    profileManager.ConfirmPendingProfile();

                ShowResult(
                    confirmResult
                );

                SyncProfileSelectorToCurrent();
            }
            else if (result ==
                     ContentDialogResult.Secondary)
            {
                AppLogger.Log(
                    $"Pending setup cancellation requested: {current}."
                );

                ProfileSwitchResult cancelResult =
                    profileManager.CancelPendingProfile();

                ShowResult(
                    cancelResult
                );

                SyncProfileSelectorToCurrent();
            }

            RefreshUI();
        }

        private void RefreshUI()
        {
            ProfileRegion current =
                profileManager.GetSavedRegion();

            bool activeExists =
                profileManager.ActiveProfileExists;

            bool pending =
                profileManager.IsPending(current) &&
                activeExists;

            bool gameRunning =
                gameService.IsGameRunning();

            if (!activeExists)
            {
                CurrentProfileText.Text =
                    "No active server";

                CurrentProfileSubtitleText.Text =
                    "Choose a server to get started.";

                SettingsCurrentProfileText.Text =
                    "No active profile";
            }
            else
            {
                switch (current)
                {
                    case ProfileRegion.Global:

                        CurrentProfileText.Text =
                            "Global server";

                        CurrentProfileSubtitleText.Text =
                            "Your Global profile is currently active.";

                        SettingsCurrentProfileText.Text =
                            "Global server";

                        break;

                    case ProfileRegion.Japan:

                        CurrentProfileText.Text =
                            "Japan server";

                        CurrentProfileSubtitleText.Text =
                            "Your Japanese profile is currently active.";

                        SettingsCurrentProfileText.Text =
                            "Japan server";

                        break;

                    case ProfileRegion.PendingGlobal:

                        CurrentProfileText.Text =
                            "Global server · Setup";

                        CurrentProfileSubtitleText.Text =
                            "Finish setting up this profile before switching.";

                        SettingsCurrentProfileText.Text =
                            "Global server · Setup in progress";

                        break;

                    case ProfileRegion.PendingJapan:

                        CurrentProfileText.Text =
                            "Japan server · Setup";

                        CurrentProfileSubtitleText.Text =
                            "Finish setting up this profile before switching.";

                        SettingsCurrentProfileText.Text =
                            "Japan server · Setup in progress";

                        break;

                    default:

                        CurrentProfileText.Text =
                            "Not configured";

                        CurrentProfileSubtitleText.Text =
                            "Identify the active profile to continue.";

                        SettingsCurrentProfileText.Text =
                            "Not identified";

                        break;
                }
            }

            string globalState;

            if (current ==
                ProfileRegion.Global &&
                activeExists)
            {
                globalState =
                    "Global server: Active";
            }
            else if (current ==
                     ProfileRegion.PendingGlobal &&
                     activeExists)
            {
                globalState =
                    "Global server: Setup";
            }
            else if (
                profileManager.GlobalProfileExists)
            {
                globalState =
                    "Global server: Ready";
            }
            else
            {
                globalState =
                    "Global server: Not configured";
            }

            string japanState;

            if (current ==
                ProfileRegion.Japan &&
                activeExists)
            {
                japanState =
                    "Japan server: Active";
            }
            else if (current ==
                     ProfileRegion.PendingJapan &&
                     activeExists)
            {
                japanState =
                    "Japan server: Setup";
            }
            else if (
                profileManager.JapanProfileExists)
            {
                japanState =
                    "Japan server: Ready";
            }
            else
            {
                japanState =
                    "Japan server: Not configured";
            }

            ProfileAvailabilityText.Text =
                $"{globalState}   •   {japanState}";

            if (gameRunning)
            {
                GameStatusText.Text =
                    "Magia Exedra is running";

                GameStatusSubtitleText.Text =
                    "Profile switching is locked until the game closes.";

                GameStatusIndicator.Fill =
                    new SolidColorBrush(
                        Colors.MediumSeaGreen
                    );
            }
            else
            {
                GameStatusText.Text =
                    "Magia Exedra is not running";

                GameStatusSubtitleText.Text =
                    "Profile switching is available.";

                GameStatusIndicator.Fill =
                    new SolidColorBrush(
                        Colors.IndianRed
                    );
            }

            PendingSetupButton.Visibility =
                pending
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            LaunchButton.IsEnabled =
                !isSwitching &&
                !gameRunning &&
                activeExists;

            ReidentifyProfileButton.IsEnabled =
                !isSwitching &&
                !gameRunning &&
                activeExists &&
                !pending;

            UpdateProfileSwitchControls();
        }

        private void SyncProfileSelectorToCurrent()
        {
            ProfileRegion current =
                profileManager.GetSavedRegion();

            switch (current)
            {
                case ProfileRegion.Global:
                case ProfileRegion.PendingGlobal:

                    ProfileSelector.SelectedIndex =
                        0;

                    break;

                case ProfileRegion.Japan:
                case ProfileRegion.PendingJapan:

                    ProfileSelector.SelectedIndex =
                        1;

                    break;

                default:

                    ProfileSelector.SelectedIndex =
                        -1;

                    break;
            }
        }

        private ProfileRegion GetSelectedProfileRegion()
        {
            if (ProfileSelector.SelectedItem
                is not ComboBoxItem item)
            {
                return ProfileRegion.Unknown;
            }

            string? tag =
                item.Tag?.ToString();

            return tag switch
            {
                "Global" =>
                    ProfileRegion.Global,

                "Japan" =>
                    ProfileRegion.Japan,

                _ =>
                    ProfileRegion.Unknown
            };
        }

        private void UpdateProfileSwitchControls()
        {
            ProfileRegion current =
                profileManager.GetSavedRegion();

            ProfileRegion selected =
                GetSelectedProfileRegion();

            bool activeExists =
                profileManager.ActiveProfileExists;

            bool pending =
                profileManager.IsPending(current) &&
                activeExists;

            bool gameRunning =
                gameService.IsGameRunning();

            bool canInteract =
                !isSwitching &&
                !pending &&
                !gameRunning;

            ProfileSelector.IsEnabled =
                canInteract;

            if (!canInteract ||
                selected ==
                ProfileRegion.Unknown)
            {
                ProfileSwitchButton.IsEnabled =
                    false;

                ProfileSwitchButton.Content =
                    "Switch profile";

                return;
            }

            if (activeExists &&
                current ==
                selected)
            {
                ProfileSwitchButton.IsEnabled =
                    false;

                ProfileSwitchButton.Content =
                    "Current profile";

                return;
            }

            if (activeExists &&
                current ==
                ProfileRegion.Unknown)
            {
                ProfileSwitchButton.IsEnabled =
                    true;

                ProfileSwitchButton.Content =
                    "Identify profile";

                return;
            }

            bool selectedExists =
                selected switch
                {
                    ProfileRegion.Global =>
                        profileManager.GlobalProfileExists,

                    ProfileRegion.Japan =>
                        profileManager.JapanProfileExists,

                    _ =>
                        false
                };

            ProfileSwitchButton.IsEnabled =
                true;

            if (!activeExists &&
                selectedExists)
            {
                ProfileSwitchButton.Content =
                    "Activate profile";
            }
            else if (selectedExists)
            {
                ProfileSwitchButton.Content =
                    "Switch profile";
            }
            else
            {
                ProfileSwitchButton.Content =
                    "Set up profile";
            }
        }

        private void ProfileSelector_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            UpdateProfileSwitchControls();
        }

        private void ProfileSwitchButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            ProfileRegion selected =
                GetSelectedProfileRegion();

            if (selected ==
                ProfileRegion.Unknown)
            {
                return;
            }

            HandleProfileButton(
                selected
            );
        }

        private async void HandleProfileButton(
            ProfileRegion target)
        {
            if (isSwitching)
                return;

            if (gameService.IsGameRunning())
            {
                ShowGameRunningWarning();

                RefreshUI();

                return;
            }

            ProfileRegion current =
                profileManager.GetSavedRegion();

            if (profileManager.ActiveProfileExists &&
                current ==
                target)
            {
                return;
            }

            if (IsActualServerSwitch(
                    current,
                    target) &&
                appPreferences.GetShowAccountLinkWarning())
            {
                bool continueSwitch =
                    await ShowAccountLinkWarningAsync();

                if (!continueSwitch)
                {
                    SyncProfileSelectorToCurrent();

                    RefreshUI();

                    return;
                }
            }

            AppLogger.Log(
                $"Profile action requested: {current} -> {target}."
            );

            isSwitching =
                true;

            RefreshUI();

            bool openPendingDialog =
                false;

            try
            {
                ProfileSwitchResult result;

                if (profileManager.ActiveProfileExists &&
                    current ==
                    ProfileRegion.Unknown)
                {
                    profileManager.SaveRegion(
                        target
                    );

                    result =
                        new ProfileSwitchResult(
                            true,
                            false,
                            $"Active profile identified as {target}."
                        );
                }
                else if (
                    !profileManager.ActiveProfileExists)
                {
                    bool targetExists =
                        target ==
                        ProfileRegion.Global
                            ? profileManager.GlobalProfileExists
                            : profileManager.JapanProfileExists;

                    bool anyParkedProfile =
                        profileManager.GlobalProfileExists ||
                        profileManager.JapanProfileExists;

                    if (targetExists)
                    {
                        result =
                            profileManager.ActivateParkedProfile(
                                target
                            );
                    }
                    else if (!anyParkedProfile)
                    {
                        result =
                            profileManager.BeginFreshProfileSetup(
                                target
                            );
                    }
                    else
                    {
                        result =
                            new ProfileSwitchResult(
                                false,
                                false,
                                "Activate the existing saved profile " +
                                "before creating another profile."
                            );
                    }
                }
                else
                {
                    result =
                        profileManager.SwitchProfile(
                            target
                        );
                }

                ShowResult(
                    result
                );

                if (result.Success)
                {
                    SyncProfileSelectorToCurrent();
                }

                if (result.Success &&
                    result.CreatedNewProfile)
                {
                    openPendingDialog =
                        true;
                }
            }
            finally
            {
                isSwitching =
                    false;

                RefreshUI();
            }

            if (openPendingDialog)
            {
                await ShowPendingSetupDialogAsync();
            }
        }

        private async void PendingSetupButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            await ShowPendingSetupDialogAsync();
        }

        private void LaunchButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (gameService.IsGameRunning())
            {
                ShowGameRunningWarning();

                RefreshUI();

                return;
            }

            if (!profileManager.ActiveProfileExists)
            {
                ShowInfoBarAnimated(
                    StatusInfoBar,
                    "No active profile",
                    "No active MadokaExedra profile was found.",
                    InfoBarSeverity.Error,
                    autoHide: false
                );

                return;
            }

            bool launched =
                gameService.LaunchViaSteam(
                    out string errorMessage
                );

            if (launched)
            {
                AppLogger.Log(
                    "Steam launch requested successfully."
                );

                ShowInfoBarAnimated(
                    StatusInfoBar,
                    "Launching Magia Exedra",
                    "The launch request was sent to Steam.",
                    InfoBarSeverity.Informational,
                    autoHide: true
                );
            }
            else
            {
                AppLogger.Log(
                    $"Steam launch failed: {errorMessage}"
                );

                ShowInfoBarAnimated(
                    StatusInfoBar,
                    "Could not open Steam",
                    errorMessage,
                    InfoBarSeverity.Error,
                    autoHide: false
                );
            }

            RefreshUI();
        }

        private void OpenProfilesFolderButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                if (!Directory.Exists(
                    profileManager.RootPath))
                {
                    Directory.CreateDirectory(
                        profileManager.RootPath
                    );
                }

                Process.Start(
                    new ProcessStartInfo
                    {
                        FileName =
                            profileManager.RootPath,

                        UseShellExecute =
                            true
                    }
                );
            }
            catch (Exception ex)
            {
                AppLogger.LogError(
                    "Could not open profile folder",
                    ex
                );

                ShowInfoBarAnimated(
                    SettingsInfoBar,
                    "Could not open folder",
                    ex.Message,
                    InfoBarSeverity.Error,
                    autoHide: false
                );
            }
        }

        private void OpenLogsFolderButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(
                    AppLogger.LogDirectory
                );

                Process.Start(
                    new ProcessStartInfo
                    {
                        FileName =
                            AppLogger.LogDirectory,

                        UseShellExecute =
                            true
                    }
                );
            }
            catch (Exception ex)
            {
                AppLogger.LogError(
                    "Could not open logs folder",
                    ex
                );

                ShowInfoBarAnimated(
                    SettingsInfoBar,
                    "Could not open logs",
                    ex.Message,
                    InfoBarSeverity.Error,
                    autoHide: false
                );
            }
        }

        private void TikTokButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            OpenExternalLink(
                TikTokUrl,
                "TikTok"
            );
        }

        private void TwitterButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            OpenExternalLink(
                TwitterUrl,
                "X"
            );
        }

        private void GitHubButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            OpenExternalLink(
                GitHubUrl,
                "GitHub"
            );
        }

        private void OpenExternalLink(
            string url,
            string serviceName)
        {
            try
            {
                Process.Start(
                    new ProcessStartInfo
                    {
                        FileName =
                            url,

                        UseShellExecute =
                            true
                    }
                );

                AppLogger.Log(
                    $"{serviceName} profile opened."
                );
            }
            catch (Exception ex)
            {
                AppLogger.LogError(
                    $"Could not open {serviceName}",
                    ex
                );

                ShowInfoBarAnimated(
                    SettingsInfoBar,
                    $"Could not open {serviceName}",
                    ex.Message,
                    InfoBarSeverity.Error,
                    autoHide: false
                );
            }
        }

        private void AccountLinkWarningToggle_Toggled(
            object sender,
            RoutedEventArgs e)
        {
            if (!preferencesLoaded)
                return;

            appPreferences.SetShowAccountLinkWarning(
                AccountLinkWarningToggle.IsOn
            );

            AppLogger.Log(
                AccountLinkWarningToggle.IsOn
                    ? "Account link reminder enabled."
                    : "Account link reminder disabled."
            );

            ShowSettingsSuccess(
                "Reminder preference updated",
                AccountLinkWarningToggle.IsOn
                    ? "The account link reminder will be shown before switching servers."
                    : "The popup reminder is disabled. The red reminder remains visible."
            );
        }

        private async void ReidentifyProfileButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (gameService.IsGameRunning())
            {
                ShowSettingsWarning(
                    "Magia Exedra is running",
                    "Close the game before changing profile identification."
                );

                return;
            }

            if (!profileManager.ActiveProfileExists)
            {
                ShowSettingsError(
                    "No active profile",
                    "No active MadokaExedra folder was found."
                );

                return;
            }

            ProfileRegion current =
                profileManager.GetSavedRegion();

            if (profileManager.IsPending(current))
            {
                ShowSettingsWarning(
                    "Setup in progress",
                    "Finish or cancel the current profile setup first."
                );

                return;
            }

            ContentDialog dialog =
                new()
                {
                    XamlRoot =
                        RootGrid.XamlRoot,

                    Title =
                        "Re-identify active server",

                    Content =
                        "Choose the server that belongs to the active " +
                        "MadokaExedra folder.\n\n" +
                        "This changes only Exedra Profile Switcher's " +
                        "local identification state. " +
                        "Profile contents will not be modified.",

                    PrimaryButtonText =
                        "Global server",

                    SecondaryButtonText =
                        "Japan server",

                    CloseButtonText =
                        "Cancel",

                    DefaultButton =
                        ContentDialogButton.None
                };

            PrepareDialogAnimation(
                dialog
            );

            ContentDialogResult result =
                await dialog.ShowAsync();

            ProfileRegion selected =
                result switch
                {
                    ContentDialogResult.Primary =>
                        ProfileRegion.Global,

                    ContentDialogResult.Secondary =>
                        ProfileRegion.Japan,

                    _ =>
                        ProfileRegion.Unknown
                };

            if (selected ==
                ProfileRegion.Unknown)
            {
                return;
            }

            bool conflictingParkedProfile =
                selected switch
                {
                    ProfileRegion.Global =>
                        profileManager.GlobalProfileExists,

                    ProfileRegion.Japan =>
                        profileManager.JapanProfileExists,

                    _ =>
                        false
                };

            if (conflictingParkedProfile)
            {
                string serverName =
                    selected ==
                    ProfileRegion.Global
                        ? "Global"
                        : "Japan";

                ShowSettingsError(
                    "Identification conflict",
                    $"The active profile cannot be identified as {serverName} " +
                    $"because a parked {serverName} profile already exists."
                );

                AppLogger.Log(
                    $"Re-identification blocked due to parked " +
                    $"{selected} profile conflict."
                );

                return;
            }

            profileManager.SaveRegion(
                selected
            );

            AppLogger.Log(
                $"Active profile re-identified: " +
                $"{current} -> {selected}."
            );

            SyncProfileSelectorToCurrent();

            RefreshUI();

            ShowSettingsSuccess(
                "Profile identification updated",
                selected ==
                    ProfileRegion.Global
                    ? "The active profile is now identified as Global server."
                    : "The active profile is now identified as Japan server."
            );
        }

        private void ShowSettingsSuccess(
            string title,
            string message)
        {
            ShowInfoBarAnimated(
                SettingsInfoBar,
                title,
                message,
                InfoBarSeverity.Success,
                autoHide: true
            );
        }

        private void ShowSettingsWarning(
            string title,
            string message)
        {
            ShowInfoBarAnimated(
                SettingsInfoBar,
                title,
                message,
                InfoBarSeverity.Warning,
                autoHide: false
            );
        }

        private void ShowSettingsError(
            string title,
            string message)
        {
            ShowInfoBarAnimated(
                SettingsInfoBar,
                title,
                message,
                InfoBarSeverity.Error,
                autoHide: false
            );
        }

        private void ShowGameRunningWarning()
        {
            AppLogger.Log(
                "Profile operation blocked because Magia Exedra is running."
            );

            ShowInfoBarAnimated(
                StatusInfoBar,
                "Magia Exedra is running",
                "Close the game before modifying profiles.",
                InfoBarSeverity.Warning,
                autoHide: false
            );
        }

        private void ShowResult(
            ProfileSwitchResult result)
        {
            if (result.Success)
            {
                AppLogger.Log(
                    $"Profile operation succeeded: {result.Message}"
                );
            }
            else
            {
                AppLogger.Log(
                    $"Profile operation failed: {result.Message}"
                );
            }

            ShowInfoBarAnimated(
                StatusInfoBar,
                result.Success
                    ? "Profile ready"
                    : "Operation failed",
                result.Message,
                result.Success
                    ? InfoBarSeverity.Success
                    : InfoBarSeverity.Error,
                autoHide: result.Success
            );
        }

        private void ShowInfoBarAnimated(
            InfoBar infoBar,
            string title,
            string message,
            InfoBarSeverity severity,
            bool autoHide)
        {
            infoBar.Title =
                title;

            infoBar.Message =
                message;

            infoBar.Severity =
                severity;

            TranslateTransform transform =
                GetInfoBarTransform(
                    infoBar
                );

            infoBar.Opacity =
                0;

            transform.Y =
                8;

            infoBar.IsOpen =
                true;

            _ = AnimateInfoBarInAsync(
                infoBar
            );

            if (autoHide)
            {
                _ = HideInfoBarAfterDelayAsync(
                    infoBar,
                    title,
                    message
                );
            }
        }

        private async Task HideInfoBarAfterDelayAsync(
            InfoBar infoBar,
            string expectedTitle,
            string expectedMessage)
        {
            await Task.Delay(
                3000
            );

            if (!infoBar.IsOpen)
                return;

            if (infoBar.Title?.ToString() !=
                expectedTitle)
            {
                return;
            }

            if (infoBar.Message !=
                expectedMessage)
            {
                return;
            }

            infoBar.IsOpen =
                false;
        }

        private async void InfoBar_Closing(
            InfoBar sender,
            InfoBarClosingEventArgs args)
        {
            if (infoBarsAllowedToClose.Remove(
                sender))
            {
                return;
            }

            if (infoBarsAnimatingClose.Contains(
                sender))
            {
                args.Cancel =
                    true;

                return;
            }

            string? expectedTitle =
                sender.Title?.ToString();

            string expectedMessage =
                sender.Message ?? string.Empty;

            args.Cancel =
                true;

            infoBarsAnimatingClose.Add(
                sender
            );

            try
            {
                await AnimateInfoBarOutAsync(
                    sender
                );
            }
            finally
            {
                infoBarsAnimatingClose.Remove(
                    sender
                );
            }

            bool messageChanged =
                sender.Title?.ToString() !=
                    expectedTitle ||
                (sender.Message ?? string.Empty) !=
                    expectedMessage;

            if (messageChanged)
            {
                TranslateTransform transform =
                    GetInfoBarTransform(
                        sender
                    );

                sender.Opacity =
                    1;

                transform.Y =
                    0;

                return;
            }

            infoBarsAllowedToClose.Add(
                sender
            );

            sender.IsOpen =
                false;
        }

        private TranslateTransform GetInfoBarTransform(
            InfoBar infoBar)
        {
            if (infoBar.RenderTransform
                is TranslateTransform existingTransform)
            {
                return existingTransform;
            }

            TranslateTransform transform =
                new();

            infoBar.RenderTransform =
                transform;

            return transform;
        }

        private Task AnimateInfoBarInAsync(
            InfoBar infoBar)
        {
            TranslateTransform transform =
                GetInfoBarTransform(
                    infoBar
                );

            return AnimateInfoBarAsync(
                infoBar,
                transform,
                fromOpacity: 0,
                toOpacity: 1,
                fromY: 8,
                toY: 0,
                durationMs: 180
            );
        }

        private Task AnimateInfoBarOutAsync(
            InfoBar infoBar)
        {
            TranslateTransform transform =
                GetInfoBarTransform(
                    infoBar
                );

            return AnimateInfoBarAsync(
                infoBar,
                transform,
                fromOpacity: infoBar.Opacity,
                toOpacity: 0,
                fromY: transform.Y,
                toY: 7,
                durationMs: 130
            );
        }

        private Task AnimateInfoBarAsync(
            InfoBar infoBar,
            TranslateTransform transform,
            double fromOpacity,
            double toOpacity,
            double fromY,
            double toY,
            int durationMs)
        {
            TaskCompletionSource<bool> completion =
                new();

            CubicEase easing =
                new()
                {
                    EasingMode =
                        EasingMode.EaseOut
                };

            DoubleAnimation opacityAnimation =
                new()
                {
                    From =
                        fromOpacity,

                    To =
                        toOpacity,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            durationMs
                        ),

                    EasingFunction =
                        easing
                };

            DoubleAnimation positionAnimation =
                new()
                {
                    From =
                        fromY,

                    To =
                        toY,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            durationMs
                        ),

                    EasingFunction =
                        easing
                };

            Storyboard.SetTarget(
                opacityAnimation,
                infoBar
            );

            Storyboard.SetTargetProperty(
                opacityAnimation,
                "Opacity"
            );

            Storyboard.SetTarget(
                positionAnimation,
                transform
            );

            Storyboard.SetTargetProperty(
                positionAnimation,
                "Y"
            );

            Storyboard storyboard =
                new();

            storyboard.Children.Add(
                opacityAnimation
            );

            storyboard.Children.Add(
                positionAnimation
            );

            storyboard.Completed +=
                (sender, args) =>
                {
                    infoBar.Opacity =
                        toOpacity;

                    transform.Y =
                        toY;

                    completion.TrySetResult(
                        true
                    );
                };

            storyboard.Begin();

            return completion.Task;
        }

        private void PrepareDialogAnimation(
            ContentDialog dialog)
        {
            dialog.RenderTransformOrigin =
                new Windows.Foundation.Point(
                    0.5,
                    0.5
                );

            CompositeTransform transform =
                new()
                {
                    ScaleX =
                        0.975,

                    ScaleY =
                        0.975,

                    TranslateY =
                        8
                };

            dialog.RenderTransform =
                transform;

            dialog.Opacity =
                0;

            dialog.Opened +=
                (sender, args) =>
                {
                    AnimateDialogIn(
                        dialog,
                        transform
                    );
                };
        }

        private void AnimateDialogIn(
            ContentDialog dialog,
            CompositeTransform transform)
        {
            CubicEase easing =
                new()
                {
                    EasingMode =
                        EasingMode.EaseOut
                };

            DoubleAnimation opacityAnimation =
                new()
                {
                    From =
                        0,

                    To =
                        1,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            190
                        ),

                    EasingFunction =
                        easing
                };

            DoubleAnimation scaleXAnimation =
                new()
                {
                    From =
                        0.975,

                    To =
                        1,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            190
                        ),

                    EasingFunction =
                        easing
                };

            DoubleAnimation scaleYAnimation =
                new()
                {
                    From =
                        0.975,

                    To =
                        1,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            190
                        ),

                    EasingFunction =
                        easing
                };

            DoubleAnimation positionAnimation =
                new()
                {
                    From =
                        8,

                    To =
                        0,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            190
                        ),

                    EasingFunction =
                        easing
                };

            Storyboard.SetTarget(
                opacityAnimation,
                dialog
            );

            Storyboard.SetTargetProperty(
                opacityAnimation,
                "Opacity"
            );

            Storyboard.SetTarget(
                scaleXAnimation,
                transform
            );

            Storyboard.SetTargetProperty(
                scaleXAnimation,
                "ScaleX"
            );

            Storyboard.SetTarget(
                scaleYAnimation,
                transform
            );

            Storyboard.SetTargetProperty(
                scaleYAnimation,
                "ScaleY"
            );

            Storyboard.SetTarget(
                positionAnimation,
                transform
            );

            Storyboard.SetTargetProperty(
                positionAnimation,
                "TranslateY"
            );

            Storyboard storyboard =
                new();

            storyboard.Children.Add(
                opacityAnimation
            );

            storyboard.Children.Add(
                scaleXAnimation
            );

            storyboard.Children.Add(
                scaleYAnimation
            );

            storyboard.Children.Add(
                positionAnimation
            );

            storyboard.Completed +=
                (sender, args) =>
                {
                    dialog.Opacity =
                        1;

                    transform.ScaleX =
                        1;

                    transform.ScaleY =
                        1;

                    transform.TranslateY =
                        0;
                };

            storyboard.Begin();
        }

        private void GameStatusTimer_Tick(
            object? sender,
            object e)
        {
            if (!isSwitching)
            {
                RefreshUI();
            }
        }

        private void MainWindow_Closed(
            object sender,
            WindowEventArgs args)
        {
            AppLogger.Log(
                "Application closed."
            );

            gameStatusTimer.Stop();

            RootGrid.ActualThemeChanged -=
                RootGrid_ActualThemeChanged;

            Activated -=
                MainWindow_Activated;

            if (acrylicController != null)
            {
                acrylicController.RemoveAllSystemBackdropTargets();

                acrylicController.Dispose();

                acrylicController =
                    null;
            }

            backdropConfiguration =
                null;
        }

        // Menu transitions

        private async Task SwitchViewAsync(
            FrameworkElement viewToShow,
            FrameworkElement viewToHide)
        {
            if (viewToShow.Visibility ==
                Visibility.Visible)
            {
                return;
            }

            await AnimateViewOutAsync(
                viewToHide
            );

            viewToHide.Visibility =
                Visibility.Collapsed;

            viewToHide.Opacity =
                1;

            if (viewToHide.RenderTransform
                is TranslateTransform oldTransform)
            {
                oldTransform.X =
                    0;
            }

            viewToShow.Visibility =
                Visibility.Visible;

            await AnimateViewInAsync(
                viewToShow
            );
        }

        private Task AnimateViewInAsync(
            FrameworkElement element)
        {
            return AnimateViewAsync(
                element,
                fromOpacity: 0,
                toOpacity: 1,
                fromX: 14,
                toX: 0,
                durationMs: 180
            );
        }

        private Task AnimateViewOutAsync(
            FrameworkElement element)
        {
            return AnimateViewAsync(
                element,
                fromOpacity: 1,
                toOpacity: 0,
                fromX: 0,
                toX: -8,
                durationMs: 100
            );
        }

        private Task AnimateViewAsync(
            FrameworkElement element,
            double fromOpacity,
            double toOpacity,
            double fromX,
            double toX,
            int durationMs)
        {
            TaskCompletionSource<bool> completion =
                new();

            TranslateTransform transform;

            if (element.RenderTransform
                is TranslateTransform existingTransform)
            {
                transform =
                    existingTransform;
            }
            else
            {
                transform =
                    new TranslateTransform();

                element.RenderTransform =
                    transform;
            }

            QuadraticEase easing =
                new()
                {
                    EasingMode =
                        EasingMode.EaseOut
                };

            DoubleAnimation opacityAnimation =
                new()
                {
                    From =
                        fromOpacity,

                    To =
                        toOpacity,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            durationMs
                        ),

                    EasingFunction =
                        easing
                };

            DoubleAnimation positionAnimation =
                new()
                {
                    From =
                        fromX,

                    To =
                        toX,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            durationMs
                        ),

                    EasingFunction =
                        easing
                };

            Storyboard.SetTarget(
                opacityAnimation,
                element
            );

            Storyboard.SetTargetProperty(
                opacityAnimation,
                "Opacity"
            );

            Storyboard.SetTarget(
                positionAnimation,
                transform
            );

            Storyboard.SetTargetProperty(
                positionAnimation,
                "X"
            );

            Storyboard storyboard =
                new();

            storyboard.Children.Add(
                opacityAnimation
            );

            storyboard.Children.Add(
                positionAnimation
            );

            storyboard.Completed +=
                (sender, args) =>
                {
                    element.Opacity =
                        toOpacity;

                    transform.X =
                        toX;

                    completion.TrySetResult(
                        true
                    );
                };

            storyboard.Begin();

            return completion.Task;
        }

        // Standard button animations

        private void AttachButtonAnimations(
            Button button)
        {
            button.RenderTransformOrigin =
                new Windows.Foundation.Point(
                    0.5,
                    0.5
                );

            button.RenderTransform =
                new ScaleTransform
                {
                    ScaleX = 1,
                    ScaleY = 1
                };

            button.PointerPressed +=
                AnimatedButton_PointerPressed;

            button.PointerReleased +=
                AnimatedButton_PointerReleased;

            button.PointerCanceled +=
                AnimatedButton_PointerCanceled;

            button.PointerExited +=
                AnimatedButton_PointerExited;
        }

        private void AnimatedButton_PointerPressed(
            object sender,
            PointerRoutedEventArgs e)
        {
            if (sender is Button button &&
                button.IsEnabled)
            {
                AnimateButtonScale(
                    button,
                    0.975,
                    70
                );
            }
        }

        private void AnimatedButton_PointerReleased(
            object sender,
            PointerRoutedEventArgs e)
        {
            if (sender is Button button)
            {
                AnimateButtonScale(
                    button,
                    1.0,
                    130
                );
            }
        }

        private void AnimatedButton_PointerCanceled(
            object sender,
            PointerRoutedEventArgs e)
        {
            if (sender is Button button)
            {
                AnimateButtonScale(
                    button,
                    1.0,
                    130
                );
            }
        }

        private void AnimatedButton_PointerExited(
            object sender,
            PointerRoutedEventArgs e)
        {
            if (sender is Button button)
            {
                AnimateButtonScale(
                    button,
                    1.0,
                    130
                );
            }
        }

        private void AnimateButtonScale(
            Button button,
            double targetScale,
            int durationMs)
        {
            if (button.RenderTransform
                is not ScaleTransform transform)
            {
                return;
            }

            double currentScaleX =
                transform.ScaleX;

            double currentScaleY =
                transform.ScaleY;

            QuadraticEase easing =
                new()
                {
                    EasingMode =
                        EasingMode.EaseOut
                };

            DoubleAnimation scaleXAnimation =
                new()
                {
                    From =
                        currentScaleX,

                    To =
                        targetScale,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            durationMs
                        ),

                    EasingFunction =
                        easing
                };

            DoubleAnimation scaleYAnimation =
                new()
                {
                    From =
                        currentScaleY,

                    To =
                        targetScale,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            durationMs
                        ),

                    EasingFunction =
                        easing
                };

            Storyboard.SetTarget(
                scaleXAnimation,
                transform
            );

            Storyboard.SetTargetProperty(
                scaleXAnimation,
                "ScaleX"
            );

            Storyboard.SetTarget(
                scaleYAnimation,
                transform
            );

            Storyboard.SetTargetProperty(
                scaleYAnimation,
                "ScaleY"
            );

            Storyboard storyboard =
                new();

            storyboard.Children.Add(
                scaleXAnimation
            );

            storyboard.Children.Add(
                scaleYAnimation
            );

            storyboard.Begin();
        }

        // Social button animations

        private void AttachSocialButtonAnimations(
            Button button)
        {
            button.RenderTransformOrigin =
                new Windows.Foundation.Point(
                    0.5,
                    0.5
                );

            button.RenderTransform =
                new CompositeTransform
                {
                    ScaleX = 1,
                    ScaleY = 1,
                    TranslateY = 0
                };

            button.PointerEntered +=
                SocialButton_PointerEntered;

            button.PointerExited +=
                SocialButton_PointerExited;

            button.PointerPressed +=
                SocialButton_PointerPressed;

            button.PointerReleased +=
                SocialButton_PointerReleased;

            button.PointerCanceled +=
                SocialButton_PointerCanceled;
        }

        private void SocialButton_PointerEntered(
            object sender,
            PointerRoutedEventArgs e)
        {
            if (sender is Button button)
            {
                AnimateSocialButton(
                    button,
                    targetScale: 1.10,
                    targetY: -2,
                    targetOpacity: 1,
                    durationMs: 140
                );
            }
        }

        private void SocialButton_PointerExited(
            object sender,
            PointerRoutedEventArgs e)
        {
            if (sender is Button button)
            {
                AnimateSocialButton(
                    button,
                    targetScale: 1,
                    targetY: 0,
                    targetOpacity: 0.72,
                    durationMs: 150
                );
            }
        }

        private void SocialButton_PointerPressed(
            object sender,
            PointerRoutedEventArgs e)
        {
            if (sender is Button button)
            {
                AnimateSocialButton(
                    button,
                    targetScale: 0.94,
                    targetY: 0,
                    targetOpacity: 0.92,
                    durationMs: 65
                );
            }
        }

        private void SocialButton_PointerReleased(
            object sender,
            PointerRoutedEventArgs e)
        {
            if (sender is Button button)
            {
                AnimateSocialButton(
                    button,
                    targetScale: 1.10,
                    targetY: -2,
                    targetOpacity: 1,
                    durationMs: 125
                );
            }
        }

        private void SocialButton_PointerCanceled(
            object sender,
            PointerRoutedEventArgs e)
        {
            if (sender is Button button)
            {
                AnimateSocialButton(
                    button,
                    targetScale: 1,
                    targetY: 0,
                    targetOpacity: 0.72,
                    durationMs: 130
                );
            }
        }

        private void AnimateSocialButton(
            Button button,
            double targetScale,
            double targetY,
            double targetOpacity,
            int durationMs)
        {
            if (button.RenderTransform
                is not CompositeTransform transform)
            {
                return;
            }

            CubicEase easing =
                new()
                {
                    EasingMode =
                        EasingMode.EaseOut
                };

            DoubleAnimation scaleXAnimation =
                new()
                {
                    From =
                        transform.ScaleX,

                    To =
                        targetScale,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            durationMs
                        ),

                    EasingFunction =
                        easing
                };

            DoubleAnimation scaleYAnimation =
                new()
                {
                    From =
                        transform.ScaleY,

                    To =
                        targetScale,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            durationMs
                        ),

                    EasingFunction =
                        easing
                };

            DoubleAnimation positionAnimation =
                new()
                {
                    From =
                        transform.TranslateY,

                    To =
                        targetY,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            durationMs
                        ),

                    EasingFunction =
                        easing
                };

            DoubleAnimation opacityAnimation =
                new()
                {
                    From =
                        button.Opacity,

                    To =
                        targetOpacity,

                    Duration =
                        TimeSpan.FromMilliseconds(
                            durationMs
                        ),

                    EasingFunction =
                        easing
                };

            Storyboard.SetTarget(
                scaleXAnimation,
                transform
            );

            Storyboard.SetTargetProperty(
                scaleXAnimation,
                "ScaleX"
            );

            Storyboard.SetTarget(
                scaleYAnimation,
                transform
            );

            Storyboard.SetTargetProperty(
                scaleYAnimation,
                "ScaleY"
            );

            Storyboard.SetTarget(
                positionAnimation,
                transform
            );

            Storyboard.SetTargetProperty(
                positionAnimation,
                "TranslateY"
            );

            Storyboard.SetTarget(
                opacityAnimation,
                button
            );

            Storyboard.SetTargetProperty(
                opacityAnimation,
                "Opacity"
            );

            Storyboard storyboard =
                new();

            storyboard.Children.Add(
                scaleXAnimation
            );

            storyboard.Children.Add(
                scaleYAnimation
            );

            storyboard.Children.Add(
                positionAnimation
            );

            storyboard.Children.Add(
                opacityAnimation
            );

            storyboard.Completed +=
                (sender, args) =>
                {
                    transform.ScaleX =
                        targetScale;

                    transform.ScaleY =
                        targetScale;

                    transform.TranslateY =
                        targetY;

                    button.Opacity =
                        targetOpacity;
                };

            storyboard.Begin();
        }
    }
}