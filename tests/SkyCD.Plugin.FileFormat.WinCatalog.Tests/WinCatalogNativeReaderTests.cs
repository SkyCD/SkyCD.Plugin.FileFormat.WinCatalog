using System;
using SkyCD.SDK.Models;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.WinCatalog.Native;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Models;
using Xunit;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Properties;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Tests;

public sealed class WinCatalogNativeReaderTests
{
    private readonly WinCatalogNativePlugin plugin = new(new TestTemporaryFileService());

    [Fact]
    public async Task ReadAsync_RemovesSnapshotWhenTheImportCompletes()
    {
        var temporaryFiles = new TestTemporaryFileService();
        var nativePlugin = new WinCatalogNativePlugin(temporaryFiles);
        using var stream = WinCatalogNativeFixture.CreateCatalog();

        await WinCatalogReaderFixture.ReadAsync(nativePlugin, stream);
        Assert.NotNull(temporaryFiles.LastDirectory);
        Assert.False(Directory.Exists(temporaryFiles.LastDirectory));
    }

    [Fact]
    public async Task ReadAsync_WithStandardCatalog_BuildsHierarchy()
    {
        using var stream = WinCatalogNativeFixture.CreateCatalog();
        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream);
        Assert.True(document.Rows.Count >= 5);

        var rows = document.Rows.ToList();
        Assert.DoesNotContain(rows, r => r.Kind == CatalogItemKind.Media);
        var root = Assert.Single(rows, r => r.Name == "Archive Disk 1");
        Assert.Null(root.ParentId);
        Assert.Equal("native", root.Properties["WinCatalogSource"]);
        Assert.True(root.Properties.ContainsKey("WinCatalogSchema"));
        Assert.Contains(rows, r => r.Name == "Docs" && r.ParentId == root.Id);
        Assert.Contains(rows, r => r.Name == "readme.txt");
        Assert.Contains(rows, r => r.Name == "crème brûlée.txt");
        Assert.Equal(4, document.Summary.ImportedRecordsCount);
        Assert.Contains("catalog_disks", document.Summary.DetectedTables);
        Assert.Contains("catalog_entries", document.Summary.DetectedTables);
    }

    [Fact]
    public async Task ReadAsync_PublishesPhysicalPathAlongsideCatalogPath()
    {
        using var stream = WinCatalogNativeFixture.CreateCatalog(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                ALTER TABLE catalog_entries ADD COLUMN file_path TEXT;
                INSERT INTO catalog_entries (entry_name, full_path, file_path, entry_type, file_size)
                  VALUES ('readme.txt', 'Archive Disk 1/Docs/readme.txt', 'D:\Archive\readme.txt', 'file', 1024);
                """;
            command.ExecuteNonQuery();
        });

        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream);
        var record = Assert.Single(document.Rows, row => row.Name == "readme.txt");
        Assert.Equal(@"D:\Archive\readme.txt", record.Properties[KnownPropertyKeys.FullName]);
        Assert.Contains("readme.txt", Assert.IsType<string>(record.Properties["win_catalog_path"]));
    }

    [Fact]
    public async Task ReadAsync_GenericNativeRootFileHasNoParent()
    {
        using var stream = WinCatalogNativeFixture.CreateCatalog(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO catalog_entries (entry_name, full_path, entry_type, file_size) VALUES ('loose.txt', 'loose.txt', 'file', 12);";
            command.ExecuteNonQuery();
        });

        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "catalog.w3cat");

        var file = Assert.Single(document.Rows, row => row.Name == "loose.txt");
        Assert.Null(file.ParentId);
        Assert.Equal("native", file.Properties["WinCatalogSource"]);
        Assert.DoesNotContain(document.Rows, row => row.Kind == CatalogItemKind.Media);
    }

    [Fact]
    public async Task ReadAsync_WithNestedCatalog_PreservesDepth()
    {
        using var stream = WinCatalogNativeFixture.CreateNestedCatalog();
        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "nested.w3cat");
        Assert.Contains(document.Rows, r => r.Name == "deep.txt");
        Assert.Contains(document.Rows, r => r.Name == "sib1.txt");
        Assert.Contains(document.Rows, r => r.Name == "sib2.txt");
    }

    [Fact]
    public async Task ReadAsync_WithEmptyCatalog_ReturnsEmptyError()
    {
        using var stream = WinCatalogNativeFixture.CreateEmptyCatalog();
        var error = await Assert.ThrowsAnyAsync<Exception>(() => WinCatalogReaderFixture.ReadAsync(plugin, stream));
        Assert.Contains("no importable entries", error.Message);
    }

    [Fact]
    public async Task ReadAsync_WithTruncatedInput_ReturnsCorruptError()
    {
        using var stream = new MemoryStream(WinCatalogNativeFixture.TruncatedHeader(), writable: false);
        await Assert.ThrowsAnyAsync<Exception>(() => WinCatalogReaderFixture.ReadAsync(plugin, stream));
    }

    [Fact]
    public async Task ReadAsync_SupportsCancellation()
    {
        using var stream = WinCatalogNativeFixture.CreateCatalog();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<System.OperationCanceledException>(() =>
            WinCatalogReaderFixture.ReadAsync(plugin, stream, cancellationToken: cts.Token));
    }

    [Fact]
    public async Task ReadAsync_WithMalformedTable_SkipsWithoutDataLoss()
    {
        using var stream = WinCatalogNativeFixture.CreateCatalog(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO catalog_entries (entry_name, full_path, entry_type, file_size) VALUES
                  (NULL, 'Media/bad', 'file', 10),
                  ('good.txt', 'Media/good.txt', 'file', 10);
                """;
            command.ExecuteNonQuery();
        });
        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream);
        Assert.Contains(document.Rows, r => r.Name == "good.txt");
    }
}
