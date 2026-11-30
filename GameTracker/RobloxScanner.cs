using System;
using System.Collections.Generic;
using System.IO;

namespace GameTracker
{
    internal class RobloxScanner
    {
        public List<Game> ScanForGames()
        {
            var games = new List<Game>();

            string robloxPath = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "Roblox",
                "Versions");

            if (!Directory.Exists(robloxPath))
                return games;

            try
            {
                string[] versions = Directory.GetDirectories(robloxPath);

                foreach (string version in versions)
                {
                    string executable = Path.Combine(
                        version,
                        "RobloxPlayerBeta.exe");

                    if (!File.Exists(executable))
                        continue;

                    games.Add(new Game
                    {
                        Name = "Roblox",
                        Description = "Online game platform",
                        Platform = "Roblox",
                        PlayTimeHours = 0,
                        LastPlayedDate = null,
                        ExecutablePath = executable,
                        LaunchTarget = executable
                    });

                    break;
                }
            }
            catch
            {
                // Ignore folders we cannot access.
            }

            return games;
        }
    }
}
