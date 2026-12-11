using System;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Native.Exceptions;

public sealed class WinCatalogNativeReadException(Exception innerException)
    : WinCatalogNativeCorruptException("SQLite could not read the catalog", innerException);
