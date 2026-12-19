[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# WinCatalog Fileformats (readonly)

This plugin lets SkyCD open the catalogs and report files of [WinCatalog](https://www.wincatalog.com/),
a [Windows](https://www.microsoft.com/en-us/windows) application that keeps an inventory of the
discs, folders and files you have catalogued. The plugin opens WinCatalog's own catalog files
(`.w3cat`) plus the CSV and XML reports WinCatalog exports, and they appear in SkyCD as ordinary
catalogs you can browse and search. Opening is one way only: the source file is never changed, and
SkyCD cannot save this format back.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "WinCatalog Fileformats (readonly)" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.FileFormat.WinCatalog.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the files from `lib/net10.0/`, including
   the `runtimes` subfolder, into a new folder under your SkyCD plugin folder (set under
   **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

The plugin is also published to the SkyCD GitHub Packages NuGet feed, so a private deployment can
install it from there.

## Opening a catalog

Choose **File → Open…** (`Ctrl+O`), set the file type list to **WinCatalog Native Catalog
(\*.w3cat)**, **WinCatalog CSV Report**, **WinCatalog XML Report** or **All supported files**, and
pick a file, for example `music-collection.w3cat`. SkyCD loads it as a catalog. The plugin adds no
settings page and no window of its own.

## What this plugin supports

Imported from each WinCatalog file:

- **Native catalogs (`.w3cat`)**: each catalogued disc becomes an entry named after the disc, for
  example `Archive Disk 1`. The folders and files recorded on that disc sit underneath it, each with
  the name and size the catalog stored. Entries carry the created and last modified dates, your
  comments, and the `MD5` and `CRC32` checksums when the catalog recorded them.
- **CSV reports**: SkyCD rebuilds the folder hierarchy from the report's `Catalog Path` or
  `File Path` column. Entries carry the name, size, created and modified dates, comments, tags, star
  rating, volume label, physical location, and the checksums `MD5`, `SHA256`, `Blake2` and `CRC32`
  when the report stored them. The path of the entry inside the WinCatalog catalog appears under
  `win_catalog_path`. The report encoding is detected automatically, whether the report is UTF-8,
  UTF-16, a Windows code page, Shift-JIS or GB18030.
- **XML reports**: nested exports rebuild the hierarchy from the report's element structure, and
  flat search result exports rebuild it from the paths the items carry. Entries carry the same
  fields as the CSV reports. Reports are recognised by their content, so they are not confused with
  SkyCD's own XML catalog files.

Not supported:

- **Saving back**: SkyCD cannot write or export this format; the source file is never changed.
- **Legacy collection files**: files with the older extensions `.wcat`, `.wca` and `.wcl` are
  recognised but not imported. SkyCD reports that they need converting to `.w3cat` in WinCatalog, or
  exporting as a CSV or XML report, before they can be imported.
- **Entry limits**: a native catalog or XML report with more than 1,000,000 entries produces an
  error message, and an XML report nested deeper than 256 levels also produces an error.
- **Unsupported XML versions**: an XML report with an unsupported schema version produces an error
  asking you to export the report using WinCatalog 2019 or later.

## License

[MIT](LICENSE). Bundled dependencies retain their own licenses:

- [CsvHelper](third-party-licenses/CsvHelper) (MS-PL OR Apache-2.0)
- [SQLitePCLRaw.lib.e_sqlite3](third-party-licenses/SQLitePCLRaw.lib.e_sqlite3) (Apache-2.0)

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK, at the version pinned in `global.json`. The plugin and
  its tests build from the published `SkyCD.SDK` package, so no SkyCD checkout is needed. Restore
  needs access to the SkyCD GitHub Packages feed configured in `NuGet.Config`.
- Build and test. The repository has no solution file, so build the projects directly:

      dotnet build src/SkyCD.Plugin.FileFormat.WinCatalog/SkyCD.Plugin.FileFormat.WinCatalog.csproj -c Release
      dotnet test tests/SkyCD.Plugin.FileFormat.WinCatalog.Tests/SkyCD.Plugin.FileFormat.WinCatalog.Tests.csproj -c Release