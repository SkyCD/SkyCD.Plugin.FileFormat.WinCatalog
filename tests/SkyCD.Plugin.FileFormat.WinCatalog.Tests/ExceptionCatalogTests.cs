using SkyCD.SDK.Services;
using System;
using System.Linq;
using System.Text.Json;
using SkyCD.SDK.Localization;
using Xunit;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Tests;

public sealed class ExceptionCatalogTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("lt")]
    public void RegistersTranslationsForAllConcreteImportExceptions(string culture)
    {
        var capability = typeof(WinCatalogTranslations);
        var constructor = Assert.Single(capability.GetConstructors());
        Assert.Equal(typeof(ITranslationService), Assert.Single(constructor.GetParameters()).ParameterType);
        var registry = new RecordingRegistry();
        _ = new WinCatalogTranslations(registry);

        var catalog = Assert.IsType<EmbeddedTranslationCatalog>(registry.Catalog);
        var yaml = Assert.IsType<string>(catalog.GetCatalog(culture));
        var exceptionTypes = capability.Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(Exception))).ToArray();
        Assert.NotEmpty(exceptionTypes);
        Assert.All(exceptionTypes, type =>
        {
            var key = JsonNamingPolicy.SnakeCaseLower.ConvertName(type.Name);
            Assert.Contains($" {key}: \"", yaml);
        });
    }

    private sealed class RecordingRegistry : ITranslationService
    {
        public EmbeddedTranslationCatalog? Catalog { get; private set; }

        public void RegisterCatalog(EmbeddedTranslationCatalog catalog) => Catalog = catalog;

        public System.Collections.Generic.IReadOnlyList<SkyCD.SDK.Capabilities.AutoTranslation.ConfiguredAutomaticTranslator>
            ConfiguredAutomaticTranslators => [];

        public System.Threading.Tasks.Task<string> DoAutomaticTranslatationAsync(string serviceId, string text,
            string? langFrom, string langTo, System.Threading.CancellationToken cancellationToken = default)
            => throw new System.NotSupportedException();
    }
}
