namespace SkyCD.Plugin.FileFormat.WinCatalog.Native.Exceptions;

public sealed class WinCatalogNativeNoTablesException()
    : WinCatalogNativeCorruptException("the database has no tables");
