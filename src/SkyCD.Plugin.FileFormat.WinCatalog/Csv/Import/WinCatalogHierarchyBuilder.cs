using SkyCD.SDK.Properties;
using SkyCD.SDK.Capabilities.Catalog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Exceptions;
using SkyCD.Plugin.FileFormat.WinCatalog.Csv.Models;
using SkyCD.Plugin.FileFormat.WinCatalog.Models;
using SkyCD.Plugin.FileFormat.WinCatalog.Import;
using Humanizer;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Csv.Import;

/// <summary>
/// Reconstructs hierarchical catalog entries and metadata from WinCatalog CSV report rows.
/// </summary>
public static class WinCatalogHierarchyBuilder
{
    /// <summary>The label reported when no encoding was resolved for the report.</summary>
    private const string UnknownEncoding = "Unknown";

    public static WinCatalogCsvReportDocument Build(
        List<List<string>> rawRows,
        char delimiter,
        string? detectedEncoding = null)
    {
        if (rawRows.Count == 0)
        {
            throw new WinCatalogMissingHeaderException();
        }

        var headerRow = rawRows[0];
        if (headerRow.Count == 0 || headerRow.All(string.IsNullOrWhiteSpace))
        {
            throw new WinCatalogBlankHeaderException();
        }

        // Map column indices
        var columnMap = new Dictionary<WinCatalogColumn, int>();
        var unsupportedFields = new List<string>();

        for (var i = 0; i < headerRow.Count; i++)
        {
            var header = headerRow[i];
            var col = WinCatalogProfile.MapColumn(header);
            if (col != WinCatalogColumn.Unknown)
            {
                columnMap.TryAdd(col, i);
            }
            else if (!string.IsNullOrWhiteSpace(header))
            {
                unsupportedFields.Add(header.Trim());
            }
        }

        // Verify essential path columns
        if (!columnMap.ContainsKey(WinCatalogColumn.CatalogPath) &&
            !columnMap.ContainsKey(WinCatalogColumn.FilePath))
        {
            throw new WinCatalogMissingPathColumnException();
        }

        var totalRecords = rawRows.Count - 1;
        var skippedReasons = new List<string>();
        var skippedRecordsCount = 0;
        var importedRecordsCount = 0;

        var nodesById = new Dictionary<string, CatalogRecord>(StringComparer.Ordinal);
        var synthesizedFolderPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var rowIndex = 1; rowIndex < rawRows.Count; rowIndex++)
        {
            var row = rawRows[rowIndex];
            if (row.Count == 0 || (row.Count == 1 && string.IsNullOrWhiteSpace(row[0])))
            {
                continue;
            }

            try
            {
                ProcessRow(
                    row,
                    rowIndex,
                    columnMap,
                    nodesById,
                    synthesizedFolderPaths,
                    skippedReasons);

                importedRecordsCount++;
            }
            catch (Exception ex)
            {
                skippedRecordsCount++;
                skippedReasons.Add($"Row {rowIndex + 1}: {ex.Message}");
            }
        }

        // A report is partial if intermediate folders had to be synthesized (search results) or if any rows were skipped
        var isPartialReport = synthesizedFolderPaths.Count > 0 || skippedRecordsCount > 0;

        var summary = new WinCatalogCsvImportSummary(
            TotalRecordsRead: totalRecords,
            ImportedRecordsCount: importedRecordsCount,
            SkippedRecordsCount: skippedRecordsCount,
            IsPartialReport: isPartialReport,
            SkippedReasons: skippedReasons,
            UnsupportedFields: unsupportedFields,
            DetectedDelimiter: delimiter,
            DetectedColumns: headerRow,
            DetectedEncoding: detectedEncoding ?? UnknownEncoding);

