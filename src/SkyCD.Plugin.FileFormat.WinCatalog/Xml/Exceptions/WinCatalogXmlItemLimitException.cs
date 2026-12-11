namespace SkyCD.Plugin.FileFormat.WinCatalog.Xml.Exceptions;

public sealed class WinCatalogXmlItemLimitException(int limit)
    : WinCatalogXmlMalformedDocumentException($"WinCatalog XML report exceeds the maximum supported item count of {limit}.");
