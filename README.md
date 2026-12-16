[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# WinCatalog

[WinCatalog](https://www.wincatalog.com/) is a Windows application that keeps an inventory of your
physical collection: the discs and drives you have catalogued, the folders and files recorded on
them, and your own notes, tags and ratings. This plugin reads those inventories into SkyCD, so the
whole list appears as an ordinary SkyCD catalog you can browse, open and search. It reads the
catalog file WinCatalog saves itself (`.w3cat`) plus the CSV and XML report files WinCatalog can
export. Reading is one way only: the source file is never changed, and SkyCD cannot save this
format back.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "WinCatalog" in the marketplace and choose **Install**.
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

## Usage

1. Install the plugin as above. It adds no settings page and no window of its own; it works when
   you open a catalog file.
2. Choose **File → Open…**, set the file type list to **WinCatalog Native Catalog (*.w3cat)**,
   **WinCatalog CSV Report**, **WinCatalog XML Report** or **All supported files**, and pick a
   file, for example `music-collection.w3cat`.
3. SkyCD loads it as a catalog. Every disc the file recorded becomes a top level entry, for example
   `Archive Disk 1`. The folders and files catalogued on that disc sit underneath it, each with the
   name and size the source stored, for example `Documents` and `readme.txt`.
4. Select an entry and choose **Properties**. The window lists what the source kept for that entry:
   your comment (for example `bought at a car boot sale`), tags, the star rating, the volume label
   of the disc it was found on, the created and last modified dates, the physical location, and the
   stored checksums `MD5`, `SHA256`, `Blake2` and `CRC32`. The path of the entry inside the
   WinCatalog catalog appears under `win_catalog_path`.
5. **Find in catalog** searches the imported names too, so a folder name or `readme.txt` leads you
   to the entry inside any of the catalogued discs.
6. Reports work the same way. WinCatalog exports its catalog as a CSV or XML report file; open that
   file and SkyCD rebuilds the folder hierarchy from its `Catalog Path` or `File Path` column. CSV
   reports are decoded automatically whether they are UTF-8, UTF-16, a Windows code page, Shift-JIS
   or GB18030. WinCatalog reports are recognised by their content, so they are not confused with
   SkyCD's own CSV and XML catalog files.
7. Files with the older collection extensions `.wcat`, `.wca` and `.wcl` are recognised but not
   imported. SkyCD reports that they need converting to `.w3cat` in WinCatalog, or exporting as a
   CSV or XML report, before they can be imported.

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.WinCatalog/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK, at the version pinned in `global.json`. The plugin and
  its tests build from the published `SkyCD.SDK` package, so no SkyCD checkout is needed. Restore
  needs access to the SkyCD GitHub Packages feed configured in `NuGet.Config`.
- Build and test. The repository has no solution file, so build the projects directly:

      dotnet build src/SkyCD.Plugin.FileFormat.WinCatalog/SkyCD.Plugin.FileFormat.WinCatalog.csproj -c Release
      dotnet test tests/SkyCD.Plugin.FileFormat.WinCatalog.Tests/SkyCD.Plugin.FileFormat.WinCatalog.Tests.csproj -c Release

Licensed under [MIT](LICENSE). Bundled dependencies retain their own licenses.