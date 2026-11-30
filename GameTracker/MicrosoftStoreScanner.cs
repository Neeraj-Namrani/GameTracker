using System;
using System.Collections.Generic;
using System.IO;

namespace GameTracker
{
    internal class MicrosoftStoreScanner
    {
        public List<Game> ScanForGames()
        {
            var games = new List<Game>();

            ScanXboxGames(games);
            ScanWindowsApps(games);

            return games;
        }

        // =========================================================
        // XBOX APP INSTALLS
        // =========================================================

        private static void ScanXboxGames(List<Game> games)
        {
            const string root = @"C:\XboxGames";

            if (!Directory.Exists(root))
                return;

            try
            {
                foreach (string gameFolder in Directory.GetDirectories(root))
                {
                    string contentFolder = Path.Combine(gameFolder, "Content");

                    if (!Directory.Exists(contentFolder))
                        continue;

                    string name = Path.GetFileName(gameFolder);

                    if (string.IsNullOrWhiteSpace(name))
                        continue;

                    bool alreadyFound = games.Exists(
                        existing => existing.Name.Equals(
                            name,
                            StringComparison.OrdinalIgnoreCase));

                    if (alreadyFound)
                        continue;

                    string launchTarget =
                        ExecutableFinder.FindMainExecutable(contentFolder) ?? "";

                    games.Add(new Game
                    {
                        Name = name,
                        Description = "Installed via Xbox",
                        Platform = "Xbox",
                        PlayTimeHours = 0,
                        LastPlayedDate = null,
                        ExecutablePath = contentFolder,
                        LaunchTarget = launchTarget
                    });
                }
            }
            catch
            {
                // Ignore folders we cannot access.
            }
        }

        // =========================================================
        // MICROSOFT STORE APPS
        // =========================================================

        private static void ScanWindowsApps(List<Game> games)
        {
            const string root = @"C:\Program Files\WindowsApps";

            if (!Directory.Exists(root))
                return;

            try
            {
                foreach (string directory in Directory.GetDirectories(root))
                {
                    try
                    {
                        string folderName = Path.GetFileName(directory);

                        if (!folderName.Contains(
                            "Minecraft",
                            StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        bool alreadyFound = games.Exists(
                            existing => existing.Name.Equals(
                                "Minecraft",
                                StringComparison.OrdinalIgnoreCase));

                        if (alreadyFound)
                            continue;

                        games.Add(new Game
                        {
                            Name = "Minecraft",
                            Description = "Sandbox",
                            Platform = "Microsoft Store",
                            PlayTimeHours = 0,
                            LastPlayedDate = null,
                            ExecutablePath = directory,
                            LaunchTarget = ""
                        });
                    }
                    catch
                    {
                        // Ignore individual packages we cannot read.
                    }
                }
            }
            catch
            {
                // WindowsApps is protected by Windows. Ignore it when the
                // process is not allowed to enumerate it.
            }
        }
    }
}
