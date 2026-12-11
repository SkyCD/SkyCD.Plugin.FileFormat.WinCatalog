using System.Collections;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Csv.Models;

/// <summary>
/// Structured document representing a WinCatalog CSV report import, containing
/// both reconstructed catalog nodes and the execution summary.
/// </summary>
public sealed class WinCatalogCsvReportDocument : IReadOnlyList<CatalogRecord>
{
    private readonly IReadOnlyList<CatalogRecord> rows;

    public WinCatalogCsvReportDocument(
        IReadOnlyList<CatalogRecord> rows,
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
    public IReadOnlyList<CatalogRecord> Rows => rows;

    public int Count => rows.Count;

    public CatalogRecord this[int index] => rows[index];

    public IEnumerator<CatalogRecord> GetEnumerator() => rows.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => rows.GetEnumerator();
}
