using System;
using SkyCD.SDK.Database.Catalog.Items;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using SkyCD.Plugin.FileFormat.WinCatalog.Native.Exceptions;

using SkyCD.SDK.Database.Catalog.Properties;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Native.Parsing;

internal static class WinCatalogW3SchemaReader
{
    private const int DirectoryAttribute = 0x10;

    internal static bool Matches(IEnumerable<WinCatalogNativeReader.TableSnapshot> tables)
    {
        var names = tables.Select(table => table.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return names.Contains("w3_items") && names.Contains("w3_decent") &&
               names.Contains("w3_fileInfo") && names.Contains("w3_volumeInfo");
    }

    internal static async Task<IReadOnlyList<CatalogItem>> ReadAsync(
        SqliteConnection connection, CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        // The adjacency table preserves the actual parents, including the archive's member files.
        // Special application roots (types 150–155) are filtered out by the supported type list.
        command.CommandText = """
            SELECT item.id, parent.id, item.name, item.itype, volume.id_item, volume.root_path,
                   CAST(file.size AS INTEGER), file.date_create, file.date_change, item.comments,
                   file.md5, file.crc32, CAST(file.fileflags AS INTEGER)
            FROM w3_items AS item
            LEFT JOIN w3_fileInfo AS file ON file.id_item = item.id
            LEFT JOIN w3_volumeInfo AS volume ON volume.id_item = item.id
            LEFT JOIN w3_decent AS tree ON tree.id_item = item.id
            LEFT JOIN w3_items AS parent ON parent.id = tree.id_parent AND parent.itype IN (1, 2, 7, 100, 200)
            WHERE item.itype IN (1, 2, 7, 100, 200)
            ORDER BY item.id
            """;

        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<CatalogItem>();
        while (await reader.ReadAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (rows.Count == WinCatalogNativeReader.MaxItemCount)
            {
                throw new WinCatalogNativeRowLimitException(WinCatalogNativeReader.MaxItemCount);
            }

            var itemType = reader.GetInt64(3);
            var fileAttributes = reader.IsDBNull(12) ? 0 : reader.GetInt64(12);
            // Expanded archives need a folder record so they can contain their entries.
            var kind = !reader.IsDBNull(4) ? CatalogItemKind.Media
                : itemType is 100 or 200 || (fileAttributes & DirectoryAttribute) != 0 ? CatalogItemKind.Folder
                : CatalogItemKind.File;

            var properties = new Dictionary<string, object?>
            {
                ["skycd.wincatalog_item_type"] = itemType
            };
            AddProperty(properties, KnownPropertyKeys.FullName, reader, 5);
            AddProperty(properties, KnownPropertyKeys.CreationTime, reader, 7);
            AddProperty(properties, KnownPropertyKeys.LastWriteTime, reader, 8);
            AddProperty(properties, KnownPropertyKeys.Comment, reader, 9);
            AddProperty(properties, "MD5", reader, 10);
            AddProperty(properties, "CRC32", reader, 11);

            rows.Add(new CatalogItem(RecordId(reader.GetInt64(0)), reader.GetString(2), kind)
            {
                ParentId = reader.IsDBNull(1) ? null : RecordId(reader.GetInt64(1)),
                Size = reader.IsDBNull(6) ? 0 : reader.GetInt64(6),
                Properties = new SkyCD.SDK.Database.Catalog.Properties.PropertiesCollection(properties)
            });
        }

        if (rows.Count == 0)
        {
            throw new WinCatalogNativeEmptyCatalogException();
        }

        return rows;
    }

    private static string RecordId(long id) => "w3:" + id.ToString(CultureInfo.InvariantCulture);

    private static void AddProperty(Dictionary<string, object?> properties, string key, SqliteDataReader reader, int ordinal)
    {
        if (!reader.IsDBNull(ordinal) && reader.GetString(ordinal) is { Length: > 0 } value)
        {
            properties[key] = value;
        }
    }
}
