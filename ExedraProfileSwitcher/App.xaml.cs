using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.UI.Xaml;

namespace ExedraProfileSwitcher
{
    public partial class App : Application
    {
        private const string MutexName =
            @"Local\ExedraProfileSwitcher.SingleInstance";

        private Mutex? singleInstanceMutex;

        private Window? m_window;

        public App()
        {
            InitializeComponent();
        }

        protected override void OnLaunched(
            LaunchActivatedEventArgs args)
        {
            singleInstanceMutex =
                new Mutex(
                    initiallyOwned: true,
                    name: MutexName,
                    createdNew: out bool createdNew
                );

            if (!createdNew)
            {
                ShowAlreadyRunningMessage();

                Environment.Exit(0);
                return;
            }

            m_window =
                new MainWindow();

            m_window.Activate();
        }

        private static void ShowAlreadyRunningMessage()
        {
            MessageBoxW(
                IntPtr.Zero,
                "Exedra Profile Switcher is already running.",
                "Exedra Profile Switcher",
                0x00000040
            );
        }

        [DllImport(
            "user32.dll",
            CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(
            IntPtr hWnd,
            string text,
            string caption,
            uint type);
    }
}