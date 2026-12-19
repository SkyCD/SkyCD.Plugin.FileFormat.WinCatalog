using System.Collections;
using SkyCD.SDK.Models;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Csv.Models;

/// <summary>
/// Structured document representing a WinCatalog CSV report import, containing
/// both reconstructed catalog nodes and the execution summary.
/// </summary>
public sealed class WinCatalogCsvReportDocument : IReadOnlyList<CatalogItem>
{
    private readonly IReadOnlyList<CatalogItem> rows;

    public WinCatalogCsvReportDocument(
        IReadOnlyList<CatalogItem> rows,
        WinCatalogCsvImportSummary summary)
    {
        this.rows = rows;
        Summary = summary;
    }

    /// <summary>
    /// Gets the import execution summary.
    /// </summary>
    public WinCatalogCsvImportSummary Summary { get; }

    /// <summary>
    /// Gets the reconstructed node dictionaries.
    /// </summary>
    public IReadOnlyList<CatalogItem> Rows => rows;

    public int Count => rows.Count;

    public CatalogItem this[int index] => rows[index];

    public IEnumerator<CatalogItem> GetEnumerator() => rows.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => rows.GetEnumerator();
}
