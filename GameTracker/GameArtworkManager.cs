using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace GameTracker
{
    internal class GameArtworkManager
    {
        // =========================================================
        // WINDOWS SHELL IMAGE EXTRACTION
        // =========================================================

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(
            string pszPath,
            IntPtr pbc,
            ref Guid riid,
            out IShellItemImageFactory ppv);

        [ComImport]
        [Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig]
            int GetImage(
                SIZE size,
                SIIGBF flags,
                out IntPtr phbm);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE
        {
            public int cx;
            public int cy;

            public SIZE(int width, int height)
            {
                cx = width;
                cy = height;
            }
        }

        [Flags]
        private enum SIIGBF
        {
            SIIGBF_RESIZETOFIT = 0x00,
            SIIGBF_BIGGERSIZEOK = 0x01,
            SIIGBF_MEMORYONLY = 0x02,
            SIIGBF_ICONONLY = 0x04,
            SIIGBF_THUMBNAILONLY = 0x08,
            SIIGBF_INCACHEONLY = 0x10,
            SIIGBF_CROPTOSQUARE = 0x20,
            SIIGBF_WIDETHUMBNAILS = 0x40,
            SIIGBF_ICONBACKGROUND = 0x80,
            SIIGBF_SCALEUP = 0x100
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);


        // =========================================================
        // PUBLIC ARTWORK METHOD
        // =========================================================

        public string GetArtworkPath(Game game)
        {
            string sourcePath = ResolveSourcePath(game);

            if (string.IsNullOrWhiteSpace(sourcePath))
                return "";

            try
            {
                string artworkFolder = Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "GameTracker",
                    "Artwork");

                Directory.CreateDirectory(artworkFolder);

                string cacheKey = BuildCacheKey(game.Name, sourcePath);

                string outputPath = Path.Combine(
                    artworkFolder,
                    cacheKey + ".png");

                // Reuse cached artwork when the executable has not changed.
                if (File.Exists(outputPath))
                    return outputPath;

                return ExtractIcon(sourcePath, outputPath);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Artwork extraction failed for {game.Name}: {ex.Message}");

                return "";
            }
        }

        private static string ResolveSourcePath(Game game)
        {
            if (string.IsNullOrWhiteSpace(game.ExecutablePath))
                return "";

            if (File.Exists(game.ExecutablePath))
                return game.ExecutablePath;

            if (Directory.Exists(game.ExecutablePath))
                return ExecutableFinder.FindMainExecutable(game.ExecutablePath) ?? "";

            return "";
        }

        private static string ExtractIcon(string sourcePath, string outputPath)
        {
            Guid factoryGuid = typeof(IShellItemImageFactory).GUID;

            IShellItemImageFactory? imageFactory = null;

            try
            {
                int result = SHCreateItemFromParsingName(
                    sourcePath,
                    IntPtr.Zero,
                    ref factoryGuid,
                    out imageFactory);

                if (result != 0 || imageFactory == null)
                    return "";

                IntPtr hBitmap = IntPtr.Zero;

                try
                {
                    result = imageFactory.GetImage(
                        new SIZE(256, 256),
                        SIIGBF.SIIGBF_BIGGERSIZEOK |
                        SIIGBF.SIIGBF_ICONONLY |
                        SIIGBF.SIIGBF_SCALEUP,
                        out hBitmap);

                    if (result != 0 || hBitmap == IntPtr.Zero)
                        return "";

                    using Bitmap bitmap = Bitmap.FromHbitmap(hBitmap);

                    bitmap.Save(outputPath, ImageFormat.Png);

                    return outputPath;
                }
                finally
                {
                    if (hBitmap != IntPtr.Zero)
                        DeleteObject(hBitmap);
                }
            }
            finally
            {
                if (imageFactory != null)
                    Marshal.ReleaseComObject(imageFactory);
            }
        }


        // =========================================================
        // CACHE KEY
        // =========================================================

        private static string BuildCacheKey(string gameName, string sourcePath)
        {
            long ticks = 0;

            try
            {
                ticks = File.GetLastWriteTimeUtc(sourcePath).Ticks;
            }
            catch
            {
                // Ignore files we cannot inspect.
            }

            string safeName = MakeSafeFileName(gameName);

            if (safeName.Length > 60)
                safeName = safeName[..60];

            return $"{safeName}_{StableHash(sourcePath + ticks)}";
        }

        private static string StableHash(string value)
        {
            unchecked
            {
                uint hash = 2166136261;

                foreach (char character in value)
                {
                    hash ^= character;
                    hash *= 16777619;
                }

                return hash.ToString("x8");
            }
        }

        private static string MakeSafeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "game";

            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(invalid, '_');
            }

            name = name.Trim();

            return string.IsNullOrWhiteSpace(name) ? "game" : name;
        }
    }
}
