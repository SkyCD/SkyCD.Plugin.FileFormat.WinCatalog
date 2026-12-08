using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv;
using Xunit;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Import;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Models;
using SkyCD.Plugin.FileFormat.WinCatalog.Models;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Tests;

public sealed class WinCatalogCsvParserTests
{
    [Theory]
    [InlineData(',')]
    [InlineData('|')]
    public async Task ReadAsync_HandlesQuotedDelimitersAndMultilineComments(char separator)
    {
        var csv = $" \r\nCatalog Path{separator}Name{separator}Size{separator}Comments\r\n"
            + $"Disk{separator}\"file,{separator}name.txt\"{separator}1024{separator}\"Author said \"\"Hello\"\"\r\nSecond line\"\r\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var plugin = new WinCatalogCsvPlugin();

        Assert.True(plugin.CanHandleContent(stream));
        var result = await plugin.ReadAsync(new FileFormatReadRequest
        {
            FormatId = "wincatalog-csv",
            Source = stream,
            FileName = "report.csv"
        });

        Assert.True(result.Success, result.Error);
        var document = Assert.IsType<WinCatalogCsvReportDocument>(result.Payload);
        Assert.Equal(separator, document.Summary.DetectedDelimiter);
        Assert.Equal(1, document.Summary.ImportedRecordsCount);
        var row = Assert.Single(document.Rows, entry => Equals(entry["name"], $"file,{separator}name.txt"));
        var properties = Assert.IsType<Dictionary<string, object?>>(row["properties"]);
        Assert.Equal("Author said \"Hello\"\nSecond line", properties["Comments"]);
    }

    [Fact]
    public void ParseSize_HandlesVariousFormatsAndUnits()
    {
        // Raw bytes
        Assert.Equal(1024L, WinCatalogHierarchyBuilder.ParseSize("1024"));
        Assert.Equal(0L, WinCatalogHierarchyBuilder.ParseSize("0"));
        Assert.Equal(0L, WinCatalogHierarchyBuilder.ParseSize(null));
        Assert.Equal(0L, WinCatalogHierarchyBuilder.ParseSize(""));

        // Formatted thousand separators
        Assert.Equal(1048576L, WinCatalogHierarchyBuilder.ParseSize("1,048,576"));
        Assert.Equal(1048576L, WinCatalogHierarchyBuilder.ParseSize("1.048.576"));
        Assert.Equal(1048576L, WinCatalogHierarchyBuilder.ParseSize("1 048 576"));

        // Unit suffixes
        Assert.Equal(512L * 1024, WinCatalogHierarchyBuilder.ParseSize("512 KB"));
        Assert.Equal(1048576L, WinCatalogHierarchyBuilder.ParseSize("1 MB"));
        Assert.Equal((long)Math.Round(1.5 * 1024 * 1024), WinCatalogHierarchyBuilder.ParseSize("1.5 MB"));
        Assert.Equal((long)Math.Round(12.5 * 1024 * 1024), WinCatalogHierarchyBuilder.ParseSize("12,5 MB"));
        Assert.Equal(2L * 1024 * 1024 * 1024, WinCatalogHierarchyBuilder.ParseSize("2 GB"));
    }

    [Fact]
    public void UnescapeWinCatalogTokens_ReplacesSpecialCodes()
    {
        var escaped = "Catalog\\Folder with {@slash} slash and {@dslash} dslash and {@semicolon} semi";
        var unescaped = WinCatalogHierarchyBuilder.UnescapeWinCatalogTokens(escaped);

        Assert.Equal("Catalog\\Folder with / slash and // dslash and ; semi", unescaped);
    }

    [Fact]
    public void Profile_MapsLocalizedHeadersAccurately()
    {
        // English
        Assert.Equal(WinCatalogColumn.CatalogPath, WinCatalogProfile.MapColumn("Catalog Path"));
        Assert.Equal(WinCatalogColumn.FilePath, WinCatalogProfile.MapColumn("File Path"));
        Assert.Equal(WinCatalogColumn.Disk, WinCatalogProfile.MapColumn("Disk"));
        Assert.Equal(WinCatalogColumn.Size, WinCatalogProfile.MapColumn("Size"));

        // German
        Assert.Equal(WinCatalogColumn.CatalogPath, WinCatalogProfile.MapColumn("Katalogpfad"));
        Assert.Equal(WinCatalogColumn.FilePath, WinCatalogProfile.MapColumn("Dateipfad"));
        Assert.Equal(WinCatalogColumn.Disk, WinCatalogProfile.MapColumn("Datenträger"));
        Assert.Equal(WinCatalogColumn.Size, WinCatalogProfile.MapColumn("Dateigröße"));

        // Russian
        Assert.Equal(WinCatalogColumn.CatalogPath, WinCatalogProfile.MapColumn("Путь в каталоге"));
        Assert.Equal(WinCatalogColumn.FilePath, WinCatalogProfile.MapColumn("Путь к файлу"));
        Assert.Equal(WinCatalogColumn.Disk, WinCatalogProfile.MapColumn("Диск"));
        Assert.Equal(WinCatalogColumn.Size, WinCatalogProfile.MapColumn("Размер"));

        // French
        Assert.Equal(WinCatalogColumn.CatalogPath, WinCatalogProfile.MapColumn("Chemin du catalogue"));
        Assert.Equal(WinCatalogColumn.Disk, WinCatalogProfile.MapColumn("Disque"));
        Assert.Equal(WinCatalogColumn.Size, WinCatalogProfile.MapColumn("Taille"));

        // Spanish
        Assert.Equal(WinCatalogColumn.CatalogPath, WinCatalogProfile.MapColumn("Ruta del catálogo"));
        Assert.Equal(WinCatalogColumn.Disk, WinCatalogProfile.MapColumn("Disco"));
        Assert.Equal(WinCatalogColumn.Size, WinCatalogProfile.MapColumn("Tamaño"));
    }

    [Fact]
    public async Task ReadAsync_DecodesUtf8BomFixture()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "WinCatalogCsv", "wincatalog-utf8-bom.csv");
        await using var stream = File.OpenRead(fixturePath);

        var plugin = new WinCatalogCsvPlugin();
        var result = await plugin.ReadAsync(new SkyCD.SDK.Capabilities.FileFormats.FileFormatReadRequest
        {
            FormatId = "wincatalog-csv",
            Source = stream,
            FileName = "wincatalog-utf8-bom.csv"
        });

        Assert.True(result.Success, result.Error);
        var doc = Assert.IsType<WinCatalogCsvReportDocument>(result.Payload);
        Assert.Equal(3, doc.Summary.ImportedRecordsCount);
        Assert.Contains(doc.Rows, row => string.Equals(row["name"]?.ToString(), "Внешний диск", StringComparison.Ordinal));
        Assert.Contains(doc.Rows, row => string.Equals(row["name"]?.ToString(), "договор.pdf", StringComparison.Ordinal));
        Assert.Contains(doc.Rows, row => string.Equals(row["name"]?.ToString(), "лето.jpg", StringComparison.Ordinal));
    }
}
