using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace GameTracker
{
    internal class GameDataManager
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private readonly string folderPath;
        private readonly string saveFilePath;
        private readonly string settingsFilePath;
        private readonly object syncRoot = new();

        public GameDataManager()
        {
            folderPath = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "GameTracker");

            Directory.CreateDirectory(folderPath);

            saveFilePath = Path.Combine(folderPath, "gamedata.json");
            settingsFilePath = Path.Combine(folderPath, "settings.json");
        }

        // =========================================================
        // GAME DATA
        // =========================================================

        public void SaveGames(IReadOnlyList<Game> games)
        {
            try
            {
                var saved = games
                    .Select(game => new SavedGame
                    {
                        Name = game.Name,
                        Description = game.Description,
                        Platform = game.Platform,
                        PlayTimeHours = game.PlayTimeHours,
                        LastPlayedDate = game.LastPlayedDate,
                        ExecutablePath = game.ExecutablePath,
                        LaunchTarget = game.LaunchTarget
                    })
                    .ToList();

                WriteJson(saveFilePath, JsonSerializer.Serialize(saved, JsonOptions));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Could not save game data: {ex.Message}");
            }
        }

        public void LoadGames(List<Game> detectedGames)
        {
            try
            {
                if (!File.Exists(saveFilePath))
                    return;

                string json = File.ReadAllText(saveFilePath);

                List<SavedGame>? savedGames =
                    JsonSerializer.Deserialize<List<SavedGame>>(json, JsonOptions);

                if (savedGames == null)
                    return;

                var lookup = new Dictionary<string, SavedGame>(
                    StringComparer.OrdinalIgnoreCase);

                foreach (SavedGame savedGame in savedGames)
                {
                    if (!string.IsNullOrWhiteSpace(savedGame.Name))
                        lookup[savedGame.Name] = savedGame;
                }

                foreach (Game detectedGame in detectedGames)
                {
                    if (!lookup.TryGetValue(detectedGame.Name, out SavedGame? savedGame))
                        continue;

                    detectedGame.PlayTimeHours = savedGame.PlayTimeHours;
                    detectedGame.LastPlayedDate =
                        ResolveLastPlayed(savedGame);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Could not load game data: {ex.Message}");
            }
        }

        /// <summary>
        /// Serializes the library for the export feature.
        /// </summary>
        public string SerializeGames(IReadOnlyList<Game> games)
        {
            var saved = games
                .Select(game => new SavedGame
                {
                    Name = game.Name,
                    Description = game.Description,
                    Platform = game.Platform,
                    PlayTimeHours = game.PlayTimeHours,
                    LastPlayedDate = game.LastPlayedDate,
                    ExecutablePath = game.ExecutablePath,
                    LaunchTarget = game.LaunchTarget
                })
                .ToList();

            return JsonSerializer.Serialize(saved, JsonOptions);
        }

        // =========================================================
        // SETTINGS
        // =========================================================

        public int LoadThemeIndex()
        {
            try
            {
                if (!File.Exists(settingsFilePath))
                    return 0;

                string json = File.ReadAllText(settingsFilePath);

                AppSettings? settings =
                    JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);

                return Math.Clamp(settings?.ThemeIndex ?? 0, 0, 2);
            }
            catch
            {
                return 0;
            }
        }

        public void SaveThemeIndex(int themeIndex)
        {
            try
            {
                var settings = new AppSettings
                {
                    ThemeIndex = Math.Clamp(themeIndex, 0, 2)
                };

                WriteJson(
                    settingsFilePath,
                    JsonSerializer.Serialize(settings, JsonOptions));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Could not save settings: {ex.Message}");
            }
        }

        // =========================================================
        // HELPERS
        // =========================================================

        private static DateTime? ResolveLastPlayed(SavedGame savedGame)
        {
            if (savedGame.LastPlayedDate is DateTime date)
                return date;

            if (string.IsNullOrWhiteSpace(savedGame.LastPlayed) ||
                savedGame.LastPlayed == "Never")
            {
                return null;
            }

            if (DateTime.TryParse(
                savedGame.LastPlayed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime parsed))
            {
                return parsed;
            }

            if (DateTime.TryParse(
                savedGame.LastPlayed,
                CultureInfo.CurrentCulture,
                DateTimeStyles.None,
                out parsed))
            {
                return parsed;
            }

            return null;
        }

        private void WriteJson(string path, string json)
        {
            lock (syncRoot)
            {
                string temporaryPath = path + ".tmp";

                File.WriteAllText(temporaryPath, json);
                File.Move(temporaryPath, path, overwrite: true);
            }
        }

        // =========================================================
        // STORAGE MODELS
        // =========================================================

        private sealed class SavedGame
        {
            public string Name { get; set; } = "";
            public string Description { get; set; } = "";
            public string Platform { get; set; } = "";
            public double PlayTimeHours { get; set; }
            public DateTime? LastPlayedDate { get; set; }
            public string LastPlayed { get; set; } = "";
            public string ExecutablePath { get; set; } = "";
            public string LaunchTarget { get; set; } = "";
        }

        private sealed class AppSettings
        {
            public int ThemeIndex { get; set; }
        }
    }
}
