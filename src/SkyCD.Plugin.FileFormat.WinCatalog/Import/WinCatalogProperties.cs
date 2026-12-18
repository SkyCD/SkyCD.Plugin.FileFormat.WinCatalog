using System;
using System.Collections.Generic;
using System.Globalization;
using SkyCD.Plugin.FileFormat.WinCatalog.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Properties;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Import;

internal static class WinCatalogProperties
{
    internal const string CatalogPath = "win_catalog_path";
    internal const string ItemLocation = "skycd.item_location";

    internal static Dictionary<string, object?> Build(Func<WinCatalogColumn, string?> read)
    {
        var properties = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        Add(CatalogPath, read(WinCatalogColumn.CatalogPath));
        Add(KnownPropertyKeys.FullName, read(WinCatalogColumn.FilePath));
        AddDate(KnownPropertyKeys.CreationTime, read(WinCatalogColumn.Created));
        AddDate(KnownPropertyKeys.LastWriteTime, read(WinCatalogColumn.Modified));
        Add(KnownPropertyKeys.Comment, read(WinCatalogColumn.Comments));
        Add(KnownPropertyKeys.Tags, read(WinCatalogColumn.Tags));
        Add(KnownPropertyKeys.Rating, read(WinCatalogColumn.Rating));
        Add(KnownPropertyKeys.VolumeLabel, read(WinCatalogColumn.VolumeLabel));
        Add("MD5", read(WinCatalogColumn.MD5));
        Add("SHA256", read(WinCatalogColumn.SHA256));
        Add("Blake2", read(WinCatalogColumn.Blake2));
        Add("CRC32", read(WinCatalogColumn.CRC32));
        if (read(WinCatalogColumn.PhysicalLocation) is { } location && !string.IsNullOrWhiteSpace(location))
        {
            properties[ItemLocation] = new Dictionary<string, object?> { ["name"] = location };
        }

        return properties;

        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                properties[key] = value;
            }
        }

        void AddDate(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                properties[key] = NormalizeDate(value);
            }
        }
    }

    private static string NormalizeDate(string raw)
    {
        var trimmed = raw.Trim();
        if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dto))
        {
            return dto.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        // Try European format dd.MM.yyyy HH:mm:ss
        if (DateTimeOffset.TryParse(trimmed, new CultureInfo("de-DE"), DateTimeStyles.None, out dto))
        {
            return dto.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        return trimmed;
    }
}
