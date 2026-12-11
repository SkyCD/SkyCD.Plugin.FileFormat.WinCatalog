using System;
using SkyCD.SDK.Capabilities;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.FileFormat.WinCatalog;

public sealed class WinCatalogTranslations : IPluginCapability
{
    public WinCatalogTranslations(ITranslationRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(WinCatalogTranslations).Assembly,
            "SkyCD.Plugin.FileFormat.WinCatalog.Translations."));
    }
}
