using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using WinRT.Interop;

namespace GameTracker
{
    public sealed partial class MainWindow : Window
    {
        private const double TickSeconds = 3.0;
        private const int SaveEveryTicks = 20;

        private readonly object gamesLock = new();
        private readonly GameProcessTracker processTracker = new();
        private readonly GameDataManager dataManager = new();
        private readonly System.Timers.Timer gameCheckTimer;

        private List<Game> games = new();
        private List<Game> displayedGames = new();
        private Game? selectedGame;

        private AppWindow? appWindow;
        private IntPtr windowHandle;
        private DateTime lastTickUtc = DateTime.UtcNow;
        private int tickRunning;
        private int saveTicks;
        private bool isScanning;
        private bool isClosed;
        private bool dialogOpen;
        private bool suppressThemeSave;

        public MainWindow()
        {
            try
            {
                InitializeComponent();
            }
            catch (Exception ex)
            {
                CrashLogger.Log("MainWindow InitializeComponent", ex);
                throw;
            }

            Closed += Window_Closed;

            Title = "GameTracker";

            ConfigureWindow();

            gameCheckTimer = new System.Timers.Timer(TickSeconds * 1000)
            {
                AutoReset = true
            };

            gameCheckTimer.Elapsed += GameCheckTimer_Elapsed;
            gameCheckTimer.Start();

            RootGrid.KeyDown += RootGrid_KeyDown;
            RootGrid.Loaded += RootGrid_Loaded;

            suppressThemeSave = true;
            SetThemeSelection(dataManager.LoadThemeIndex());
            suppressThemeSave = false;

            ApplyTheme(GetSelectedThemeIndex(), save: false);

            _ = ScanGamesAsync(showDialog: false);
        }


        // =========================================
        // WINDOW / THEME
        // =========================================

        private void ConfigureWindow()
        {
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);

            windowHandle = WindowNative.GetWindowHandle(this);

            WindowId windowId = Win32Interop.GetWindowIdFromWindow(windowHandle);

            appWindow = AppWindow.GetFromWindowId(windowId);
            appWindow.Title = "GameTracker";

            DisplayArea area = DisplayArea.GetFromWindowId(
                windowId,
                DisplayAreaFallback.Primary);

            RectInt32 workArea = area.WorkArea;

            // AppWindow works in physical pixels, but the UI is laid out in
            // logical ones. Scale the target size so the window stays the same
            // apparent size on high-DPI displays.
            double scale = Math.Max(1.0, GetDpiForWindow(windowHandle) / 96.0);

            double logicalWidth = workArea.Width / scale;
            double logicalHeight = workArea.Height / scale;

            int width = (int)(Math.Min(1360, logicalWidth * 0.94) * scale);
            int height = (int)(Math.Min(880, logicalHeight * 0.94) * scale);

