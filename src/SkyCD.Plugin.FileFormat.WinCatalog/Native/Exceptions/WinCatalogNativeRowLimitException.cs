namespace SkyCD.Plugin.FileFormat.WinCatalog.Native.Exceptions;

public sealed class WinCatalogNativeRowLimitException(int limit)
    : WinCatalogNativeCorruptException($"the catalog exceeds the supported {limit} row limit");
