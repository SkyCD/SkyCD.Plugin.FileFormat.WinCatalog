namespace SkyCD.Plugin.FileFormat.WinCatalog.Csv.Exceptions;

public sealed class WinCatalogMissingHeaderException()
    : WinCatalogCorruptHeaderException("The WinCatalog CSV report has no header row.");
