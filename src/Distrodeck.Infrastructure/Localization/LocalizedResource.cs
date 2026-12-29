using System.Globalization;

namespace Distrodeck.Infrastructure.Localization;

internal static class LocalizedResource
{
    public static Stream Open(string name, string extension)
    {
        var assembly = typeof(LocalizedResource).Assembly;
        return assembly.GetManifestResourceStream($"{name}.{CultureInfo.CurrentUICulture.Name}{extension}")
            ?? assembly.GetManifestResourceStream(name + extension)
            ?? throw new InvalidOperationException($"Missing embedded file: {name}{extension}");
    }
}
