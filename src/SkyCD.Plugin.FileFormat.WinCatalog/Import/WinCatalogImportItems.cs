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
        foreach (var record in records)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return record;
        }

        cancellationToken.ThrowIfCancellationRequested();
        metadata[SummarySection] = JsonSerializer.SerializeToElement(summary);
    }
}
