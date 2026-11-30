using System;
using System.Collections.Generic;
using System.IO;

namespace GameTracker
{
    internal class RiotScanner
    {
        public List<Game> ScanForGames()
        {
            var games = new List<Game>();

            string[] possibleDirectories =
            {
                @"C:\Riot Games",
                @"C:\Program Files\Riot Games"
            };

            foreach (string directory in possibleDirectories)
            {
                if (!Directory.Exists(directory))
                    continue;

                ScanDirectory(directory, games);
            }

            return games;
        }

        private static void ScanDirectory(
            string directory,
            List<Game> games)
        {
            try
            {
                string[] files = Directory.GetFiles(
                    directory,
                    "*.exe",
                    SearchOption.AllDirectories);

                foreach (string file in files)
                {
                    Game? game = IdentifyGame(file);

                    if (game == null)
                        continue;

                    bool alreadyFound = games.Exists(
                        existing => existing.Name.Equals(
                            game.Name,
                            StringComparison.OrdinalIgnoreCase));

                    if (!alreadyFound)
                        games.Add(game);
                }
            }
            catch
            {
                // Ignore folders we cannot access.
            }
        }

        private static Game? IdentifyGame(string executablePath)
        {
            string fileName = Path.GetFileName(executablePath);

            if (fileName.Equals(
                "valorant-win64-shipping.exe",
                StringComparison.OrdinalIgnoreCase))
            {
                return new Game
                {
                    Name = "VALORANT",
                    Description = "Competitive FPS",
                    Platform = "Riot Games",
                    PlayTimeHours = 0,
                    LastPlayedDate = null,
                    ExecutablePath = executablePath,
                    LaunchTarget = executablePath
                };
            }

            if (fileName.Equals(
                "leagueclient.exe",
                StringComparison.OrdinalIgnoreCase))
            {
                return new Game
                {
                    Name = "League of Legends",
                    Description = "MOBA",
                    Platform = "Riot Games",
                    PlayTimeHours = 0,
                    LastPlayedDate = null,
                    ExecutablePath = executablePath,
                    LaunchTarget = executablePath
                };
            }

            return null;
        }
    }
}
