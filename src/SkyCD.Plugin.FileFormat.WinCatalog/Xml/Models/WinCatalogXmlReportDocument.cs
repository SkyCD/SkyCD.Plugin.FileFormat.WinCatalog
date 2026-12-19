using System.Collections;
using SkyCD.SDK.Models;
using System.Collections.Generic;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Models;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Xml.Models;

/// <summary>
/// Structured document representing a WinCatalog XML report import, containing both
/// reconstructed catalog nodes and the execution summary. Node rows use the same
/// payload contract as the WinCatalog CSV importer.
/// </summary>
public sealed class WinCatalogXmlReportDocument : IReadOnlyList<CatalogItem>
{
    private readonly IReadOnlyList<CatalogItem> rows;

    public WinCatalogXmlReportDocument(
        IReadOnlyList<CatalogItem> rows,
        WinCatalogXmlImportSummary summary)
    {
        this.rows = rows;
        Summary = summary;
    }

    public static WinCatalogXmlReportDocument FromCsv(WinCatalogCsvReportDocument csvDocument, WinCatalogXmlImportSummary summary)
    {
        return new WinCatalogXmlReportDocument(csvDocument, summary);
    }

    /// <summary>
    /// Gets the import execution summary.
    /// </summary>
    public WinCatalogXmlImportSummary Summary { get; }

    /// <summary>
    /// Gets the reconstructed node dictionaries.
    /// </summary>
    public IReadOnlyList<CatalogItem> Rows => rows;

    public int Count => rows.Count;

    public CatalogItem this[int index] => rows[index];

    public IEnumerator<CatalogItem> GetEnumerator() => rows.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => rows.GetEnumerator();
}
