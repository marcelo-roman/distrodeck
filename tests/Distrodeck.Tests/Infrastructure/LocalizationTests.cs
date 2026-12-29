using System.Globalization;
using System.Text.RegularExpressions;
using Distrodeck.Infrastructure.Localization;
using Distrodeck.Infrastructure.Settings;
using Distrodeck.Infrastructure.Wsl;

namespace Distrodeck.Tests;

public sealed partial class LocalizationTests : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentUICulture;

    public void Dispose() => CultureInfo.CurrentUICulture = _culture;

    [Theory]
    [InlineData("pt-BR")]
    public void Messages_of_the_scripts_are_translated(string language)
    {
        var (english, translated) = (ReadMessages("en"), ReadMessages(language));
        Assert.Equal(english.Keys.Order(), translated.Keys.Order());
        Assert.All(english, m => Assert.Equal(m.Value.Split("%s").Length, translated[m.Key].Split("%s").Length));
        Assert.All(english, m => Assert.NotEqual(m.Value, translated[m.Key]));
    }

    [Theory]
    [InlineData("pt-BR")]
    public void First_commands_are_the_same_in_every_language(string language)
    {
        Use("en");
        var english = JsonSettingsStore.LoadDefaultCommands();
        Use(language);
        var translated = JsonSettingsStore.LoadDefaultCommands();
        Assert.Equal(english.Select(c => (c.Text, c.Target, c.IsFavorite)), translated.Select(c => (c.Text, c.Target, c.IsFavorite)));
        Assert.NotEqual(english.Select(c => c.Name), translated.Select(c => c.Name));
    }

    [Fact]
    public void Scripts_speak_the_language_of_the_app_and_english_when_there_is_no_translation()
    {
        Use("pt-BR");
        Assert.Contains("O processo já foi encerrado.", ShellScripts.EndProcesses([(1, "x")]));
        Use("fr-FR");
        Assert.Contains("The process is no longer running.", ShellScripts.EndProcesses([(1, "x")]));
    }

    private static void Use(string language) => CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);

    private static Dictionary<string, string> ReadMessages(string language)
    {
        Use(language);
        using var reader = new StreamReader(LocalizedResource.Open("Scripts.messages", ".sh"));
        return MessageLine().Matches(reader.ReadToEnd()).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
    }

    [GeneratedRegex("^(SAY_[A-Z_]+)='([^'\\n]+)'$", RegexOptions.Multiline)]
    private static partial Regex MessageLine();
}
