using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace GameTracker
{
    internal class EpicScanner
    {
        public List<Game> ScanForGames()
        {
            var games = new List<Game>();

            string manifestsPath = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.CommonApplicationData),
                "Epic",
                "EpicGamesLauncher",
                "Data",
                "Manifests");

            if (!Directory.Exists(manifestsPath))
                return games;

            string[] manifests;

            try
            {
                manifests = Directory.GetFiles(
                    manifestsPath,
                    "*.item",
                    SearchOption.TopDirectoryOnly);
            }
            catch
            {
                return games;
            }

            foreach (string manifest in manifests)
            {
                Game? game = ReadManifest(manifest);

                if (game != null)
                    games.Add(game);
            }

            return games;
        }

        private static Game? ReadManifest(string manifestPath)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(
                    File.ReadAllText(manifestPath));

                JsonElement root = document.RootElement;

                string displayName = GetString(root, "DisplayName");
                string installLocation = GetString(root, "InstallLocation");
                string launchExecutable = GetString(root, "LaunchExecutable");

                if (string.IsNullOrWhiteSpace(displayName) ||
                    string.IsNullOrWhiteSpace(installLocation))
                {
                    return null;
                }

                if (displayName.Contains(
                    "Unreal Engine",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                if (!Directory.Exists(installLocation))
                    return null;

                string launchTarget = "";

                if (!string.IsNullOrWhiteSpace(launchExecutable))
                {
                    string executablePath = Path.Combine(
                        installLocation,
                        launchExecutable.Replace('/', '\\'));

                    if (File.Exists(executablePath))
                        launchTarget = executablePath;
                }

                return new Game
                {
                    Name = displayName,
                    Description = "Installed via Epic Games",
                    Platform = "Epic Games",
                    PlayTimeHours = 0,
                    LastPlayedDate = null,
                    ExecutablePath = installLocation,
                    LaunchTarget = launchTarget
                };
            }
            catch
            {
                return null;
            }
        }

        private static string GetString(JsonElement element, string propertyName)
        {
            if (element.TryGetProperty(propertyName, out JsonElement property) &&
                property.ValueKind == JsonValueKind.String)
            {
                return property.GetString() ?? "";
            }

            return "";
        }
    }
}
