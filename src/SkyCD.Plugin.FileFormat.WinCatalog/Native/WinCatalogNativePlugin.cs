using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.WinCatalog.Import;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Exceptions;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Import;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Parsing;

using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.Detection;
using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileSystem.Temporary;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Native;

/// <summary>
/// Read-only file format capability for native WinCatalog catalog databases
/// (<c>.w3cat</c>). Legacy collection profiles (<c>.wcat</c>, <c>.wca</c>,
/// <c>.wcl</c>) are recognized by extension only to produce an actionable
/// diagnostic; they are never parsed as <c>.w3cat</c>.
/// </summary>
public sealed class WinCatalogNativePlugin(ITemporaryFileService temporaryFiles) : IFileReaderCapability, IContentAwareFileFormatCapability
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "wincatalog-native",
            DisplayName: "WinCatalog Native Catalog (*.w3cat)",
            Extensions: [".w3cat", ".wcat", ".wca", ".wcl"],
            MimeTypes: ["application/x-sqlite3", "application/vnd.wincatalog.catalog"],
            CanRead: true,
            CanWrite: false);

    public bool CanHandleContent(Stream stream, string? fileName = null)
    {
        if (!stream.CanRead)
        {
            return false;
        }

        var initialPosition = stream.CanSeek ? stream.Position : -1;
        try
        {
            return WinCatalogNativeRecognizer.IsWinCatalogNative(stream, fileName);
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
        WinCatalogNativeRecognizer.ThrowIfLegacyProfile(sourcePath);
        await using var source = File.OpenRead(sourcePath);
        if (!CanHandleContent(source, sourcePath))
        {
            throw new WinCatalogNativeSignatureMismatchException();
        }

        var snapshot = await WinCatalogNativeReader.ReadAsync(source, temporaryFiles, null, cancellationToken);


        var document = WinCatalogNativeHierarchyBuilder.Build(snapshot, Path.GetFileNameWithoutExtension(sourcePath));
        foreach (var item in WinCatalogImportItems.Create(document.Rows, document.Summary, metadata, cancellationToken))
        {
            yield return item;
        }

    }
}
