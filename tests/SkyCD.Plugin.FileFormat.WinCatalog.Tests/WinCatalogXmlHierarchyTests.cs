using SkyCD.SDK.Database.Catalog.Properties;
using SkyCD.SDK.Database.Catalog.Items;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileFormats.Writing;
using SkyCD.Plugin.FileFormat.WinCatalog.Xml;
using SkyCD.Plugin.FileFormat.WinCatalog.Import;
using Xunit;

using SkyCD.Plugin.FileFormat.WinCatalog.Xml.Models;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Tests;

public sealed class WinCatalogXmlHierarchyTests
{
    private readonly WinCatalogXmlPlugin plugin = new();

    private static Task<WinCatalogReadReport<WinCatalogXmlImportSummary>> ReadDocumentAsync(string fileName) =>
        WinCatalogReaderFixture.ReadAsync<WinCatalogXmlImportSummary>(new WinCatalogXmlPlugin(),
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "WinCatalogXml", fileName));

    [Fact]
    public async Task ReadAsync_NestedEnglishReport_ReconstructsHierarchyAndMetadata()
    {
        var document = await ReadDocumentAsync("wincatalog-nested-en.xml");

        Assert.Equal("Nested", document.Summary.ImportMode);
        Assert.Equal("WinCatalog", document.Summary.DetectedRootElement);
        Assert.Equal("2026", document.Summary.DetectedSchemaVersion);
        Assert.False(document.Summary.IsPartialReport);
        Assert.Empty(document.Summary.UnsupportedFields);
        Assert.Equal(10, document.Summary.ImportedItemsCount);

        var rows = document.Rows.ToDictionary(row => row.Id, row => row);

        var disk1 = rows["media:Archive Disk 1"];
        Assert.Equal(CatalogItemKind.Media, disk1.Kind);
        Assert.Null(disk1.ParentId);
        Assert.Equal(734003200L, disk1.Size);
        var disk1Properties = disk1.Properties;
        Assert.Equal("ARCH1", disk1Properties[KnownPropertyKeys.VolumeLabel]);
        Assert.Equal("Backup archive disk", disk1Properties[KnownPropertyKeys.Comment]);

        var documents = rows["folder:Archive Disk 1/Documents"];
        Assert.Equal(CatalogItemKind.Folder, documents.Kind);
        Assert.Equal("media:Archive Disk 1", documents.ParentId);

        var manuals = rows["folder:Archive Disk 1/Documents/Manuals"];
        Assert.Equal("folder:Archive Disk 1/Documents", manuals.ParentId);

        var readme = rows["file:Archive Disk 1/Documents/readme.txt"];
        Assert.Equal(CatalogItemKind.File, readme.Kind);
        Assert.Equal(1024L, readme.Size);
        var readmeProperties = readme.Properties;
        Assert.Equal("Documentation \"v1.0\", initial draft", readmeProperties[KnownPropertyKeys.Comment]);
        Assert.Equal("docs", readmeProperties[KnownPropertyKeys.Tags]);
        Assert.Equal("4", readmeProperties[KnownPropertyKeys.Rating]);
        Assert.Equal("d41d8cd98f00b204e9800998ecf8427e", readmeProperties["MD5"]);
        Assert.Equal("2026-01-10 12:05:00", readmeProperties[KnownPropertyKeys.LastWriteTime]);
        Assert.Equal("2026", readmeProperties["WinCatalogSchemaVersion"]);

        var catalogDat = rows["file:Archive Disk 1/catalog.dat"];
        Assert.Equal("media:Archive Disk 1", catalogDat.ParentId);

        var sample = rows["file:Archive Disk 2/Photos/2026/sample.jpg"];
        Assert.Equal(1572864L, sample.Size);
        var sampleProperties = sample.Properties;
        Assert.Equal("8A9B0C1D", sampleProperties["CRC32"]);
        Assert.Equal("2026-01-15 08:00:00", rows["folder:Archive Disk 2/Photos"].Properties[KnownPropertyKeys.CreationTime]);
    }

    [Fact]
    public async Task ReadAsync_UnicodeRussianReport_PreservesNamesAndNormalizesLocaleFormats()
    {
        var document = await ReadDocumentAsync("wincatalog-nested-ru.xml");

        var rows = document.Rows.ToDictionary(row => row.Id, row => row);
        Assert.Contains("media:Музыка", rows.Keys);
        Assert.Contains("folder:Музыка/Классика", rows.Keys);
        Assert.Contains("file:Музыка/Классика/Чайковский - Лебединое озеро.flac", rows.Keys);

        var flac = rows["file:Музыка/Классика/Чайковский - Лебединое озеро.flac"];
        Assert.Equal(13107200L, flac.Size);
        var properties = flac.Properties;
        Assert.Equal("2025-02-15 18:30:00", properties[KnownPropertyKeys.LastWriteTime]);
        Assert.Equal("Русская запись", properties[KnownPropertyKeys.Comment]);
        Assert.Equal("классика", properties[KnownPropertyKeys.Tags]);
        Assert.Equal("2024", document.Summary.DetectedSchemaVersion);
    }

    [Fact]
    public async Task ReadAsync_EmptyFieldsFallback_CleanlyImportsMissingValues()
    {
        var document = await ReadDocumentAsync("wincatalog-empty-fields.xml");

        var rows = document.Rows.ToDictionary(row => row.Id, row => row);
        Assert.Contains("media:Empty Disk", rows.Keys);
        Assert.Contains("folder:Empty Disk/Empty Folder", rows.Keys);

        var noMetadata = rows["file:Empty Disk/Empty Folder/no-metadata.txt"];
        Assert.Equal(0L, noMetadata.Size);
        var properties = noMetadata.Properties;
        Assert.DoesNotContain(KnownPropertyKeys.Comment, properties.Keys);
        Assert.DoesNotContain(KnownPropertyKeys.LastWriteTime, properties.Keys);

        var withComment = rows["file:Empty Disk/Empty Folder/with-comment.txt"];
        Assert.Equal(512L, withComment.Size);
        var withCommentProperties = withComment.Properties;
        Assert.Equal("Only a comment", withCommentProperties[KnownPropertyKeys.Comment]);
    }

    [Fact]
    public async Task ReadAsync_FlatSearchResults_DelegatesToSharedHierarchyLogic()
    {
        var document = await ReadDocumentAsync("wincatalog-flat-search-results.xml");

        Assert.Equal("Flat", document.Summary.ImportMode);
        Assert.True(document.Summary.IsPartialReport);
        Assert.Equal(3, document.Summary.ImportedItemsCount);

        var rows = document.Rows.ToDictionary(row => row.Id, row => row);
        Assert.Contains("media:Archive Disk 1", rows.Keys);
        Assert.Contains("media:Archive Disk 2", rows.Keys);

        var readme = rows.Values.Single(row => row.Name == "readme.txt");
        var documents = rows["folder:Archive Disk 1/Documents"];
        Assert.Equal("media:Archive Disk 1", documents.ParentId);
        Assert.Equal(documents.Id, readme.ParentId);
        Assert.Equal(1024L, readme.Size);
        Assert.Equal(CatalogItemKind.File, readme.Kind);

        var sample = rows.Values.Single(row => row.Name == "sample.jpg");
        Assert.Equal(@"D:\Photos\2026\sample.jpg", sample.Properties[KnownPropertyKeys.FullName]);
        Assert.DoesNotContain(KnownPropertyKeys.FullName, readme.Properties.Keys);

        var manualIndex = rows.Values.Single(row => row.Name == "manual-index.txt");
        var manualProperties = manualIndex.Properties;
        Assert.Equal("manuals", manualProperties[KnownPropertyKeys.Tags]);
    }

    [Fact]
    public async Task ReadAsync_Grouped2026Report_ReconstructsFolderAndFileAncestry()
    {
        var document = await ReadDocumentAsync("wincatalog-2026-grouped-custom.xml");
        var rows = document.Rows;
        Assert.DoesNotContain(rows, row => row.Kind == CatalogItemKind.Media);
        var collection = Assert.Single(rows, row => Equals(row.Name, "New Folder"));
        var videos = Assert.Single(rows, row => Equals(row.Name, "Videos"));
        var captures = Assert.Single(rows, row => Equals(row.Name, "Captures"));
        var video = Assert.Single(rows, row => Equals(row.Name, "20260914_172056.mp4"));

        Assert.Equal(CatalogItemKind.Folder, collection.Kind);
        Assert.Equal(CatalogItemKind.Folder, videos.Kind);
        Assert.Equal(CatalogItemKind.Folder, captures.Kind);
        Assert.Equal(CatalogItemKind.File, video.Kind);
        Assert.Null(collection.ParentId);
        Assert.Equal(collection.Id, videos.ParentId);
        Assert.Equal(videos.Id, captures.ParentId);
        Assert.Equal(videos.Id, video.ParentId);
        AssertNoFilesParentEntries(rows);
    }

    [Fact]
    public async Task ReadAsync_GroupedUtf16Report_KeepsVirtualFolderAndPhysicalFileSize()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-16" standalone="yes"?>
            <Document><Entries>
              <Group Name="Catalog"><Item><Name>Collection</Name><Type>Virtual folder</Type><Size>42 Bytes</Size><File_path /></Item></Group>
              <Group Name="Collection"><Item><Name>Videos</Name><Type>File folder</Type><Size>42 Bytes</Size><File_path>C:\Videos\</File_path></Item></Group>
              <Group Name="Videos"><Item><Name>hello.txt</Name><Type>Text Document</Type><Size>42 Bytes</Size><File_path>C:\Videos\hello.txt</File_path></Item></Group>
            </Entries></Document>
            """;
        using var stream = new MemoryStream(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(xml)).ToArray());
        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "grouped.xml");
        var rows = document.Rows;
        Assert.Equal(3, rows.Count);
        Assert.DoesNotContain(rows, row => row.Kind == CatalogItemKind.Media);
        var collection = Assert.Single(rows, row => Equals(row.Name, "Collection"));
        var videos = Assert.Single(rows, row => Equals(row.Name, "Videos"));
        var file = Assert.Single(rows, row => Equals(row.Name, "hello.txt"));

        Assert.Equal(CatalogItemKind.Folder, collection.Kind);
        Assert.Equal(CatalogItemKind.Folder, videos.Kind);
        Assert.Equal(CatalogItemKind.File, file.Kind);
        Assert.Null(collection.ParentId);
        Assert.Equal(collection.Id, videos.ParentId);
        Assert.Equal(videos.Id, file.ParentId);
        Assert.Equal(42L, file.Size);
        AssertNoFilesParentEntries(rows);
    }

    [Fact]
    public async Task ReadAsync_NestedEntriesWithoutDiskStayAtRoot()
    {
        const string xml = """
            <WinCatalog version="2026"><Disks>
              <Folder Name="Library"><File Name="inside.txt" Size="12"/></Folder>
              <File Name="root.txt" Size="4"/>
            </Disks></WinCatalog>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "root.xml");
        var folder = Assert.Single(document.Rows, item => item.Name == "Library");
        Assert.Null(folder.ParentId);
        Assert.Contains(document.Rows, item => item.Name == "inside.txt" && item.ParentId == folder.Id);
        Assert.Contains(document.Rows, item => item.Name == "root.txt" && item.ParentId is null);
        Assert.DoesNotContain(document.Rows, item => item.Kind == CatalogItemKind.Media);
        Assert.False(document.Summary.IsPartialReport);
    }

    private static void AssertNoFilesParentEntries(IEnumerable<CatalogItem> rows)
    {
        var fileIds = rows.Where(row => row.Kind == CatalogItemKind.File).Select(row => row.Id).ToHashSet();
        Assert.DoesNotContain(rows, row => row.ParentId is { } parentId && fileIds.Contains(parentId));
    }

    [Fact]
    public async Task ReadAsync_MalformedXml_ReturnsFailureWithDiagnostic()
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(() => ReadDocumentAsync("wincatalog-malformed.xml"));
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public async Task ReadAsync_DtdAndExternalEntities_AreRejected()
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(() => ReadDocumentAsync("wincatalog-dtd-entity.xml"));
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public async Task ReadAsync_EmptyWinCatalogRoot_IsRejectedAsUnrecognizable()
    {
        using var stream = new MemoryStream("<WinCatalog version=\"2026\"/>"u8.ToArray());
        var error = await Assert.ThrowsAnyAsync<Exception>(() => WinCatalogReaderFixture.ReadAsync(plugin, stream, "empty.xml"));
        Assert.Contains("does not contain a recognizable WinCatalog XML report", error.Message);
    }

    [Fact]
    public async Task ReadAsync_UnsupportedSchemaVersion_IsReportedWithDiagnostic()
    {
        var xml =
            "<WinCatalog version=\"ancient-formats-only\">\r\n" +
            "  <Disks>\r\n" +
            "    <Disk Name=\"Disk 1\">\r\n" +
            "      <File Name=\"Doc.txt\" Size=\"100\"/>\r\n" +
            "    </Disk>\r\n" +
            "  </Disks>\r\n" +
            "</WinCatalog>";
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        var error = await Assert.ThrowsAnyAsync<Exception>(() => WinCatalogReaderFixture.ReadAsync(plugin, stream, "old.xml"));
        Assert.Contains("unsupported schema version", error.Message);
    }

    [Fact]
    public void PluginIsReadOnly()
    {
        Assert.IsAssignableFrom<IFileReaderCapability>(plugin);
        Assert.False((object)plugin is IFileWriterCapability);
    }

    [Fact]
    public async Task ReadAsync_BlankPhysicalLocationValues_ReportedAndRawValueKept()
    {
        var xml =
            "<WinCatalog version=\"2026\">\r\n" +
            "  <Disks>\r\n" +
            "    <Disk Name=\"Disk 1\" Physical_location=\"   \">\r\n" +
            "      <File Name=\"kept.txt\" Size=\"10\" Physical_location=\"Shelf 2\"/>\r\n" +
            "      <File Name=\"blank.txt\" Size=\"10\" Physical_location=\"\"/>\r\n" +
            "    </Disk>\r\n" +
            "  </Disks>\r\n" +
            "</WinCatalog>";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "blank-locations.xml");

        Assert.Contains("Item 'Disk 1': blank Physical Location value was ignored.", document.Summary.SkippedReasons);
        Assert.Contains("Item 'blank.txt': blank Physical Location value was ignored.", document.Summary.SkippedReasons);

        var kept = document.Rows.Single(row => string.Equals(row.Name, "kept.txt", StringComparison.Ordinal));
        var keptProperties = kept.Properties;
        Assert.Equal("Shelf 2", Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(keptProperties.GetValueOrDefault(WinCatalogProperties.ItemLocation))["name"]);

        var blank = document.Rows.Single(row => string.Equals(row.Name, "blank.txt", StringComparison.Ordinal));
        var blankProperties = blank.Properties;
        Assert.DoesNotContain(WinCatalogProperties.ItemLocation, blankProperties.Keys);
    }

    [Fact]
    public async Task ReadAsync_FlatSearchBlankPhysicalLocation_ReportedWithoutFlooding()
    {
        var xml =
            "<WinCatalog version=\"2026\">\r\n" +
            "  <Results>\r\n" +
            "    <Item Disk=\"Disk 1\" CatalogPath=\"Catalog\\Disk 1\\blank.txt\" Name=\"blank.txt\" Physical_location=\"\"/>\r\n" +
            "    <Item Disk=\"Disk 1\" CatalogPath=\"Catalog\\Disk 1\\kept.txt\" Name=\"kept.txt\" Physical_location=\"Shelf 3\"/>\r\n" +
            "    <Item Disk=\"Disk 1\" CatalogPath=\"Catalog\\Disk 1\\no-loc.txt\" Name=\"no-loc.txt\"/>\r\n" +
            "  </Results>\r\n" +
            "</WinCatalog>";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "flat-blank-locations.xml");

        Assert.Contains(document.Summary.SkippedReasons, reason => reason.Contains("blank Physical Location value was ignored.", StringComparison.Ordinal));
        Assert.DoesNotContain(document.Summary.SkippedReasons, reason => reason.Contains("no-loc.txt", StringComparison.Ordinal));

        var kept = document.Rows.Single(row => string.Equals(row.Name, "kept.txt", StringComparison.Ordinal));
        var keptProperties = kept.Properties;
        Assert.Equal("Shelf 3", Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(keptProperties.GetValueOrDefault(WinCatalogProperties.ItemLocation))["name"]);
    }
}
