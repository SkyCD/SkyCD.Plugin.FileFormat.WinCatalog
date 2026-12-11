using System.Collections;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Native.Models;

/// <summary>
/// Structured document representing a native WinCatalog catalog import.
/// Node rows use the shared flat contract
/// (<c>nodeId</c>/<c>parentId</c>/<c>kind</c>/<c>name</c>/<c>sizeBytes</c>/<c>properties</c>).
/// </summary>
public sealed class WinCatalogNativeReportDocument : IReadOnlyList<CatalogRecord>
{
    private readonly IReadOnlyList<CatalogRecord> rows;

    public WinCatalogNativeReportDocument(
        IReadOnlyList<CatalogRecord> rows,
        WinCatalogNativeImportSummary summary)
    {
        this.rows = rows;
        Summary = summary;
    }

    public WinCatalogNativeImportSummary Summary { get; }

    public IReadOnlyList<CatalogRecord> Rows => rows;

    public int Count => rows.Count;

    public CatalogRecord this[int index] => rows[index];

    public IEnumerator<CatalogRecord> GetEnumerator() => rows.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => rows.GetEnumerator();
}
