using System;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;

public class ZipMapImporterTest
{
    [Test]
    public void IsSafeArchiveEntryPathKeepsFilesInsideDestination()
    {
        var root = Path.Combine("maps", "staging");

        Assert.IsTrue(ZipMapImporter.IsSafeArchiveEntryPath("Song/Info.dat", root, out var outputPath));
        Assert.AreEqual(Path.GetFullPath(Path.Combine(root, "Song", "Info.dat")), outputPath);
    }

    [TestCase("../outside.txt")]
    [TestCase("Song/../../outside.txt")]
    [TestCase("/outside.txt")]
    [TestCase(@"Song\..\outside.txt")]
    [TestCase(@"C:\outside.txt")]
    public void IsSafeArchiveEntryPathRejectsPathsOutsideDestination(string entryName)
    {
        Assert.IsFalse(ZipMapImporter.IsSafeArchiveEntryPath(entryName, "maps/staging", out _));
    }

    [Test]
    public void ImportZipRejectsTraversalEntries()
    {
        var root = Path.Combine(Path.GetTempPath(), "chromapper-import-test-" + Guid.NewGuid().ToString("N"));
        var wipFolder = Path.Combine(root, "WIP");
        var zipPath = Path.Combine(root, "map.zip");
        Directory.CreateDirectory(root);

        try
        {
            using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            using (var writer = new StreamWriter(archive.CreateEntry("../outside.txt").Open()))
                writer.Write("must not be extracted");

            Assert.IsFalse(ZipMapImporter.ImportZip(zipPath, wipFolder, out _));
            Assert.IsFalse(File.Exists(Path.Combine(wipFolder, "outside.txt")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
