namespace SkyCD.Plugin.FileFormat.WinCatalog.Csv.Exceptions;

public sealed class WinCatalogBlankHeaderException()
    : WinCatalogCorruptHeaderException("The WinCatalog CSV report header row is blank.");
