using System;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Csv.Exceptions;

public sealed class WinCatalogRowPathMissingException()
    : InvalidOperationException("Row does not specify Catalog Path or File Path.");
