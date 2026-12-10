using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Models;
using SkyCD.Plugin.FileFormat.WinCatalog.Import;
using SkyCD.Plugin.FileFormat.WinCatalog.Native;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Models;
using SkyCD.Plugin.FileFormat.WinCatalog.Xml;
using SkyCD.Plugin.FileFormat.WinCatalog.Xml.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Tests;

internal static class WinCatalogReaderFixture
{
    internal static Task<WinCatalogReadReport<WinCatalogCsvImportSummary>> ReadAsync(
        WinCatalogCsvPlugin reader, Stream stream, string fileName = "report.csv") =>
        ReadAsync<WinCatalogCsvImportSummary>(reader, stream, fileName);

    internal static Task<WinCatalogReadReport<WinCatalogXmlImportSummary>> ReadAsync(
        WinCatalogXmlPlugin reader, Stream stream, string fileName = "report.xml") =>
        ReadAsync<WinCatalogXmlImportSummary>(reader, stream, fileName);

    internal static Task<WinCatalogReadReport<WinCatalogNativeImportSummary>> ReadAsync(
        WinCatalogNativePlugin reader, Stream stream, string fileName = "catalog.w3cat",
        CancellationToken cancellationToken = default) =>
        ReadAsync<WinCatalogNativeImportSummary>(reader, stream, fileName, cancellationToken);

    internal static async Task<WinCatalogReadReport<TSummary>> ReadAsync<TSummary>(IFileReader reader, string path,
        CancellationToken cancellationToken = default)
    {
        var (records, metadata) = reader.ReadAsync(path, cancellationToken);
        var items = await records.ToArrayAsync(cancellationToken);
        var summary = Assert.Single(metadata);
        Assert.Equal(WinCatalogImportItems.SummarySection, summary.Key);
        var report = Assert.IsType<JsonElement>(summary.Value).Deserialize<TSummary>();
        Assert.NotNull(report);
        return new WinCatalogReadReport<TSummary>(items, report);
    }

    private static async Task<WinCatalogReadReport<TSummary>> ReadAsync<TSummary>(IFileReader reader,
        Stream stream, string fileName, CancellationToken cancellationToken = default)
    {
        using var workspace = new TestWorkspace();
        var path = workspace.GetPath(fileName);
        await using (var file = File.Create(path))
        {
            await stream.CopyToAsync(file);
        }

        return await ReadAsync<TSummary>(reader, path, cancellationToken);
    }
}

internal sealed record WinCatalogReadReport<TSummary>(IReadOnlyList<CatalogRecord> Rows, TSummary Summary);
