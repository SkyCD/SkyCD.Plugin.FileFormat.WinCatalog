using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Import;

internal static class WinCatalogImportItems
{
    internal const string SummarySection = "skycd.wincatalog_import_summary";

    internal static IEnumerable<CatalogRecord> Create<TSummary>(
        IReadOnlyList<Dictionary<string, object?>> rows, TSummary summary, Dictionary<string, object?> metadata, CancellationToken cancellationToken)
    {
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = (string)row["nodeId"]!;
            var name = (string)row["name"]!;
            var kind = Enum.Parse<CatalogRecordKind>((string)row["kind"]!, ignoreCase: true);
            var size = Convert.ToInt64(row["sizeBytes"], CultureInfo.InvariantCulture);
            yield return new CatalogRecord(id, name, kind)
            {
                ParentId = row["parentId"] as string,
                Size = size,
                Properties = row.GetValueOrDefault("properties") as IReadOnlyDictionary<string, object?>
                    ?? ReadOnlyDictionary<string, object?>.Empty
            };
        }

        cancellationToken.ThrowIfCancellationRequested();
        metadata[SummarySection] = JsonSerializer.SerializeToElement(summary);
    }
}
