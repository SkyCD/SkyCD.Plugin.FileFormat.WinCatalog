using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Text.Encodings;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Exceptions;
using CsvHelper;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Import;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Models;
using SkyCD.Plugin.FileFormat.WinCatalog.Models;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Csv;

/// <summary>
/// File format capability plugin for importing WinCatalog CSV reports.
/// </summary>
public sealed class WinCatalogCsvPlugin : IFileFormatPluginCapability, IContentAwareFileFormatCapability
{
    private static readonly string[] GenericCsvHeaders = ["NodeId", "ParentId", "Kind", "Name", "SizeBytes"];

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
            var encoding = LegacyEncodingDetector.Detect(data);
            if (encoding is null)
            {
                return false;
            }

            using var csv = OpenCsv(encoding.Decode(data));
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

    public async Task<FileFormatReadResult> ReadAsync(
        FileFormatReadRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await ReadAllBytesAsync(request.Source, cancellationToken);
            var encoding = LegacyEncodingDetector.Detect(data);
            if (encoding is null)
            {
                throw new WinCatalogUnsupportedEncodingException();
            }

            request.Progress?.Report(10);

            using var csv = OpenCsv(encoding.Decode(data));
            var rows = new List<List<string>>();
            while (await csv.ReadAsync(cancellationToken))
            {
                rows.Add(ReadFields(csv));
            }

            request.Progress?.Report(50);

            if (rows.Count == 0)
            {
                throw new WinCatalogCorruptHeaderException();
            }

            var document = WinCatalogHierarchyBuilder.Build(rows, csv.Separator, encoding.DisplayName);
            request.Progress?.Report(100);

            return new FileFormatReadResult
            {
                Success = true,
                Payload = document
            };
        }
        catch (DecoderFallbackException)
        {
            return new FileFormatReadResult
            {
                Success = false,
                Error = new WinCatalogUnsupportedEncodingException().Message
            };
        }
        catch (Exception exception)
        {
            return new FileFormatReadResult
            {
                Success = false,
                Error = exception.Message
            };
        }
    }

    public Task<FileFormatWriteResult> WriteAsync(
        FileFormatWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new FileFormatWriteResult
        {
            Success = false,
            Error = "WinCatalog CSV export is not supported. Format is read-only."
        });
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

    private static async Task<byte[]> ReadAllBytesAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }
}
