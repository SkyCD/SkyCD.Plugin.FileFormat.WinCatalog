using System.IO;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Tests;

internal sealed class TestTemporaryFileService : IPluginTemporaryFileService
{
    public string? LastDirectory { get; private set; }

    public IPluginTemporaryFileLease Create(string fileName)
    {
        var directory = Directory.CreateTempSubdirectory();
        LastDirectory = directory.FullName;
        return new TemporaryFile(directory, fileName);
    }

    private sealed class TemporaryFile(DirectoryInfo directory, string fileName) : IPluginTemporaryFileLease
    {
        public string Path => System.IO.Path.Combine(directory.FullName, fileName);

        public void Dispose() => directory.Delete(recursive: true);
    }
}
