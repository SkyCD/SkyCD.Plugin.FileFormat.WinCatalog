using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.WinCatalog.Import;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Plugin.FileFormat.WinCatalog.Xml.Exceptions;
using SkyCD.Plugin.FileFormat.WinCatalog.Xml.Import;
using SkyCD.Plugin.FileFormat.WinCatalog.Xml.Parsing;

using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.Detection;
using SkyCD.SDK.FileFormats.Reading;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Xml;

/// <summary>
/// File format capability plugin for importing WinCatalog XML reports (read-only).
/// </summary>
public sealed class WinCatalogXmlPlugin : IFileReaderCapability, IContentAwareFileFormatCapability
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "wincatalog-xml",
            DisplayName: "WinCatalog XML Report",
            Extensions: [".xml"],
            MimeTypes: ["text/xml", "application/xml", "application/vnd.wincatalog.xml"],
            CanRead: true,
            CanWrite: false);

    /// <summary>
    /// Inspects the stream content to verify if it represents a WinCatalog XML report.
    /// Preserves the stream position.
    /// </summary>
    public bool CanHandleContent(Stream stream, string? fileName = null)
    {
        if (!stream.CanRead)
        {
            return false;
        }

        var initialPosition = stream.CanSeek ? stream.Position : -1;
        try
        {
            return WinCatalogXmlRecognizer.IsWinCatalogXml(stream);
        }
        catch
        {
            return false;
        }
        finally
        {
            if (initialPosition >= 0 && stream.CanSeek)
            {
                stream.Position = initialPosition;
            }
        }
    }

    public async Task ReadAsync(string sourcePath, ICatalog catalog, CancellationToken cancellationToken = default)
    {
        var metadata = new Dictionary<string, object?>(StringComparer.Ordinal);
        await catalog.Items.ReplaceAsync(ReadRecordsAsync(sourcePath, metadata, cancellationToken), cancellationToken);
        foreach (var (name, value) in metadata)
        {
            catalog.Properties[name] = value;
        }
    }

    private async IAsyncEnumerable<CatalogItem> ReadRecordsAsync(string sourcePath,
        Dictionary<string, object?> metadata, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var source = File.OpenRead(sourcePath);
        if (!CanHandleContent(source))
        {
            throw new WinCatalogXmlRootException();
        }

        var parseResult = WinCatalogXmlParser.Parse(source, cancellationToken);

        var document = WinCatalogXmlHierarchyBuilder.Compose(parseResult);
        foreach (var item in WinCatalogImportItems.Create(document.Rows, document.Summary, metadata, cancellationToken))
        {
            yield return item;
        }

    }
}
