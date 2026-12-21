using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.FileSystem.Temporary;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Tests;

internal sealed class TestTemporaryFileService : ITemporaryFileService
{
    public string? LastDirectory { get; private set; }
    public ITemporaryDirectoryLease CreateDirectory(string? parentDirectory = null) =>
        throw new NotSupportedException();

    public ITemporaryFileLease Create(string fileName)
    {
        var directory = Directory.CreateTempSubdirectory();
        LastDirectory = directory.FullName;
        return new TemporaryFile(directory, fileName);
    }

    public async Task<ITemporaryFileLease> CopyFromAsync(
        Stream source, string fileName, CancellationToken cancellationToken = default)
    {
        var lease = Create(fileName);
        try
        {
            using var target = File.Create(lease.Path);
            await source.CopyToAsync(target, cancellationToken);
            return lease;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    private sealed class TemporaryFile(DirectoryInfo directory, string fileName) : ITemporaryFileLease
    {
        public string Path => System.IO.Path.Combine(directory.FullName, fileName);

        public void Dispose() => directory.Delete(recursive: true);
    }
}
