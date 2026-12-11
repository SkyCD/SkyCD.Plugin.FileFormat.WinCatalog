using System;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Native.Exceptions;

/// <summary>
/// Thrown when a native WinCatalog database is truncated or not a valid SQLite file.
/// </summary>
public abstract class WinCatalogNativeCorruptException(string reason, Exception? innerException = null)
    : InvalidOperationException($"WinCatalog native catalog is corrupt, truncated, or unreadable: {reason}", innerException)
{
}
