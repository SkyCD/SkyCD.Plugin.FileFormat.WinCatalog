# Genuine WinCatalog 2026 fixtures

WinCatalog 2026.3.1.805 on Windows 11 x64 produced the native catalog with Add disk / Scan and File → Save As, and the XML and CSV reports through the Reports dialog on 2026-12-11. The contributor used the Full file info scanning preset and the unencrypted output setting. The source volume contained only purpose-generated placeholder files. The contributor confirmed permission to redistribute the original files. See [issue #2807](https://github.com/SkyCD/SkyCD/issues/2807) for the full capture notes and measurements.

| File | SHA-256 |
| --- | --- |
| [skycd.w3cat](skycd.w3cat) | `383559b20455ead3056c9393807f6b4dc538fec680dc86fa54040eb32decf4d2` |
| [skycd-report.xml](../WinCatalogXml/skycd-report.xml) | `98e3e96ee341272a748ddd3e93f8db760fa112a404da293d85426d6efb73fc3b` |
| [skycd-report.csv](../WinCatalogCsv/skycd-report.csv) | `20237d3b8b7bb7e72852c9f555c22fadcd10727bcf3886a523de2228501ca4f7` |

The native fixture exercises the 27-table SQLite schema, the separate adjacency and strict trees, mixed SQLite storage classes, stale aggregate counts, a browsable archive and sparse hashes. The fixture has 5,037 item rows. The reader imports 5,031 records, including the volume and excluding the six application roots. Item types 2 and 7 include ordinary file entries with the archive attribute. Folder classification uses the directory bit and known container types.

The reports each contain 5,030 entries and include scanned file bytes in some comments. The XML declaration says UTF-16 while the output uses UTF-8. Both report readers preserve embedded control characters, including NUL, and use the Unicode replacement character for malformed UTF-8 sequences.
