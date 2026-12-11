namespace SkyCD.Plugin.FileFormat.WinCatalog.Native.Exceptions;

public sealed class WinCatalogNativeCatalogTablesMissingException()
    : WinCatalogNativeUnsupportedSchemaException("no WinCatalog catalog tables were found.");
