using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Tests;

public partial class TextTests
{
    [Theory]
    [InlineData("pt-BR")]
    public void Translation_is_complete(string language)
    {
        var original = Read(CultureInfo.InvariantCulture);
        var translation = Read(CultureInfo.GetCultureInfo(language));
        Assert.Equal(original.Keys.Order(), translation.Keys.Order());
        Assert.All(original, text => Assert.Equal(Placeholders(text.Value), Placeholders(translation[text.Key])));
        Assert.NotEqual(original["Settings"], translation["Settings"]);
    }

    private static Dictionary<string, string> Read(CultureInfo culture)
    {
        ResourceSet texts = Strings.ResourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!;
        return texts.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
    }

    private static IEnumerable<string> Placeholders(string text) => Placeholder().Matches(text).Select(m => m.Groups[1].Value).Distinct().Order();

    [GeneratedRegex(@"\{(\d)")]
    private static partial Regex Placeholder();
}
