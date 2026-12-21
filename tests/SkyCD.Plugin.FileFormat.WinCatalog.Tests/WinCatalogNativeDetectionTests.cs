using System;
using System.IO;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.WinCatalog.Native;
using Xunit;
using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileFormats.Writing;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Tests;

public sealed class WinCatalogNativeDetectionTests
{
    private readonly WinCatalogNativePlugin plugin = new(new TestTemporaryFileService());

    [Fact]
    public void CanHandleContent_WithWinCatalogSqlite_ReturnsTrue()
    {
        using var stream = WinCatalogNativeFixture.CreateCatalog();
        Assert.True(plugin.CanHandleContent(stream, "catalog.w3cat"));
    }

    [Fact]
    public void CanHandleContent_WithUnrelatedSqlite_ReturnsFalse()
    {
        using var stream = WinCatalogNativeFixture.CreateUnrelatedSqlite();
        Assert.False(plugin.CanHandleContent(stream, "other.db"));
        Assert.False(plugin.CanHandleContent(stream, "catalog.w3cat"));
    }

    [Fact]
    public void CanHandleContent_WithTruncatedHeader_ReturnsFalse()
    {
        using var stream = new MemoryStream(WinCatalogNativeFixture.TruncatedHeader(), writable: false);
        Assert.False(plugin.CanHandleContent(stream, "catalog.w3cat"));
    }

    [Fact]
    public void CanHandleContent_WithLegacyExtension_ReturnsFalse()
    {
        using var stream = WinCatalogNativeFixture.CreateCatalog();
        Assert.False(plugin.CanHandleContent(stream, "collection.wcat"));
        Assert.False(plugin.CanHandleContent(stream, "collection.wca"));
        Assert.False(plugin.CanHandleContent(stream, "collection.wcl"));
    }

    [Fact]
    public void SupportedFormat_ExposesNativeAndLegacyExtensions()
    {
        Assert.Contains(".w3cat", plugin.SupportedFormat.Extensions);
        Assert.Contains(".wcat", plugin.SupportedFormat.Extensions);
        Assert.Contains(".wca", plugin.SupportedFormat.Extensions);
        Assert.Contains(".wcl", plugin.SupportedFormat.Extensions);
        Assert.True(plugin.SupportedFormat.CanRead);
        Assert.False(plugin.SupportedFormat.CanWrite);
    }

    [Fact]
    public async Task ReadAsync_WithLegacyProfile_ReturnsActionableError()
    {
        using var stream = WinCatalogNativeFixture.CreateCatalog();
        var error = await Assert.ThrowsAnyAsync<Exception>(() => WinCatalogReaderFixture.ReadAsync(plugin, stream, "legacy.wcat"));
        Assert.Contains("Legacy WinCatalog profile", error.Message);
    }

    [Fact]
    public async Task ReadAsync_WithUnrelatedSqlite_ReturnsUnsupportedSchema()
    {
        using var stream = WinCatalogNativeFixture.CreateUnrelatedSqlite();
        var error = await Assert.ThrowsAnyAsync<Exception>(() => WinCatalogReaderFixture.ReadAsync(plugin, stream));
        Assert.Contains("schema", error.Message, System.StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PluginIsReadOnly()
    {
        Assert.IsAssignableFrom<IFileReaderCapability>(plugin);
        Assert.False((object)plugin is IFileWriterCapability);
    }
}
