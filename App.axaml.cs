/*
    AmplitudeSoundboard
    Copyright (C) 2021-2026 dan0v
    https://git.dan0v.com/AmplitudeSoundboard

    This file is part of AmplitudeSoundboard.

    AmplitudeSoundboard is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    AmplitudeSoundboard is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with AmplitudeSoundboard.  If not, see <https://www.gnu.org/licenses/>.
*/

using Amplitude.Helpers;
using Amplitude.ViewModels;
using Amplitude.Views;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Splat;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using static System.Environment;

namespace AmplitudeSoundboard
{
    public class App : Application, INotifyPropertyChanged
    {
#if MacOS
        private SoundboardRecovery? soundboardRecovery;
#endif
        // Exposed for XAML data binding in App.axaml (FluentTheme accent color binding)
        public ThemeManager ThemeManager => Locator.Current.GetService<ThemeManager>()!;

        private static string localApplicationDataPath = Path.Join(GetFolderPath(SpecialFolder.LocalApplicationData, SpecialFolderOption.DoNotVerify), "amplitude-soundboard");
        public static string APP_STORAGE
        {
            get
            {
                if (!Directory.Exists(localApplicationDataPath))
                {
                    Directory.CreateDirectory(localApplicationDataPath);
                }

                return localApplicationDataPath;
            }
        }

        public static string VERSION
        {
            get
            {
                string version = "";
                try
                {
                    var ver = Assembly.GetEntryAssembly()?.GetName().Version;
                    if (ver == null)
                    {
                        return "0.0.0";
                    }
                    version = $"{ver.Major}.{ver.Minor}.{ver.Build}";
                }
                catch (Exception e) { Debug.WriteLine(e); }
                return version;
            }
        }

        public const string VERSION_CHECK_URL = "https://github.com/dan0v/AmplitudeSoundboard/releases/latest/download/version.txt";
        public const string DOWNLOAD_WIN_URL = "https://github.com/dan0v/AmplitudeSoundboard/releases/latest/download/Amplitude_Soundboard_win_x86_64.zip";
        public const string DOWNLOAD_MACOS_URL = "https://github.com/dan0v/AmplitudeSoundboard/releases/latest/download/Amplitude_Soundboard_macOS_x86_64.tar.gz";
        public const string DOWNLOAD_LINUX_URL = "https://github.com/dan0v/AmplitudeSoundboard/releases/latest/download/Amplitude_Soundboard-x86_64.AppImage";
        public const string RELEASES_PAGE = "https://github.com/dan0v/AmplitudeSoundboard/releases/latest/";

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                MigrateLocalAppData();

                desktop.MainWindow = new MainWindow
                {
                    DataContext = new MainWindowViewModel(),
                };

                // Initialize services - resolving SoundClipManager triggers the dependency chain
                // which initializes all required services in the correct order
                _ = Locator.Current.GetService<SoundClipManager>();

                var windowManager = Locator.Current.GetService<WindowManager>()!;
                windowManager.ReadWindowSizesAndPositions();
                windowManager.SetMainWindow((MainWindow)desktop.MainWindow);

                // Trigger UI redraw
                Locator.Current.GetService<ConfigManager>()!.OnPropertyChanged(nameof(ConfigManager.Config));

                // Start the global keyboard hook now that the config is loaded
                Locator.Current.GetService<IKeyboardHook>()!.StartHotkeys();
#if MacOS
                soundboardRecovery = new SoundboardRecovery((MSoundEngine)Locator.Current.GetService<ISoundEngine>()!);
                desktop.Exit += (_, _) => soundboardRecovery.Dispose();
#endif
#if !DEBUG
#if Windows
                Task.Run(CleanupOldFiles);
#endif
                CheckForUpdates();
#endif
            }

            base.OnFrameworkInitializationCompleted();
        }

        private async Task CleanupOldFiles()
        {
            try
            {
                await Task.Delay(5000);
                string? currentFileName = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrEmpty(currentFileName))
                {
                    return;
                }
                string? currentDirectory = Path.GetDirectoryName(currentFileName);
                if (string.IsNullOrEmpty(currentDirectory))
                {
                    return;
                }
                string oldFilePath = Path.Join(currentDirectory, "amplitude_soundboard.OLD.exe");

                if (File.Exists(oldFilePath))
                {
                    File.Delete(oldFilePath);
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine(e);
            }
        }

        private async void CheckForUpdates()
        {
            var configManager = Locator.Current.GetService<ConfigManager>()!;
            if (!configManager.Config.CheckForUpdates)
            {
                return;
            }

            try
            {
                HttpResponseMessage response = await new HttpClient().GetAsync(VERSION_CHECK_URL);
                response.EnsureSuccessStatusCode();
                string newVer = await response.Content.ReadAsStringAsync();
                newVer = newVer.Trim();
                if (!string.IsNullOrEmpty(newVer) && newVer != VERSION.Trim())
                {
                    UpdatePrompt updateDialog = new UpdatePrompt(newVer);
                    updateDialog.Show();
                    updateDialog.Activate();
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine(e);
            }
        }

        private void MigrateLocalAppData()
        {

#if MacOS
            var oldLocalAppData = Path.Join(GetFolderPath(SpecialFolder.UserProfile, SpecialFolderOption.DoNotVerify), ".local/share/amplitude-soundboard");

            if (Directory.Exists(oldLocalAppData) && !Directory.Exists(localApplicationDataPath))
            {
                Directory.Move(oldLocalAppData, localApplicationDataPath);
            }
#endif
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
