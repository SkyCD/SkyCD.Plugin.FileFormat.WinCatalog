using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Models;
using SkyCD.Plugin.FileFormat.WinCatalog.Native;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Models;
using SkyCD.Plugin.FileFormat.WinCatalog.Xml;
using SkyCD.Plugin.FileFormat.WinCatalog.Xml.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.SDK.Properties;
using Xunit;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Tests;

public sealed class WinCatalog2026IntegrationTests
{
    private static readonly string[] InternationalNames =
    [
        "Lietuviška knyga – žąsis ir eglė.txt",
        "Ελληνικά αρχείο.txt",
        "Кириллица файл.dat",
        "日本語のファイル名.txt",
        "Ünïcödé ñame with áccents.dat",
        "emoji 😀 file name.txt"
    ];

    [Fact]
    public async Task ReadNativeCatalog_UsesAdjacencyAndMapsAllRealItems()
    {
        var path = FixturePath("WinCatalogNative", "skycd.w3cat");
        var plugin = new WinCatalogNativePlugin(new TestTemporaryFileService());
        AssertRecognizesReadOnlyFormat(plugin, plugin, path);
        var document = await WinCatalogReaderFixture.ReadAsync<WinCatalogNativeImportSummary>(plugin, path);

        Assert.Equal("unknown", document.Summary.DetectedSchema);
        Assert.Equal(27, document.Summary.DetectedTables.Count);
        Assert.Equal(5031, document.Summary.ImportedRecordsCount);
        Assert.Equal(5032, document.Rows.Count);
        Assert.Single(document.Rows, row => row.Id == "library" && row.ParentId is null);
        Assert.False(document.Summary.IsPartialReport);
        var media = Assert.Single(document.Rows, row => row.Kind == CatalogRecordKind.Media);
        Assert.Equal("skycd-source", media.Name);
        Assert.Equal("library", media.ParentId);
        Assert.Equal(@"C:\skycd-source\", media.Properties[KnownPropertyKeys.FullName]);
        var archive = Assert.Single(document.Rows, row => row.Name == "sample_archive.zip");
        var member = Assert.Single(document.Rows, row => row.Name == "inner_00.txt");
        Assert.Equal(archive.Id, member.ParentId);
        Assert.Equal(5544, member.Size);
        Assert.Equal("927ac553", member.Properties["CRC32"]);
        Assert.False(member.Properties.ContainsKey("MD5"));
        Assert.Equal(CatalogRecordKind.Folder, archive.Kind);
        Assert.Equal(CatalogRecordKind.File, member.Kind);
        var emptyFolder = Assert.Single(document.Rows, row => row.Name == "empty_folder_00");
        Assert.Equal(CatalogRecordKind.Folder, emptyFolder.Kind);
        Assert.Equal(0, emptyFolder.Size);
        var postScriptFile = Assert.Single(document.Rows, row => row.Name == "timber_design_0168.eps");
        Assert.Equal(CatalogRecordKind.File, postScriptFile.Kind);
        Assert.Equal(2L, postScriptFile.Properties["skycd.wincatalog_item_type"]);
        var comicArchive = Assert.Single(document.Rows, row => row.Name == "alpha_ebooks_0054.cbz");
        Assert.Equal(CatalogRecordKind.File, comicArchive.Kind);
        Assert.Equal(7L, comicArchive.Properties["skycd.wincatalog_item_type"]);
        AssertNames(document.Rows);
    }

    [Fact]
    public void NativeFixture_ContainsTheHeterogeneousSchemaAndStaleStatistics()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = FixturePath("WinCatalogNative", "skycd.w3cat"),
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ConnectionString;
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        Assert.Equal(0L, Scalar("PRAGMA user_version"));
        Assert.Equal(5038L, Scalar("SELECT COUNT(*) FROM w3_decent"));
        Assert.Equal(5032L, Scalar("SELECT COUNT(*) FROM w3_strict"));
        Assert.Equal(0L, Scalar("SELECT num_files + num_folders + num_volumes FROM w3_statistic"));
        Assert.Equal("1:4533,2:266,7:71,100:1,150:1,151:1,152:1,153:1,154:1,155:1,200:160",
            Scalar("SELECT group_concat(itype || ':' || total) FROM (SELECT itype, COUNT(*) AS total FROM w3_items GROUP BY itype ORDER BY itype)"));
        Assert.Equal(5036L, Scalar("SELECT COUNT(*) FROM w3_items WHERE typeof(flags) = 'text' AND typeof(rating) = 'text'"));
        Assert.Equal(1L, Scalar("SELECT COUNT(*) FROM w3_items WHERE typeof(flags) = 'integer' AND typeof(rating) = 'integer'"));
        Assert.Equal("integer:5019,null:12,text:6",
            Scalar("SELECT group_concat(affinity || ':' || total) FROM (SELECT typeof(size) AS affinity, COUNT(*) AS total FROM w3_fileInfo GROUP BY affinity ORDER BY affinity)"));

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_schema WHERE type = 'table' AND name GLOB 'w3_*' ORDER BY name";
        var tables = new List<string>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                tables.Add(reader.GetString(0));
            }
        }

        Assert.Equal(27, tables.Count);
        Assert.Equal(new[]
        {
            "w3_aiInfo", "w3_aiQueue", "w3_iconInfo", "w3_imageInfo", "w3_keyword_links",
            "w3_keywords", "w3_locationInfo", "w3_location_links", "w3_locations", "w3_searchIndex",
            "w3_searchIndexQueue", "w3_userInfo", "w3_user_links", "w3_users", "w3_volume_links"
        }, tables.Where(table => Equals(0L, Scalar($"SELECT COUNT(*) FROM \"{table}\""))));

        object? Scalar(string sql)
        {
            using var query = connection.CreateCommand();
            query.CommandText = sql;
            return query.ExecuteScalar();
        }
    }

    [Fact]
    public async Task ReadXmlReport_PreservesNamesAndBinaryComments()
    {
        var plugin = new WinCatalogXmlPlugin();
        var path = FixturePath("WinCatalogXml", "skycd-report.xml");
        AssertRecognizesReadOnlyFormat(plugin, plugin, path);
        var document = await WinCatalogReaderFixture.ReadAsync<WinCatalogXmlImportSummary>(plugin, path);

        Assert.Equal(5030, document.Summary.TotalItemsRead);
        Assert.Equal(5030, document.Summary.ImportedItemsCount);
        Assert.Equal(0, document.Summary.SkippedItemsCount);
        AssertReportContents(document.Rows);
    }

    [Theory]
    [InlineData("skycd-report.csv", true)]
    [InlineData("wincatalog-real-export-2026-utf8.csv", false)]
    public async Task ReadCsvReport_RecognizesBothGenuineProfiles(string name, bool hasBinaryComments)
    {
        var plugin = new WinCatalogCsvPlugin();
        var path = FixturePath("WinCatalogCsv", name);
        AssertRecognizesReadOnlyFormat(plugin, plugin, path);
        var document = await WinCatalogReaderFixture.ReadAsync<WinCatalogCsvImportSummary>(plugin, path);

        Assert.Equal("UTF-8", document.Summary.DetectedEncoding);
        Assert.Equal(0, document.Summary.SkippedRecordsCount);
        if (hasBinaryComments)
        {
            Assert.Equal(5030, document.Summary.ImportedRecordsCount);
            AssertReportContents(document.Rows);
        }
        else
        {
            Assert.Contains("Catalog Path", document.Summary.DetectedColumns, StringComparer.OrdinalIgnoreCase);
            Assert.NotEmpty(document.Rows);
        }
    }

    private static void AssertRecognizesReadOnlyFormat(IFileReader reader, IContentAwareFileFormatCapability detector,
        string path)
    {
        using var fixture = File.OpenRead(path);
        Assert.True(reader.SupportedFormat.CanRead);
        Assert.False(reader.SupportedFormat.CanWrite);
        Assert.True(detector.CanHandleContent(fixture, Path.GetFileName(path)));
        Assert.Equal(0, fixture.Position);
    }

    private static void AssertReportContents(IReadOnlyList<CatalogRecord> rows)
    {
        AssertNames(rows);
        Assert.Contains(rows, row => row.Name == "hash#and&ampersand.txt");
        Assert.Contains(rows, row => row.Name == "quote'name.txt");
        Assert.Contains(rows, row => row.Properties.TryGetValue(KnownPropertyKeys.Comment, out var value) &&
            value is string comment && comment.Contains('\0') && comment.Contains('\uFFFD'));
    }

    private static void AssertNames(IReadOnlyList<CatalogRecord> rows)
    {
        var names = rows.Select(row => row.Name).ToHashSet(StringComparer.Ordinal);
        Assert.All(InternationalNames, name => Assert.Contains(name, names));
    }

    private static string FixturePath(string directory, string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", directory, name);
}
