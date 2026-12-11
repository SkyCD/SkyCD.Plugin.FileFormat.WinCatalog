using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Import;

internal static class WinCatalogImportItems
{
    internal const string SummarySection = "skycd.wincatalog_import_summary";

    internal static IEnumerable<CatalogRecord> Create<TSummary>(
        IReadOnlyList<CatalogRecord> records, TSummary summary, Dictionary<string, object?> metadata, CancellationToken cancellationToken)
    {
        if (records.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return new CatalogRecord("library", "Library", CatalogRecordKind.Folder);
        }

        foreach (var record in records)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return record.ParentId is null ? record with { ParentId = "library" } : record;
        }

        cancellationToken.ThrowIfCancellationRequested();
        metadata[SummarySection] = JsonSerializer.SerializeToElement(summary);
    }
}
