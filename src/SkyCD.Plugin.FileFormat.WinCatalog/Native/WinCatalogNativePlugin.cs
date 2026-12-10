using SkyCD.Plugin.FileFormat.WinCatalog.Import;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Exceptions;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Import;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Parsing;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.SDK.Services;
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
public sealed class WinCatalogNativePlugin(IPluginTemporaryFileService temporaryFiles) : IFileReader, IContentAwareFileFormatCapability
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

    public FileReadResult ReadAsync(string sourcePath, CancellationToken cancellationToken = default)
    {
        var metadata = new Dictionary<string, object?>(StringComparer.Ordinal);
        return new FileReadResult(ReadRecordsAsync(sourcePath, metadata, cancellationToken),
            new ReadOnlyDictionary<string, object?>(metadata));
    }

    private async IAsyncEnumerable<CatalogRecord> ReadRecordsAsync(string sourcePath,
        Dictionary<string, object?> metadata, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        WinCatalogNativeRecognizer.ThrowIfLegacyProfile(sourcePath);
        await using var source = File.OpenRead(sourcePath);
        if (!CanHandleContent(source, sourcePath))
        {
            throw new WinCatalogNativeUnsupportedSchemaException("not a WinCatalog native catalog database.");
        }

        var snapshot = await WinCatalogNativeReader.ReadAsync(source, temporaryFiles, null, cancellationToken);


        var document = WinCatalogNativeHierarchyBuilder.Build(snapshot, Path.GetFileNameWithoutExtension(sourcePath));
        foreach (var item in WinCatalogImportItems.Create(document.Rows, document.Summary, metadata, cancellationToken))
        {
            yield return item;
        }

    }
}
