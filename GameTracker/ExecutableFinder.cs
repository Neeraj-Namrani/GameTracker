using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GameTracker
{
    /// <summary>
    /// Finds the most likely main executable for a game installation folder.
    /// Used for artwork extraction and for the Launch button.
    /// </summary>
    internal static class ExecutableFinder
    {
        private static readonly string[] ExcludedNameParts =
        {
            "unins", "uninstall", "crash", "report", "setup", "install",
            "vc_redist", "dxsetup", "dxwebsetup", "easyanticheat", "eac",
            "battleye", "prereq", "updater", "cleanup", "repair", "helper"
        };

        public static string? FindMainExecutable(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                return null;

            List<FileInfo> executables = CollectExecutables(folder);

            if (executables.Count == 0)
                return null;

            List<FileInfo> preferred = executables
                .Where(file => !IsExcluded(file.Name))
                .OrderByDescending(file => file.Length)
                .ToList();

            if (preferred.Count > 0)
                return preferred[0].FullName;

            return executables
                .OrderByDescending(file => file.Length)
                .First()
                .FullName;
        }

        private static List<FileInfo> CollectExecutables(string folder)
        {
            var executables = new List<FileInfo>();

            AddFromDirectory(folder, executables);

            try
            {
                foreach (string subfolder in Directory.GetDirectories(folder))
                {
                    AddFromDirectory(subfolder, executables);
                }
            }
            catch
            {
                // Ignore folders we cannot read.
            }

            return executables;
        }

        private static void AddFromDirectory(
            string folder,
            List<FileInfo> executables)
        {
            try
            {
                foreach (string file in Directory.GetFiles(
                    folder,
                    "*.exe",
                    SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        executables.Add(new FileInfo(file));
                    }
                    catch
                    {
                        // Ignore files we cannot inspect.
                    }
                }
            }
            catch
            {
                // Ignore folders we cannot read.
            }
        }

        private static bool IsExcluded(string fileName)
        {
            return ExcludedNameParts.Any(part =>
                fileName.Contains(part, StringComparison.OrdinalIgnoreCase));
        }
    }
}
