using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GameTracker
{
    internal class GameProcessTracker
    {
        private const uint ProcessQueryLimitedInformation = 0x1000;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(
            uint desiredAccess,
            bool inheritHandle,
            int processId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(
            IntPtr processHandle,
            int flags,
            StringBuilder executableName,
            ref int size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        /// <summary>
        /// A lightweight snapshot of one running process. Capturing this once
        /// per tick is much faster than enumerating every process once per game.
        /// </summary>
        internal readonly record struct ProcessSnapshot(
            string Name,
            string? FullPath,
            string? Directory);

        public static List<ProcessSnapshot> CaptureProcesses()
        {
            var processes = new List<ProcessSnapshot>(256);

            foreach (Process process in Process.GetProcesses())
            {
                try
                {
                    string name = process.ProcessName + ".exe";

                    string? fullPath = TryGetProcessPath(process.Id);

                    string? directory = null;

                    if (!string.IsNullOrWhiteSpace(fullPath))
                    {
                        directory = Path.GetDirectoryName(fullPath)?
                            .TrimEnd(Path.DirectorySeparatorChar);
                    }

                    processes.Add(new ProcessSnapshot(name, fullPath, directory));
                }
                catch
                {
                    // Ignore processes that disappear while enumerating.
                }
                finally
                {
                    process.Dispose();
                }
            }

            return processes;
        }

        /// <summary>
        /// Reads the image path directly from the kernel. This is far cheaper
        /// than <see cref="Process.MainModule"/>, which loads module data.
        /// </summary>
        private static string? TryGetProcessPath(int processId)
        {
            IntPtr handle = OpenProcess(
                ProcessQueryLimitedInformation,
                false,
                processId);

            if (handle == IntPtr.Zero)
                return null;

            try
            {
                int size = 1024;
                var buffer = new StringBuilder(size);

                return QueryFullProcessImageName(handle, 0, buffer, ref size)
                    ? buffer.ToString()
                    : null;
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        public bool IsGameRunning(
            Game game,
            IReadOnlyList<ProcessSnapshot> processes)
        {
            if (string.IsNullOrWhiteSpace(game.ExecutablePath))
                return false;

            string targetPath;

            try
            {
                targetPath = Path.GetFullPath(game.ExecutablePath);
            }
            catch
            {
                return false;
            }

            // =========================================
            // EXACT EXECUTABLE
            // =========================================

            if (File.Exists(targetPath))
            {
                string targetFileName = Path.GetFileName(targetPath);

                foreach (ProcessSnapshot process in processes)
                {
                    // Process names catch games that relaunch themselves,
                    // such as Roblox.
                    if (string.Equals(
                        process.Name,
                        targetFileName,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    if (!string.IsNullOrWhiteSpace(process.FullPath) &&
                        string.Equals(
                            process.FullPath,
                            targetPath,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }

                return false;
            }

            // =========================================
            // INSTALLATION FOLDER
            // =========================================

            if (Directory.Exists(targetPath))
            {
                string gameFolder = targetPath.TrimEnd(
                    Path.DirectorySeparatorChar);

                foreach (ProcessSnapshot process in processes)
                {
                    if (string.IsNullOrWhiteSpace(process.Directory))
                        continue;

                    if (process.Directory.Equals(
                            gameFolder,
                            StringComparison.OrdinalIgnoreCase) ||
                        process.Directory.StartsWith(
                            gameFolder + Path.DirectorySeparatorChar,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