        var rowsList = nodesById.Values.ToList();
        return new WinCatalogCsvReportDocument(rowsList, summary);
    }

    private static void ProcessRow(
        List<string> row,
        int rowIndex,
        Dictionary<WinCatalogColumn, int> columnMap,
        Dictionary<string, CatalogRecord> nodesById,
        HashSet<string> synthesizedFolderPaths,
        List<string> skippedReasons)
    {
        string? Read(WinCatalogColumn column) => GetValue(row, columnMap, column);

        var catalogPath = Read(WinCatalogColumn.CatalogPath);
        var filePath = Read(WinCatalogColumn.FilePath);
        if (catalogPath is null && filePath is null)
        {
            throw new WinCatalogRowPathMissingException();
        }

        if (columnMap.TryGetValue(WinCatalogColumn.PhysicalLocation, out var locationIndex) &&
            locationIndex < row.Count && Read(WinCatalogColumn.PhysicalLocation) is null)
        {
            skippedReasons.Add($"Row {rowIndex + 1}: blank Physical Location value was ignored.");
        }

        var disk = Read(WinCatalogColumn.Disk);
        var (mediaName, segments) = catalogPath is not null
            ? ReadCatalogPath(catalogPath, disk)
            : ReadFilePath(filePath!, disk);
        var isFolder = IsFolderType(Read(WinCatalogColumn.Type));
        var preferredName = (Read(WinCatalogColumn.Filename) ?? Read(WinCatalogColumn.Name))?.Trim();
        TimeSpan? displayDuration = null;
        if (catalogPath is null && !isFolder && segments.Count > 0 && preferredName is not null &&
            preferredName.StartsWith(segments[^1] + " (", StringComparison.OrdinalIgnoreCase) &&
            preferredName.EndsWith(')'))
        {
            var durationText = preferredName[(segments[^1].Length + 2)..^1];
            if (TimeSpan.TryParseExact(durationText, [@"m\:ss", @"mm\:ss", @"h\:mm\:ss", @"hh\:mm\:ss"],
                CultureInfo.InvariantCulture, out var duration))
            {
                // The path has the real name; the report's display suffix carries duration in seconds.
                preferredName = segments[^1];
                displayDuration = duration;
            }
        }

        var leafName = ResolveLeafName(segments, preferredName,
            isFolder && mediaName.Length > 0 ? mediaName : $"Item_{rowIndex}");

        var mediaId = mediaName.Length == 0 ? null : EnsureMedia(nodesById, mediaName, Read(WinCatalogColumn.VolumeLabel),
            Read(WinCatalogColumn.PhysicalLocation));
        var (parentId, parentPath) = EnsureFolders(nodesById, synthesizedFolderPaths, mediaId, mediaName, segments);
        var path = parentPath.Length == 0 ? leafName : $"{parentPath}/{leafName}";
        var kind = isFolder ? "folder" : "file";
        var recordKind = isFolder ? CatalogRecordKind.Folder : CatalogRecordKind.File;
        if (isFolder)
        {
            synthesizedFolderPaths.Remove(path);
        }

        var nodeId = $"{kind}:{path}";
        var properties = WinCatalogProperties.Build(Read);
        if (displayDuration is { } durationValue)
        {
            properties[KnownPropertyKeys.Duration] = durationValue.TotalSeconds;
        }

        nodesById[nodeId] = CreateNode(nodeId, parentId, recordKind, leafName,
            ParseSize(Read(WinCatalogColumn.Size)), properties);
    }

    private static (string MediaName, List<string> Segments) ReadCatalogPath(string catalogPath, string? disk)
    {
        var segments = SplitPath(UnescapeWinCatalogTokens(catalogPath));
        if (segments.Count > 0 && (segments[0].Equals("Catalog", StringComparison.OrdinalIgnoreCase) ||
                                   segments[0].Equals("Katalog", StringComparison.OrdinalIgnoreCase)))
        {
            segments.RemoveAt(0);
        }

        if (disk is null)
        {
            return (string.Empty, segments);
        }

        var mediaName = disk.Trim();
        if (segments.Count > 0 && segments[0].Equals(mediaName, StringComparison.OrdinalIgnoreCase))
        {
            segments.RemoveAt(0);
        }

        return (mediaName, segments);
    }

    private static (string MediaName, List<string> Segments) ReadFilePath(string filePath, string? disk)
    {
        var normalized = filePath.Replace('/', '\\').Trim();
        var segments = SplitPath(normalized);
        if (disk is null && normalized.StartsWith(@"\\", StringComparison.Ordinal) && segments.Count >= 2)
        {
            var share = $@"\\{segments[0]}\{segments[1]}";
            segments.RemoveRange(0, 2);
            return (share, segments);
        }

        if (disk is not null)
        {
            return (disk.Trim(), segments);
        }

        if (segments.Count > 0 && segments[0].Length == 2 &&
            char.IsLetter(segments[0][0]) && segments[0][1] == ':')
        {
            return (RemoveMediaName(segments), segments);
        }

        return (string.Empty, segments);
    }

    private static List<string> SplitPath(string path) =>
        path.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static string RemoveMediaName(List<string> segments)
    {
        if (segments.Count == 0)
        {
            return "Media";
        }

        var name = segments[0];
        segments.RemoveAt(0);
        return name;
    }

    private static string ResolveLeafName(List<string> segments, string? preferredName, string fallback)
    {
        if (preferredName is not null &&
            (segments.Count == 0 || !segments[^1].Equals(preferredName, StringComparison.OrdinalIgnoreCase)))
        {
            return preferredName;
        }

        if (segments.Count == 0)
        {
            return fallback;
        }

        var leafName = segments[^1];
        segments.RemoveAt(segments.Count - 1);
        return leafName;
    }

    private static string EnsureMedia(Dictionary<string, CatalogRecord> nodesById,
        string name, string? volumeLabel, string? location)
    {
        var id = $"media:{name}";
        if (!nodesById.ContainsKey(id))
        {
            var properties = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            if (volumeLabel is not null)
            {
                properties[KnownPropertyKeys.VolumeLabel] = volumeLabel;
            }

            if (location is not null)
            {
                properties[KnownPropertyKeys.ItemLocation] = new ItemLocation { Name = location };
            }

            nodesById[id] = CreateNode(id, null, CatalogRecordKind.Media, name, 0, properties);
        }

        return id;
    }

    private static (string? ParentId, string ParentPath) EnsureFolders(
        Dictionary<string, CatalogRecord> nodesById,
        HashSet<string> synthesizedFolderPaths,
        string? parentId,
        string parentPath,
        List<string> segments)
    {
        foreach (var name in segments)
        {
            parentPath = parentPath.Length == 0 ? name : $"{parentPath}/{name}";
            var id = $"folder:{parentPath}";
            if (!nodesById.ContainsKey(id))
            {
                synthesizedFolderPaths.Add(parentPath);
                nodesById[id] = CreateNode(id, parentId, CatalogRecordKind.Folder, name, 0,
                    new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase));
            }

            parentId = id;
        }

        return (parentId, parentPath);
    }

    private static CatalogRecord CreateNode(string id, string? parentId, CatalogRecordKind recordKind, string name,
        long size, Dictionary<string, object?> properties) => new CatalogRecord(id, name, recordKind)
        {
            ParentId = parentId,
            Size = size,
            Properties = properties
        };

    public static long ParseSize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 0L;
        }

        var trimmed = raw.Trim();

        // Check unit suffix
        var unitMatch = Regex.Match(trimmed, @"^([0-9.,\s]+)\s*([a-zA-Z]+)$");
        if (unitMatch.Success)
        {
            var numberPart = unitMatch.Groups[1].Value.Trim().Replace(" ", string.Empty);
            var unit = unitMatch.Groups[2].Value.Trim().ToUpperInvariant();

            // European comma decimal separator e.g. "12,5 MB"
            if (numberPart.Contains(',') && !numberPart.Contains('.'))
            {
                numberPart = numberPart.Replace(',', '.');
            }
            else if (numberPart.Contains(',') && numberPart.Contains('.'))
            {
                // Grouping separators e.g. "1,048.5"
                if (numberPart.LastIndexOf('.') > numberPart.LastIndexOf(','))
                {
                    numberPart = numberPart.Replace(",", string.Empty);
                }
                else
                {
                    numberPart = numberPart.Replace(".", string.Empty).Replace(',', '.');
                }
            }

            if (double.TryParse(numberPart, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedValue))
            {
                var multiplier = unit switch
                {
                    "TB" or "T" => (long)1.Terabytes().Bytes,
                    "GB" or "G" => (long)1.Gigabytes().Bytes,
                    "MB" or "M" => (long)1.Megabytes().Bytes,
                    "KB" or "K" => (long)1.Kilobytes().Bytes,
                    "B" or "BYTE" or "BYTES" => 1L,
                    _ => 1L
                };

                return (long)Math.Round(parsedValue * multiplier);
            }
        }

        // Clean integer formats: remove spaces, dots or commas used as thousand separators
        var digitsOnly = Regex.Replace(trimmed, @"[^\d]", string.Empty);
        return long.TryParse(digitsOnly, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) ? size : 0L;
    }

    public static string UnescapeWinCatalogTokens(string path)
    {
        return path
            .Replace("{@slash}", "/", StringComparison.OrdinalIgnoreCase)
            .Replace("{@dslash}", "//", StringComparison.OrdinalIgnoreCase)
            .Replace("{@semicolon}", ";", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsFolderType(string? type)
    {
        if (string.IsNullOrWhiteSpace(type)) return false;
        var lower = type.Trim().ToLowerInvariant();
        return lower is "file folder" or "folder" or "directory" or "ordner" or "dossier" or "carpeta" or "папка" or "cartella";
    }

    private static string? GetValue(List<string> row, Dictionary<WinCatalogColumn, int> map, WinCatalogColumn col)
    {
        if (map.TryGetValue(col, out var index) && index < row.Count)
        {
            var val = row[index];
            return string.IsNullOrWhiteSpace(val) ? null : val;
        }

        return null;
    }
}
