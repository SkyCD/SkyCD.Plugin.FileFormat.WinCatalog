namespace SkyCD.Plugin.FileFormat.WinCatalog.Native.Exceptions;

public sealed class WinCatalogNativeSignatureMismatchException()
    : WinCatalogNativeUnsupportedSchemaException("not a WinCatalog native catalog database.");
