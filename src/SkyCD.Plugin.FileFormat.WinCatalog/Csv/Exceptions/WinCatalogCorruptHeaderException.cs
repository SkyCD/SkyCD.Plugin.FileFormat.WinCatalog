using System;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Csv.Exceptions;

/// <summary>
/// Thrown when a WinCatalog CSV report header row is invalid or empty.
/// </summary>
public abstract class WinCatalogCorruptHeaderException(string message)
    : InvalidOperationException(message);
