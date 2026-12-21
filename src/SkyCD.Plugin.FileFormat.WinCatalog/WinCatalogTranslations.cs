using SkyCD.SDK.Localization;
using System;
using SkyCD.SDK.Plugins;

namespace SkyCD.Plugin.FileFormat.WinCatalog;

public sealed class WinCatalogTranslations : IPluginCapability
{
    public WinCatalogTranslations(ITranslationService registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(WinCatalogTranslations).Assembly,
            "SkyCD.Plugin.FileFormat.WinCatalog.Translations."));
    }
}
