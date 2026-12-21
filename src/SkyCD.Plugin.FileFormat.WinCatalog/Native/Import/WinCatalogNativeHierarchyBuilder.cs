using SkyCD.SDK.Database.Catalog.Properties;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Plugin.FileFormat.WinCatalog.Import;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Models;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Parsing;


namespace SkyCD.Plugin.FileFormat.WinCatalog.Native.Import;

/// <summary>
/// Reconstructs media/folder/file hierarchy from generic native catalog rows.
/// </summary>
public static class WinCatalogNativeHierarchyBuilder
{
    public static WinCatalogNativeReportDocument Build(
        WinCatalogNativeReader.Snapshot snapshot, string fileStem)
    {
        if (snapshot.NativeRows is { } rows)
        {
            return new WinCatalogNativeReportDocument(rows.ToList(), CreateSummary(snapshot, rows.Count, rows.Count, []));
        }

        var mediaName = string.IsNullOrWhiteSpace(fileStem) ? "WinCatalog" : fileStem.Trim();
        var nodesById = new Dictionary<string, CatalogItem>(StringComparer.Ordinal);
        var skippedReasons = new List<string>();
        var imported = 0;

        foreach (var record in snapshot.Records)
        {
            try
            {
                var segments = SplitPath(record.FullPath) ?? SplitPath(record.FilePath) ?? SplitPath(record.ParentPath);
                var folderSegments = new List<string>();
                string leafName = record.Name;
                if (segments is { Count: > 0 })
                {
                    if (segments[^1].Equals(record.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        folderSegments = segments.Take(segments.Count - 1).ToList();
                    }
                    else
                    {
                        folderSegments = segments;
                    }
                }

                var parentId = EnsureFolders(nodesById, mediaName, folderSegments, snapshot.SchemaVersion);
                var kind = record.Kind == "folder" ? "folder" : "file";
                var recordKind = record.Kind == "folder" ? CatalogItemKind.Folder : CatalogItemKind.File;
                var nodeId = $"{(kind == "folder" ? "folder" : "file")}:{mediaName}/{string.Join("/", folderSegments.Append(leafName))}";
                if (nodesById.ContainsKey(nodeId))
                {
                    nodeId = $"{nodeId}#{imported}";
                }

                var properties = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                if (!string.IsNullOrWhiteSpace(record.FullPath))
                {
                    properties[WinCatalogProperties.CatalogPath] = record.FullPath;
                }

                if (!string.IsNullOrWhiteSpace(record.FilePath))
                {
                    properties[KnownPropertyKeys.FullName] = record.FilePath;
                }

                if (!string.IsNullOrWhiteSpace(record.Comment))
                {
                    properties[KnownPropertyKeys.Comment] = record.Comment;
                }

                if (!string.IsNullOrWhiteSpace(record.Tags))
                {
                    properties[KnownPropertyKeys.Tags] = record.Tags;
                }

                if (!string.IsNullOrWhiteSpace(record.Created))
                {
                    properties[KnownPropertyKeys.CreationTime] = record.Created;
                }

                if (!string.IsNullOrWhiteSpace(record.Modified))
                {
                    properties[KnownPropertyKeys.LastWriteTime] = record.Modified;
                }

                properties["WinCatalogTable"] = record.Table;
                if (parentId is null)
                {
                    AddSourceProperties(properties, snapshot.SchemaVersion);
                }

                nodesById[nodeId] = new CatalogItem(nodeId, leafName, recordKind)
                {
                    ParentId = parentId,
                    Size = record.Size,
                    Properties = new SkyCD.SDK.Database.Catalog.Properties.PropertiesCollection(properties)
                };
                imported++;
            }
            catch (Exception ex)
            {
                skippedReasons.Add($"{record.Table}/{record.Name}: {ex.Message}");
            }
        }

        return new WinCatalogNativeReportDocument(nodesById.Values.ToList(),
            CreateSummary(snapshot, snapshot.Records.Count, imported, skippedReasons));
    }

    private static WinCatalogNativeImportSummary CreateSummary(
        WinCatalogNativeReader.Snapshot snapshot, int totalRecords, int imported, List<string> skippedReasons) =>
        new(
            TotalRecordsRead: totalRecords,
            ImportedRecordsCount: imported,
            SkippedRecordsCount: skippedReasons.Count,
            IsPartialReport: skippedReasons.Count > 0,
            SkippedReasons: skippedReasons,
            UnsupportedFields: ["Thumbnails", "Icons", "SearchHistory", "CatalogSettings"],
            DetectedTables: snapshot.Tables.Select(t => t.Name).ToList(),
            DetectedSchema: snapshot.SchemaVersion ?? "unknown");

    private static string? EnsureFolders(
        Dictionary<string, CatalogItem> nodesById,
        string mediaName,
        List<string> folderSegments,
        string? schemaVersion)
    {
        string? currentParentId = null;
        var currentPath = mediaName;
        foreach (var folder in folderSegments)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                continue;
            }

            currentPath = $"{currentPath}/{folder}";
            var folderId = $"folder:{currentPath}";
            if (!nodesById.ContainsKey(folderId))
            {
                var properties = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                if (currentParentId is null)
                {
                    AddSourceProperties(properties, schemaVersion);
                }
                nodesById[folderId] = new CatalogItem(folderId, folder, CatalogItemKind.Folder)
                {
                    ParentId = currentParentId,
                    Size = 0,
                    Properties = new SkyCD.SDK.Database.Catalog.Properties.PropertiesCollection(properties)
                };
            }

            currentParentId = folderId;
        }

        return currentParentId;
    }

    private static void AddSourceProperties(Dictionary<string, object?> properties, string? schemaVersion)
    {
        properties["WinCatalogSource"] = "native";
        properties["WinCatalogSchema"] = schemaVersion ?? "unknown";
    }

    private static List<string>? SplitPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return path.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }
}
