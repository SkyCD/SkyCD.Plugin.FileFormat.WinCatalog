namespace SkyCD.Plugin.FileFormat.WinCatalog.Csv.Exceptions;

public sealed class WinCatalogUnrecognizedHeaderException()
    : WinCatalogCorruptHeaderException("The WinCatalog CSV report header row could not be recognized.");
