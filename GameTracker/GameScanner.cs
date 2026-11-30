using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace GameTracker
{
    internal class GameScanner
    {
        public List<Game> ScanForGames()
        {
            List<Game> allGames = new();

            // Each store is scanned independently so one failure does not
            // stop the rest of the library from loading.
            AddGames(allGames, SafeScan(() => new SteamScanner().ScanForGames()));
            AddGames(allGames, SafeScan(() => new EpicScanner().ScanForGames()));
            AddGames(allGames, SafeScan(() => new MicrosoftStoreScanner().ScanForGames()));
            AddGames(allGames, SafeScan(() => new RiotScanner().ScanForGames()));
            AddGames(allGames, SafeScan(() => new RobloxScanner().ScanForGames()));

            return allGames;
        }

        private static List<Game> SafeScan(Func<List<Game>> scan)
        {
            try
            {
                return scan() ?? new List<Game>();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Game scan failed: {ex.Message}");
                return new List<Game>();
            }
        }

        private static void AddGames(
            List<Game> allGames,
            List<Game> newGames)
        {
            foreach (Game game in newGames)
            {
                if (string.IsNullOrWhiteSpace(game.Name))
                    continue;

                if (string.IsNullOrWhiteSpace(game.Platform))
                    game.Platform = "Unknown";

                bool alreadyFound = allGames.Exists(
                    existing =>
                        existing.Name.Equals(
                            game.Name,
                            StringComparison.OrdinalIgnoreCase));

                if (!alreadyFound)
                {
                    allGames.Add(game);
                }
            }
        }
    }
}
