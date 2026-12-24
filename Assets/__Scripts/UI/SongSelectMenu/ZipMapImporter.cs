using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Beatmap.Info;

public static class ZipMapImporter
{
    private const int MaximumEntryCount = 20000;
    private const long MaximumExpandedSize = 2L * 1024 * 1024 * 1024;
    private const long MaximumEntrySize = 1024L * 1024 * 1024;

    public static bool IsSafeArchiveEntryPath(string entryName, string destinationRoot, out string destinationPath)
    {
        destinationPath = null;
        if (string.IsNullOrWhiteSpace(entryName) || string.IsNullOrWhiteSpace(destinationRoot))
            return false;

        var normalized = entryName.Replace('\\', '/');
        if (normalized.StartsWith("/", StringComparison.Ordinal) ||
            normalized.Contains(":") ||
            normalized.Split('/').Any(part => part == "." || part == ".."))
            return false;

        try
        {
            var fullRoot = Path.GetFullPath(destinationRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(Path.Combine(fullRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));
            if (!fullPath.StartsWith(fullRoot, StringComparison.Ordinal))
                return false;

            destinationPath = fullPath;
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException ||
                                          exception is NotSupportedException ||
                                          exception is PathTooLongException)
        {
            return false;
        }
    }

    public static bool ImportZip(string zipPath, string wipFolder, out string error)
    {
        var stagingFolder = Path.Combine(wipFolder, ".chromapper-map-import-" + Guid.NewGuid().ToString("N"));
        string destinationFolder = null;
        try
        {
            Directory.CreateDirectory(stagingFolder);
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                if (archive.Entries.Count > MaximumEntryCount)
                    throw new InvalidDataException("The selected ZIP contains too many files.");

                long expandedSize = 0;
                foreach (var entry in archive.Entries)
                {
                    if (entry.Length > MaximumEntrySize || entry.Length > MaximumExpandedSize - expandedSize)
                        throw new InvalidDataException("The selected ZIP is too large to import.");

                    if (!IsSafeArchiveEntryPath(entry.FullName, stagingFolder, out var outputPath))
                        throw new InvalidDataException("The selected ZIP contains an invalid file path.");
                    if (((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                        throw new InvalidDataException("The selected ZIP contains an unsupported symbolic link.");

                    if (entry.FullName.EndsWith("/", StringComparison.Ordinal) ||
                        entry.FullName.EndsWith("\\", StringComparison.Ordinal))
                    {
                        if (entry.Length != 0)
                            throw new InvalidDataException("The selected ZIP contains an invalid directory entry.");
                        Directory.CreateDirectory(outputPath);
                        continue;
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                    using (var source = entry.Open())
                    using (var destination = File.Create(outputPath))
                    {
                        var buffer = new byte[8192];
                        long entrySize = 0;
                        int count;
                        while ((count = source.Read(buffer, 0, buffer.Length)) != 0)
                        {
                            if (count > MaximumEntrySize - entrySize ||
                                count > MaximumExpandedSize - expandedSize)
                                throw new InvalidDataException("The selected ZIP is too large to import.");

                            destination.Write(buffer, 0, count);
                            entrySize += count;
                            expandedSize += count;
                        }

                        if (entrySize != entry.Length)
                            throw new InvalidDataException("The selected ZIP contains a corrupted file.");
                    }
                }
            }

            var candidates = new[] { stagingFolder }
                .Concat(Directory.GetDirectories(stagingFolder, "*", SearchOption.TopDirectoryOnly));
            string mapFolder = null;
            BaseInfo mapInfo = null;
            foreach (var candidate in candidates)
            {
                mapInfo = BeatSaberSongUtils.GetInfoFromFolder(candidate);
                if (mapInfo == null) continue;
                mapFolder = candidate;
                break;
            }

            if (mapFolder == null)
                throw new InvalidDataException("No Beat Saber map was found in the selected ZIP.");

            var safeName = string.Concat(mapInfo.SongName.Select(character =>
                Path.GetInvalidFileNameChars().Contains(character) || character == '/' || character == '\\'
                    ? '_'
                    : character)).Trim().Trim('.');
            if (string.IsNullOrWhiteSpace(safeName))
                safeName = "Imported Map";

            Directory.CreateDirectory(wipFolder);
            destinationFolder = Path.Combine(wipFolder, safeName + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            if (mapFolder == stagingFolder)
            {
                Directory.Move(stagingFolder, destinationFolder);
                destinationFolder = null;
            }
            else
            {
                Directory.Move(mapFolder, destinationFolder);
            }
            error = null;
            return true;
        }
        catch (Exception exception)
        {
            if (destinationFolder != null && Directory.Exists(destinationFolder))
                Directory.Delete(destinationFolder, true);
            error = exception.Message;
            return false;
        }
        finally
        {
            if (Directory.Exists(stagingFolder))
                Directory.Delete(stagingFolder, true);
        }
    }
}
