using System;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Xml.Exceptions;

public sealed class WinCatalogXmlParseException(Exception innerException)
    : WinCatalogXmlMalformedDocumentException("The WinCatalog XML report could not be parsed.", innerException);
