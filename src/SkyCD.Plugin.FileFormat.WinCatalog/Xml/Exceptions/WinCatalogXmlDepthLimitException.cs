namespace SkyCD.Plugin.FileFormat.WinCatalog.Xml.Exceptions;

public sealed class WinCatalogXmlDepthLimitException(int limit)
    : WinCatalogXmlMalformedDocumentException($"WinCatalog XML report nesting exceeds the maximum supported depth of {limit}.");