            appWindow.MoveAndResize(new RectInt32(
                workArea.X + (workArea.Width - width) / 2,
                workArea.Y + (workArea.Height - height) / 2,
                width,
                height));
        }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        private void RootGrid_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateTitleBarColors();
        }

        private void UpdateTitleBarColors()
        {
            if (appWindow is null)
                return;

            AppWindowTitleBar titleBar = appWindow.TitleBar;

            bool dark = RootGrid.ActualTheme != ElementTheme.Light;

            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

            titleBar.ButtonForegroundColor = dark
                ? Colors.White
                : Color.FromArgb(255, 24, 24, 27);

            titleBar.ButtonInactiveForegroundColor =
                Color.FromArgb(255, 130, 130, 140);

            titleBar.ButtonHoverBackgroundColor = dark
                ? Color.FromArgb(255, 38, 38, 46)
                : Color.FromArgb(255, 232, 230, 240);

            titleBar.ButtonHoverForegroundColor = dark
                ? Colors.White
                : Color.FromArgb(255, 24, 24, 27);

            titleBar.ButtonPressedBackgroundColor = dark
                ? Color.FromArgb(255, 52, 44, 66)
                : Color.FromArgb(255, 220, 214, 236);

            titleBar.ButtonPressedForegroundColor = dark
                ? Colors.White
                : Color.FromArgb(255, 24, 24, 27);
        }

        private void ThemeRadioButton_Checked(
            object sender,
            RoutedEventArgs e)
        {
            if (suppressThemeSave || RootGrid is null)
                return;

            ApplyTheme(GetSelectedThemeIndex(), save: true);
        }

        private void SetThemeSelection(int themeIndex)
        {
            if (ThemeSystemRadio is null ||
                ThemeDarkRadio is null ||
                ThemeLightRadio is null)
            {
                return;
            }

            ThemeSystemRadio.IsChecked = themeIndex == 0;
            ThemeDarkRadio.IsChecked = themeIndex == 1;
            ThemeLightRadio.IsChecked = themeIndex == 2;
        }

        private int GetSelectedThemeIndex()
        {
            if (ThemeDarkRadio?.IsChecked == true)
                return 1;

            if (ThemeLightRadio?.IsChecked == true)
                return 2;

            return 0;
        }

        private void ApplyTheme(int themeIndex, bool save)
        {
            if (RootGrid is null)
                return;

            RootGrid.RequestedTheme = themeIndex switch
            {
                1 => ElementTheme.Dark,
                2 => ElementTheme.Light,
                _ => ElementTheme.Default
            };

            if (save)
                dataManager.SaveThemeIndex(themeIndex);

            DispatcherQueue.TryEnqueue(UpdateTitleBarColors);
        }


        // =========================================
        // KEYBOARD SHORTCUTS
        // =========================================

        private void RootGrid_KeyDown(
            object sender,
            KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape)
            {
                if (SearchBox is not null &&
                    !string.IsNullOrEmpty(SearchBox.Text))
                {
                    SearchBox.Text = "";
                    e.Handled = true;
                    return;
                }

                if (DetailsView.Visibility == Visibility.Visible)
                {
                    BackButton_Click(BackButton, new RoutedEventArgs());
                    e.Handled = true;
                    return;
                }

                if (SettingsView.Visibility == Visibility.Visible)
                {
                    SettingsBackButton_Click(
                        SettingsBackButton,
                        new RoutedEventArgs());

                    e.Handled = true;
                }

                return;
            }

            if (e.Key == VirtualKey.F)
            {
                CoreVirtualKeyStates controlState =
                    InputKeyboardSource.GetKeyStateForCurrentThread(
                        VirtualKey.Control);

                if ((controlState & CoreVirtualKeyStates.Down) ==
                    CoreVirtualKeyStates.Down)
                {
                    SearchBox.Focus(FocusState.Programmatic);
                    SearchBox.SelectAll();
                    e.Handled = true;
                }
            }
        }


        // =========================================
        // NAVIGATION
        // =========================================

        private void NavLibraryButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            ShowLibrary();
        }

        private void NavSettingsButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            ShowSettings();
        }

        private void ShowLibrary()
        {
            LibraryView.Visibility = Visibility.Visible;
            DetailsView.Visibility = Visibility.Collapsed;
            SettingsView.Visibility = Visibility.Collapsed;

            TitleBarSubtitle.Text = "Library";
            SetActiveNav(library: true);
        }

        private void ShowSettings()
        {
            LibraryView.Visibility = Visibility.Collapsed;
            DetailsView.Visibility = Visibility.Collapsed;
            SettingsView.Visibility = Visibility.Visible;

            TitleBarSubtitle.Text = "Settings";
            SetActiveNav(library: false);
        }

        private void ShowDetails(string gameName)
        {
            LibraryView.Visibility = Visibility.Collapsed;
            SettingsView.Visibility = Visibility.Collapsed;
            DetailsView.Visibility = Visibility.Visible;

            TitleBarSubtitle.Text = gameName;
            SetActiveNav(library: true);
        }

        private void SetActiveNav(bool library)
        {
            if (RootGrid?.Resources is not ResourceDictionary resources)
                return;

            if (resources["NavButtonActiveStyle"] is not Style activeStyle ||
                resources["NavButtonStyle"] is not Style normalStyle)
            {
                return;
            }

            NavLibraryButton.Style = library ? activeStyle : normalStyle;
            NavSettingsButton.Style = library ? normalStyle : activeStyle;
        }


        // =========================================
        // GAME SCANNING
        // =========================================

        private async Task ScanGamesAsync(bool showDialog)
        {
            if (isScanning)
                return;

            isScanning = true;
            SetScanningState(true);

            try
            {
                List<Game> found = await Task.Run(() =>
                {
                    var scanner = new GameScanner();

                    List<Game> scanned =
                        scanner.ScanForGames() ?? new List<Game>();

                    dataManager.LoadGames(scanned);

                    var artworkManager = new GameArtworkManager();

                    foreach (Game game in scanned)
                    {
                        try
                        {
                            game.ArtworkPath =
                                artworkManager.GetArtworkPath(game);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(
                                $"Artwork error for {game.Name}: {ex.Message}");
                        }
                    }

                    return scanned;
                });

                if (isClosed)
                    return;

                lock (gamesLock)
                    games = found;

                if (selectedGame != null)
                {
                    Game? refreshed = found.FirstOrDefault(game =>
                        game.Name.Equals(
                            selectedGame.Name,
                            StringComparison.OrdinalIgnoreCase));

                    if (refreshed != null)
                    {
                        selectedGame = refreshed;
                        PopulateDetails(refreshed);
                    }
                    else
                    {
                        ShowLibrary();
                    }
                }

                ApplySearchAndSort();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Game scanning failed: {ex.Message}");

                lock (gamesLock)
                    games = new List<Game>();

                ApplySearchAndSort();
            }
            finally
            {
                isScanning = false;
                SetScanningState(false);
            }

            if (showDialog)
            {
                Game[] snapshot = GetGamesSnapshot();

                await ShowMessageAsync(
                    "Scan complete",
                    $"GameTracker found {snapshot.Length} " +
                    $"{(snapshot.Length == 1 ? "game" : "games")}.");
            }
        }

        private void SetScanningState(bool scanning)
        {
            if (ScanningView is null)
                return;

            ScanProgressRing.IsActive = scanning;
            ScanningView.Visibility = scanning
                ? Visibility.Visible
                : Visibility.Collapsed;

            if (scanning)
            {
                GameList.Visibility = Visibility.Collapsed;
                NoGamesView.Visibility = Visibility.Collapsed;
            }

            RescanButton.IsEnabled = !scanning;
            RescanGamesButton.IsEnabled = !scanning;
        }

        private Game[] GetGamesSnapshot()
        {
            lock (gamesLock)
                return games.ToArray();
        }


        // =========================================
        // SEARCH / SORT
        // =========================================

        private void SearchBox_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            ApplySearchAndSort();
        }

        private void SortComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            ApplySearchAndSort();
        }

        private void ApplySearchAndSort()
        {
            if (SearchBox is null ||
                SortComboBox is null ||
                GameList is null ||
                NoGamesView is null ||
                GameCountText is null)
            {
                return;
            }

            Game[] source = GetGamesSnapshot();

            string searchText = SearchBox.Text?.Trim() ?? "";

            IEnumerable<Game> results = source;

            bool searching = !string.IsNullOrWhiteSpace(searchText);

            if (searching)
            {
                results = results.Where(game =>
                    !string.IsNullOrWhiteSpace(game.Name) &&
                    game.Name.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase));
            }

            int sortIndex = SortComboBox.SelectedIndex;

            results = sortIndex switch
            {
                1 => results.OrderByDescending(
                    game => game.Name,
                    StringComparer.CurrentCultureIgnoreCase),

                2 => results.OrderByDescending(
                    game => game.PlayTimeHours),

                3 => results.OrderByDescending(
                    game => game.LastPlayedDate ?? DateTime.MinValue),

                4 => results
                    .OrderByDescending(game => game.IsRunning)
                    .ThenBy(
                        game => game.Name,
                        StringComparer.CurrentCultureIgnoreCase),

                _ => results.OrderBy(
                    game => game.Name,
                    StringComparer.CurrentCultureIgnoreCase)
            };

            List<Game> newList = results.ToList();

            // Only rebind when the visible order actually changed. This keeps
            // the grid from being rebuilt every few seconds while a game runs.
            if (!newList.SequenceEqual(displayedGames))
            {
                displayedGames = newList;
                GameList.ItemsSource = displayedGames;
            }

            bool hasGames = newList.Count > 0;

            GameList.Visibility = hasGames
                ? Visibility.Visible
                : Visibility.Collapsed;

            NoGamesView.Visibility = hasGames
                ? Visibility.Collapsed
                : Visibility.Visible;

            if (searching)
            {
                GameCountText.Text =
                    $"{newList.Count} of {source.Length} " +
                    $"{(source.Length == 1 ? "game" : "games")}";
            }
            else
            {
                GameCountText.Text =
                    $"{source.Length} " +
                    $"{(source.Length == 1 ? "game" : "games")} in your library";
            }

            if (searching && source.Length > 0)
            {
                NoGamesTitle.Text = "No matching games";
                NoGamesDescription.Text =
                    $"Nothing matched \"{searchText}\".";
            }
            else
            {
                NoGamesTitle.Text = "No games found";
                NoGamesDescription.Text =
                    "Install a game and GameTracker will detect it.";
            }

            RefreshStats(source);
        }


        // =========================================
        // STATS
        // =========================================

        private void RefreshStats(Game[] source)
        {
            if (GamesStatText is null)
                return;

            double totalHours = source.Sum(game => game.PlayTimeHours);
            int running = source.Count(game => game.IsRunning);

            GamesStatText.Text = source.Length.ToString();
            PlaytimeStatText.Text = FormatHours(totalHours);
            RunningStatText.Text = running.ToString();

            SidebarPlaytimeText.Text = FormatHours(totalHours);
            SidebarRunningText.Text = running switch
            {
                0 => "Nothing running",
                1 => "1 game running",
                _ => $"{running} games running"
            };
        }

        private static string FormatHours(double hours)
        {
            if (hours <= 0)
                return "0m";

            TimeSpan time = TimeSpan.FromHours(hours);

            if (time.TotalHours >= 1)
                return $"{(int)time.TotalHours}h {time.Minutes}m";

            if (time.TotalMinutes >= 1)
                return $"{time.Minutes}m";

            return "<1m";
        }


        // =========================================
        // GAME DETAILS
        // =========================================

        private void GameButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not FrameworkElement element ||
                element.DataContext is not Game game)
            {
                return;
            }

            selectedGame = game;

            PopulateDetails(game);
            ShowDetails(game.Name);
        }

        private void PopulateDetails(Game game)
        {
            DetailsTitle.Text = game.Name;

            DetailsDescription.Text =
                string.IsNullOrWhiteSpace(game.Description)
                    ? "No description available."
                    : game.Description;

            DetailsPlatform.Text =
                string.IsNullOrWhiteSpace(game.Platform)
                    ? "Unknown"
                    : game.Platform;

            DetailsPathText.Text =
                string.IsNullOrWhiteSpace(game.ExecutablePath)
                    ? "—"
                    : game.ExecutablePath;

            DetailsPlayTime.Text = game.FormattedPlayTime;
            DetailsLastPlayed.Text = game.LastPlayed;

            DetailsArtwork.Source = LoadArtwork(game.ArtworkPath);

            UpdateLaunchButton();
        }

        private static BitmapImage? LoadArtwork(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            try
            {
                return new BitmapImage(new Uri(path));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Could not load artwork: {ex.Message}");
                return null;
            }
        }

        private void BackButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            selectedGame = null;
            ShowLibrary();
        }

        private void SettingsBackButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            ShowLibrary();
        }

        private void UpdateDetailsLive()
        {
            if (selectedGame is null || DetailsPlayTime is null)
                return;

            DetailsPlayTime.Text = selectedGame.FormattedPlayTime;
            DetailsLastPlayed.Text = selectedGame.LastPlayed;

            UpdateLaunchButton();
        }

        private void UpdateLaunchButton()
        {
            if (LaunchGameButton is null)
                return;

            if (selectedGame == null)
            {
                LaunchGameButton.IsEnabled = false;
                LaunchGameButton.Content = "▶  Launch Game";
                DetailsRunningStatus.Visibility = Visibility.Collapsed;
                return;
            }

            string target = GetLaunchTarget(selectedGame);

            bool canLaunch = !string.IsNullOrWhiteSpace(target);
            bool running = selectedGame.IsRunning;

            LaunchGameButton.IsEnabled = canLaunch && !running;
            LaunchGameButton.Content = running
                ? "▶  Running"
                : "▶  Launch Game";

            DetailsRunningStatus.Visibility = running
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private static string GetLaunchTarget(Game game)
        {
            if (!string.IsNullOrWhiteSpace(game.LaunchTarget))
                return game.LaunchTarget;

            return game.ExecutablePath;
        }


        // =========================================
        // PROCESS TRACKING
        // =========================================

        private void GameCheckTimer_Elapsed(
            object? sender,
            System.Timers.ElapsedEventArgs e)
        {
            if (Interlocked.Exchange(ref tickRunning, 1) == 1)
                return;

            try
            {
                DateTime now = DateTime.UtcNow;

                // Credit the real elapsed time so slow ticks stay accurate,
                // but never credit more than a minute. That keeps a sleeping
                // or suspended machine from inflating playtime.
                double maxHours = 60.0 / 3600.0;

                double elapsedHours = Math.Clamp(
                    (now - lastTickUtc).TotalHours,
                    0,
                    maxHours);

                lastTickUtc = now;

                Game[] snapshot = GetGamesSnapshot();

                if (snapshot.Length == 0)
                    return;

                List<GameProcessTracker.ProcessSnapshot> processes =
                    GameProcessTracker.CaptureProcesses();

                var states = new List<(Game Game, bool Running)>(
                    snapshot.Length);

                foreach (Game game in snapshot)
                {
                    states.Add((
                        game,
                        processTracker.IsGameRunning(game, processes)));
                }

                DispatcherQueue.TryEnqueue(
                    () => ApplyProcessStates(states, elapsedHours));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Process check failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref tickRunning, 0);
            }
        }

        private void ApplyProcessStates(
            List<(Game Game, bool Running)> states,
            double elapsedHours)
        {
            if (isClosed)
                return;

            bool runningChanged = false;
            bool anyRunning = false;

            foreach ((Game game, bool running) in states)
            {
                bool wasRunning = game.IsRunning;

                if (wasRunning != running)
                {
                    runningChanged = true;

                    if (!running)
                        game.LastPlayedDate = DateTime.Now;
                }

                game.IsRunning = running;

                if (running)
                {
                    anyRunning = true;

                    // Only credit time that elapsed while the game was
                    // already known to be running.
                    if (wasRunning)
                        game.PlayTimeHours += elapsedHours;
                }
            }

            if (runningChanged || SortDependsOnRuntime())
            {
                ApplySearchAndSort();
            }
            else
            {
                RefreshStats(GetGamesSnapshot());
            }

            if (selectedGame != null)
                UpdateDetailsLive();

            if (anyRunning)
            {
                saveTicks++;

                if (saveTicks >= SaveEveryTicks)
                {
                    saveTicks = 0;
                    SaveGamesSafe();
                }
            }
        }

        private bool SortDependsOnRuntime()
        {
            int sortIndex = SortComboBox?.SelectedIndex ?? 0;

            return sortIndex >= 2;
        }


        // =========================================
        // LAUNCH
        // =========================================

        private async void LaunchGameButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (selectedGame == null)
                return;

            string target = GetLaunchTarget(selectedGame);

            if (string.IsNullOrWhiteSpace(target))
            {
                await ShowMessageAsync(
                    "Cannot launch game",
                    "GameTracker could not find the game's executable.");

                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = target,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Could not launch game: {ex.Message}");

                await ShowMessageAsync(
                    "Launch failed",
                    "GameTracker couldn't launch this game.");
            }
        }


        // =========================================
        // DATA
        // =========================================

        private void SaveGamesSafe()
        {
            try
            {
                dataManager.SaveGames(GetGamesSnapshot());
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Could not save game data: {ex.Message}");
            }
        }

        private async void SaveDataButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            SaveGamesSafe();

            await ShowMessageAsync(
                "Data saved",
                "Your GameTracker data has been saved successfully.");
        }

        private async void RescanGamesButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            await ScanGamesAsync(showDialog: true);
        }

        private async void ExportDataButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                var picker = new FileSavePicker();

                InitializeWithWindow.Initialize(picker, windowHandle);

                picker.SuggestedStartLocation =
                    PickerLocationId.DocumentsLibrary;

                picker.SuggestedFileName = "gametracker-export";

                picker.FileTypeChoices.Add(
                    "JSON file",
                    new List<string> { ".json" });

                StorageFile? file = await picker.PickSaveFileAsync();

                if (file == null)
                    return;

                string json =
                    dataManager.SerializeGames(GetGamesSnapshot());

                await FileIO.WriteTextAsync(file, json);

                await ShowMessageAsync(
                    "Export complete",
                    $"Your library was exported to {file.Name}.");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Export failed: {ex.Message}");

                await ShowMessageAsync(
                    "Export failed",
                    "GameTracker could not export your data.");
            }
        }

        private async void ResetDataButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            bool confirmed = await ConfirmAsync(
                "Reset game data?",
                "This will reset playtime and last-played information for " +
                "all games. Your games will NOT be removed.",
                "Reset");

            if (!confirmed)
                return;

            foreach (Game game in GetGamesSnapshot())
            {
                game.PlayTimeHours = 0;
                game.LastPlayedDate = null;
                game.IsRunning = false;
            }

            SaveGamesSafe();
            ApplySearchAndSort();

            if (selectedGame != null)
                UpdateDetailsLive();

            await ShowMessageAsync(
                "Data reset",
                "Playtime and last-played data have been reset.");
        }


        // =========================================
        // DIALOG HELPERS
        // =========================================

        private async Task ShowMessageAsync(
            string title,
            string message)
        {
            if (dialogOpen || RootGrid.XamlRoot is null)
                return;

            dialogOpen = true;

            try
            {
                var dialog = new ContentDialog
                {
                    Title = title,
                    Content = message,
                    CloseButtonText = "OK",
                    RequestedTheme = RootGrid.ActualTheme,
                    XamlRoot = RootGrid.XamlRoot
                };

                await dialog.ShowAsync();
            }
            finally
            {
                dialogOpen = false;
            }
        }

        private async Task<bool> ConfirmAsync(
            string title,
            string message,
            string primaryButtonText)
        {
            if (dialogOpen || RootGrid.XamlRoot is null)
                return false;

            dialogOpen = true;

            try
            {
                var dialog = new ContentDialog
                {
                    Title = title,
                    Content = message,
                    PrimaryButtonText = primaryButtonText,
                    CloseButtonText = "Cancel",
                    DefaultButton = ContentDialogButton.Close,
                    RequestedTheme = RootGrid.ActualTheme,
                    XamlRoot = RootGrid.XamlRoot
                };

                return await dialog.ShowAsync() ==
                    ContentDialogResult.Primary;
            }
            finally
            {
                dialogOpen = false;
            }
        }


        // =========================================
        // CLEANUP
        // =========================================

        private void Window_Closed(
            object sender,
            WindowEventArgs args)
        {
            isClosed = true;

            try
            {
                gameCheckTimer.Stop();
                gameCheckTimer.Dispose();

                SaveGamesSafe();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Cleanup error: {ex.Message}");
            }
        }
    }
}
