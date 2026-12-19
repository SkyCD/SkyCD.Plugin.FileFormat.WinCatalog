using SkyCD.SDK.Properties;
using SkyCD.SDK.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv;
using SkyCD.Plugin.FileFormat.WinCatalog.Import;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Exceptions;
using Xunit;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Models;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Tests;

public sealed class WinCatalogCsvHierarchyTests
{
    private readonly WinCatalogCsvPlugin plugin = new();

    [Fact]
    public async Task ReadAsync_PathsWithoutDiskKeepRealRootItems()
    {
        const string csv = "Catalog Path,Name,Type\n" +
            "Catalog\\Library,Library,Folder\n" +
            "Catalog\\Library\\inside.txt,inside.txt,File\n" +
            "Catalog\\root.txt,root.txt,File\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "root.csv");
        Assert.Equal(3, document.Rows.Count);
        var folder = Assert.Single(document.Rows, item => item.Name == "Library");
        Assert.Null(folder.ParentId);
        Assert.Equal(CatalogItemKind.Folder, folder.Kind);
        Assert.Contains(document.Rows, item => item.Name == "inside.txt" && item.ParentId == folder.Id);
        Assert.Contains(document.Rows, item => item.Name == "root.txt" && item.ParentId is null);
        Assert.DoesNotContain(document.Rows, item => item.Kind == CatalogItemKind.Media);
    }

    [Fact]
    public async Task ReadAsync_CaseDistinctRootPathsStaySeparate()
    {
        const string csv = "Catalog Path,Name,Type,Size\n" +
            "Catalog\\Library\\x.txt,x.txt,File,1\n" +
            "Catalog\\LIbrary\\x.txt,x.txt,File,2\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var document = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "case.csv");
        var first = Assert.Single(document.Rows, item => item.Name == "Library" && item.ParentId is null);
        var second = Assert.Single(document.Rows, item => item.Name == "LIbrary" && item.ParentId is null);
        Assert.Contains(document.Rows, item => item.Name == "x.txt" && item.ParentId == first.Id && item.Size == 1);
        Assert.Contains(document.Rows, item => item.Name == "x.txt" && item.ParentId == second.Id && item.Size == 2);
    }

