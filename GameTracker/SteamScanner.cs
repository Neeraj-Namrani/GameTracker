using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GameTracker
{
    internal class SteamScanner
    {
        public List<Game> ScanForGames()
        {
            var games = new List<Game>();

            foreach (string steamRoot in GetSteamRoots())
            {
                List<string> libraries = new() { steamRoot };

                string libraryFile = Path.Combine(
                    steamRoot,
                    "steamapps",
                    "libraryfolders.vdf");

                if (File.Exists(libraryFile))
                {
                    foreach (string library in FindLibraryPaths(libraryFile))
                    {
                        if (!libraries.Contains(library, StringComparer.OrdinalIgnoreCase))
                            libraries.Add(library);
                    }
                }

                foreach (string library in libraries)
                {
                    ScanLibrary(library, games);
                }
            }

            return games;
        }

        // =========================================================
        // STEAM LOCATIONS
        // =========================================================

        private static List<string> GetSteamRoots()
        {
            var roots = new List<string>();

            void Add(string? path)
            {
                if (string.IsNullOrWhiteSpace(path))
                    return;

                try
                {
                    path = Path.GetFullPath(path);
                }
                catch
                {
                    return;
                }

                if (Directory.Exists(path) &&
                    !roots.Contains(path, StringComparer.OrdinalIgnoreCase))
                {
                    roots.Add(path);
                }
            }

            Add(ReadRegistryString(
                @"HKEY_CURRENT_USER\Software\Valve\Steam",
                "SteamPath"));

            Add(ReadRegistryString(
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",
                "InstallPath"));

            Add(ReadRegistryString(
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam",
                "InstallPath"));

            Add(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Steam"));

            Add(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Steam"));

            return roots;
        }

        private static string? ReadRegistryString(string key, string valueName)
        {
            try
            {
                return Registry.GetValue(key, valueName, null) as string;
            }
            catch
            {
                return null;
            }
        }

        // =========================================================
        // LIBRARIES
        // =========================================================

        private static List<string> FindLibraryPaths(string libraryFile)
        {
            var paths = new List<string>();

            try
            {
                foreach (string line in File.ReadAllLines(libraryFile))
                {
                    string trimmed = line.Trim();

                    string? path = ReadQuotedValue(trimmed, "path");

                    // Older Steam clients used "1" "D:\SteamLibrary".
                    if (path == null)
                    {
                        string[] parts = trimmed.Split('"');

                        if (parts.Length >= 4 &&
                            parts[1].Length > 0 &&
                            parts[1].All(char.IsDigit) &&
                            parts[3].Length > 2 &&
                            (parts[3].Contains(":\\") || parts[3].StartsWith("\\\\")))
                        {
                            path = parts[3];
                        }
                    }

                    if (string.IsNullOrWhiteSpace(path))
                        continue;

                    path = path.Replace("\\\\", "\\");

                    if (Directory.Exists(path) &&
                        !paths.Contains(path, StringComparer.OrdinalIgnoreCase))
                    {
                        paths.Add(path);
                    }
                }
            }
            catch
            {
                // Ignore Steam files we cannot read.
            }

            return paths;
        }

        private static void ScanLibrary(string libraryPath, List<Game> games)
        {
            string steamAppsPath = Path.Combine(libraryPath, "steamapps");

            if (!Directory.Exists(steamAppsPath))
                return;

            string[] manifests;

            try
            {
                manifests = Directory.GetFiles(
                    steamAppsPath,
                    "appmanifest_*.acf");
            }
            catch
            {
                return;
            }

            foreach (string manifest in manifests)
            {
                Game? game = ReadGameManifest(manifest, steamAppsPath);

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

        // =========================================================
        // MANIFESTS
        // =========================================================

        private static Game? ReadGameManifest(
            string manifestPath,
            string steamAppsPath)
        {
            try
            {
                string name = "";
                string installDirectory = "";
                string appId = "";
                string stateFlags = "";

                foreach (string line in File.ReadAllLines(manifestPath))
                {
                    string trimmed = line.Trim();

                    name = ReadQuotedValue(trimmed, "name") ?? name;
                    installDirectory =
                        ReadQuotedValue(trimmed, "installdir") ?? installDirectory;
                    appId = ReadQuotedValue(trimmed, "appid") ?? appId;
                    stateFlags =
                        ReadQuotedValue(trimmed, "StateFlags") ?? stateFlags;
                }

                if (string.IsNullOrWhiteSpace(name) ||
                    string.IsNullOrWhiteSpace(installDirectory))
                {
                    return null;
                }

                // 4 means fully installed. Skip partially installed games.
                if (!string.IsNullOrWhiteSpace(stateFlags) &&
                    stateFlags != "4")
                {
                    return null;
                }

                if (name.Equals(
                    "Steamworks Common Redistributables",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                string gameFolder = Path.Combine(
                    steamAppsPath,
                    "common",
                    installDirectory);

                if (!Directory.Exists(gameFolder))
                    return null;

                return new Game
                {
                    Name = name,
                    Description = "Installed via Steam",
                    Platform = "Steam",
                    PlayTimeHours = 0,
                    LastPlayedDate = null,
                    ExecutablePath = gameFolder,
                    LaunchTarget = string.IsNullOrWhiteSpace(appId)
                        ? ""
                        : $"steam://rungameid/{appId}"
                };
            }
            catch
            {
                return null;
            }
        }

        private static string? ReadQuotedValue(string line, string key)
        {
            string prefix = "\"" + key + "\"";

            if (!line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return null;

            string[] parts = line.Split('"');

            return parts.Length >= 4 ? parts[3] : null;
        }
    }
}
