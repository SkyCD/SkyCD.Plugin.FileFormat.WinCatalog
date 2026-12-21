using System.Threading.Tasks;
using CsvHelper;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Exceptions;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Import;
using SkyCD.Plugin.FileFormat.WinCatalog.Import;
using SkyCD.Plugin.FileFormat.WinCatalog.Models;

using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.Detection;
using SkyCD.SDK.FileFormats.Reading;
using SkyCD.Text.Encodings;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Csv;

/// <summary>
/// File format capability plugin for importing WinCatalog CSV reports.
/// </summary>
public sealed class WinCatalogCsvPlugin : IFileReaderCapability, IContentAwareFileFormatCapability
{
    private static readonly string[] GenericCsvHeaders = ["NodeId", "ParentId", "Kind", "Name", "SizeBytes"];

    private static ReadOnlySpan<byte> NarrowReportHeader => "\"Name\",\"Comments\",\"Type\",\"Size\",\"File path\"\r\n"u8;

    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "wincatalog-csv",
            DisplayName: "WinCatalog CSV Report",
            Extensions: [".csv"],
            MimeTypes: ["text/csv", "application/vnd.wincatalog.csv"],
            CanRead: true,
            CanWrite: false);

    /// <summary>
    /// Inspects the stream content to verify if it represents a WinCatalog CSV report.
    /// Preserves the stream position.
    /// </summary>
    /// <remarks>
    /// The report is decoded with the same profile resolution the import uses, so a report is never recognised
    /// under one encoding and imported under another.
    /// </remarks>
    public bool CanHandleContent(Stream stream, string? fileName = null)
    {
        if (!stream.CanRead)
        {
            return false;
        }

        var initialPosition = stream.CanSeek ? stream.Position : -1;
        try
        {
            var data = ReadAllBytes(stream);
            var text = DecodeReport(data, out _);
            using var csv = OpenCsv(text);
            if (!csv.Read())
            {
                return false;
            }

            var headerFields = ReadFields(csv);
            // Must NOT match SkyCD generic CSV
            if (GenericCsvHeaders.SequenceEqual(headerFields, StringComparer.OrdinalIgnoreCase))
            {
                return false;
            }

            var hasCatalogPath = false;
            var hasFilePath = false;
            var otherWinCatalogColumnsCount = 0;

            foreach (var field in headerFields)
            {
                var col = WinCatalogProfile.MapColumn(field);
                switch (col)
                {
                    case WinCatalogColumn.CatalogPath:
                        hasCatalogPath = true;
                        break;
                    case WinCatalogColumn.FilePath:
                        hasFilePath = true;
                        break;
                    case WinCatalogColumn.Disk:
                    case WinCatalogColumn.VolumeLabel:
                    case WinCatalogColumn.Comments:
                    case WinCatalogColumn.Tags:
                    case WinCatalogColumn.Rating:
                    case WinCatalogColumn.MD5:
                    case WinCatalogColumn.SHA256:
                    case WinCatalogColumn.Blake2:
                    case WinCatalogColumn.CRC32:
                    case WinCatalogColumn.PhysicalLocation:
                    case WinCatalogColumn.Ext:
                    case WinCatalogColumn.Size:
                    case WinCatalogColumn.Modified:
                    case WinCatalogColumn.Created:
                        otherWinCatalogColumnsCount++;
                        break;
                }
            }

            if (hasCatalogPath)
            {
                return true;
            }

            if (hasFilePath && otherWinCatalogColumnsCount >= 1)
            {
                return true;
            }

            return false;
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
        var data = await File.ReadAllBytesAsync(sourcePath, cancellationToken);
        var text = DecodeReport(data, out var encodingName);
        using var csv = OpenCsv(text);
        var rows = new List<List<string>>();
        while (await csv.ReadAsync(cancellationToken))
        {
            rows.Add(ReadFields(csv));
        }

        if (rows.Count == 0)
        {
            throw new WinCatalogUnrecognizedHeaderException();
        }

        var document = WinCatalogHierarchyBuilder.Build(rows, csv.Separator, encodingName);
        foreach (var item in WinCatalogImportItems.Create(document.Rows, document.Summary, metadata, cancellationToken))
        {
            yield return item;
        }
    }

    private static string DecodeReport(byte[] data, out string encodingName)
    {
        // This UTF-8 report profile can contain raw scanned file bytes in quoted comments.
        // Its NUL bytes distinguish that export from the ordinary legacy-encoded reports.
        if (data.AsSpan().StartsWith(NarrowReportHeader) && data.AsSpan().Contains((byte)0))
        {
            encodingName = "UTF-8";
            return Encoding.UTF8.GetString(data);
        }

        var encoding = LegacyEncodingDetector.Detect(data) ?? throw new WinCatalogUnsupportedEncodingException();
        encodingName = encoding.DisplayName;
        try
        {
            return encoding.Decode(data);
        }
        catch (DecoderFallbackException)
        {
            throw new WinCatalogUnsupportedEncodingException();
        }
    }

    private static CsvReader OpenCsv(string text)
    {
        var normalizedText = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return CsvReader.Create(new StringReader(normalizedText), new CsvReaderOptions
        {
            DetectSeparatorHint = false,
            HasHeader = false,
            SkipEmptyLines = true,
            MalformedData = CsvMalformedDataHandling.Recover,
            AllowLineBreaksInQuotes = true,
            ShouldSkipRecord = static row => row.FieldCount == 1 && string.IsNullOrWhiteSpace(row.GetString(0))
        }, leaveOpen: false);
    }

    private static List<string> ReadFields(CsvReader reader) =>
        Enumerable.Range(0, reader.FieldCount).Select(reader.GetString).ToList();

    private static byte[] ReadAllBytes(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