    [Fact]
    public async Task ReadAsync_MultipleMediaAndDuplicateFilenames_PreservedDistinctly()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "WinCatalogCsv", "wincatalog-standard-en.csv");
        await using var stream = File.OpenRead(fixturePath);

        var doc = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "wincatalog-standard-en.csv");

        // Verify media roots
        var mediaNodes = doc.Rows.Where(r => r.Kind == CatalogItemKind.Media).ToList();
        Assert.Equal(2, mediaNodes.Count);
        Assert.Contains(mediaNodes, m => string.Equals(m.Name, "Archive Disk 1", StringComparison.Ordinal));
        Assert.Contains(mediaNodes, m => string.Equals(m.Name, "Archive Disk 2", StringComparison.Ordinal));

        // Verify duplicate filenames in distinct paths
        var readmeNodes = doc.Rows.Where(r => string.Equals(r.Name, "readme.txt", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, readmeNodes.Count);

        // Every node must have a unique stable Id
        var ids = doc.Rows.Select(r => r.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());

        // Verify each duplicate readme has a distinct parent
        var parentIds = readmeNodes.Select(r => r.ParentId).Distinct().ToList();
        Assert.Equal(3, parentIds.Count);

        var media = Assert.Single(mediaNodes, node => node.Name == "Archive Disk 1");
        var documents = Assert.Single(doc.Rows, node => node.Name == "Documents");
        var manuals = Assert.Single(doc.Rows, node => node.Name == "Manuals");
        Assert.Equal(media.Id, documents.ParentId);
        Assert.Equal(documents.Id, manuals.ParentId);
        Assert.DoesNotContain(doc.Rows, node => node.Kind == CatalogItemKind.Folder && node.Name == media.Name);

        // Verify metadata preservation on a leaf node
        var samplePhoto = doc.Rows.Single(r => string.Equals(r.Name, "sample.jpg", StringComparison.Ordinal));
        var props = samplePhoto.Properties;
        Assert.Equal("vacation,2026", props[KnownPropertyKeys.Tags]);
        Assert.Equal("Summer photo", props[KnownPropertyKeys.Comment]);
        Assert.Contains("Catalog", Assert.IsType<string>(props["win_catalog_path"]));
        Assert.DoesNotContain(KnownPropertyKeys.FullName, props.Keys);
        Assert.Equal("5", props[KnownPropertyKeys.Rating]);
        Assert.Equal("c4ca4238a0b923820dcc509a6f75849b", props["MD5"]);
        Assert.Equal("6b86b273ff34fce19d6b804eff5a3f5747ada4eaa22f1d49c01e52ddb7875b4b", props["SHA256"]);
    }

    [Fact]
    public async Task ReadAsync_GermanLocalizedCsv_PreservesHierarchyAndMetadata()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "WinCatalogCsv", "wincatalog-localized-de.csv");
        await using var stream = File.OpenRead(fixturePath);

        var doc = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "wincatalog-localized-de.csv");

        var media = doc.Rows.Single(r => r.Kind == CatalogItemKind.Media);
        Assert.Equal("Sicherung 2026", media.Name);

        var bilanz = doc.Rows.Single(r => string.Equals(r.Name, "bilanz.pdf", StringComparison.Ordinal));
        Assert.Equal(Convert.ToInt64(Math.Round(12.5 * 1024 * 1024)), bilanz.Size);

        var notizenNodes = doc.Rows.Where(r => string.Equals(r.Name, "notizen.txt", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, notizenNodes.Count);
        Assert.NotEqual(notizenNodes[0].ParentId, notizenNodes[1].ParentId);
    }

    [Fact]
    public async Task ReadAsync_PartialSearchResultReport_SynthesizesFoldersAndFlagsPartial()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "WinCatalogCsv", "wincatalog-filepath-partial.csv");
        await using var stream = File.OpenRead(fixturePath);

        var doc = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "wincatalog-filepath-partial.csv");

        Assert.True(doc.Summary.IsPartialReport);
        Assert.Equal(4, doc.Summary.ImportedRecordsCount);
        var networkFile = doc.Rows.Single(row => row.Name == "intro.ogg");
        Assert.Equal(@"\\StorageServer\Public\Media\Music\intro.ogg", networkFile.Properties[KnownPropertyKeys.FullName]);
        Assert.DoesNotContain("win_catalog_path", networkFile.Properties.Keys);

        // Verify intermediate folder nodes were synthesized
        var folderNodes = doc.Rows.Where(r => r.Kind == CatalogItemKind.Folder).ToList();
        Assert.NotEmpty(folderNodes);
        Assert.Contains(folderNodes, f => string.Equals(f.Name, "Docs", StringComparison.Ordinal));
        Assert.Contains(folderNodes, f => string.Equals(f.Name, "Specs", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReadAsync_MissingEssentialPathColumns_FailsWithDescriptiveError()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "WinCatalogCsv", "wincatalog-missing-essential-path.csv");
        await using var stream = File.OpenRead(fixturePath);

        var error = await Assert.ThrowsAnyAsync<Exception>(() => WinCatalogReaderFixture.ReadAsync(plugin, stream, "wincatalog-missing-essential-path.csv"));
        Assert.Contains("missing essential path columns", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReadAsync_MalformedRows_ImportsValidAndSummarizesSkipped()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "WinCatalogCsv", "wincatalog-malformed-rows.csv");
        await using var stream = File.OpenRead(fixturePath);

        var doc = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "wincatalog-malformed-rows.csv");

        Assert.Equal(3, doc.Summary.ImportedRecordsCount);
        Assert.Equal(1, doc.Summary.SkippedRecordsCount);
        Assert.NotEmpty(doc.Summary.SkippedReasons);
        Assert.Contains("Row 4", doc.Summary.SkippedReasons[0]);
    }

    [Fact]
    public async Task ReadAsync_BlankPhysicalLocationCells_ReportedAndRawValueKept()
    {
        var csv = "Disk,Catalog Path,Name,Physical Location\n"
            + "\"Disk1\",\"Catalog\\Disk1\\file-a.txt\",\"file-a.txt\",\"Attic\"\n"
            + "\"Disk1\",\"Catalog\\Disk1\\file-b.txt\",\"file-b.txt\",\"   \"\n"
            + "\"Disk1\",\"Catalog\\Disk1\\file-c.txt\",\"file-c.txt\",\"\"\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));

        var doc = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "blank-locations.csv");

        var kept = doc.Rows.Single(r => string.Equals(r.Name, "file-a.txt", StringComparison.Ordinal));
        var keptProps = kept.Properties;
        Assert.Equal("Attic", Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(keptProps.GetValueOrDefault(WinCatalogProperties.ItemLocation))["name"]);

        Assert.Contains("Row 3: blank Physical Location value was ignored.", doc.Summary.SkippedReasons);
        Assert.Contains("Row 4: blank Physical Location value was ignored.", doc.Summary.SkippedReasons);

        var blankCell = doc.Rows.Single(r => string.Equals(r.Name, "file-b.txt", StringComparison.Ordinal));
        var blankProps = blankCell.Properties;
        Assert.DoesNotContain(WinCatalogProperties.ItemLocation, blankProps.Keys);
    }
    [Fact]
    public async Task ReadAsync_MediaDisplayDurationDoesNotBecomePartOfFileName()
    {
        const string csv = "Name,Type,Size,File path\n"
            + "\"song.mp3 (0:00)\",\"MP3 File\",\"1 KB\",\"C:\\Music\\song.mp3\"\n"
            + "\"song (live).mp3 (2:03)\",\"MP3 File\",\"2 KB\",\"C:\\Music\\song (live).mp3\"\n"
            + "\"song.mp3 (live)\",\"MP3 File\",\"1 KB\",\"C:\\Music\\song.mp3\"\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var doc = await WinCatalogReaderFixture.ReadAsync(plugin, stream, "report.csv");
        var files = doc.Rows.Where(row => row.Kind == CatalogItemKind.File).ToArray();
        Assert.Contains(files, row => row.Name == "song.mp3");
        Assert.Equal(123d, Assert.Single(files, row => row.Name == "song (live).mp3").Properties[KnownPropertyKeys.Duration]);
        Assert.Contains(files, row => row.Name == "song.mp3 (live)");
        Assert.Equal("folder:C:/Music", Assert.Single(files, row => row.Name == "song.mp3").ParentId);
    }
}
