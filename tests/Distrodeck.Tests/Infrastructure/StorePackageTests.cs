using System.Xml.Linq;
using Distrodeck.Application.Updates;
using Distrodeck.Infrastructure.Machine;
using Distrodeck.Infrastructure.Settings;

namespace Distrodeck.Tests;

public sealed class StorePackageTests : IDisposable
{
    private static readonly XDocument Manifest = XDocument.Load(Path.Combine(ArchitectureTests.FindRepository(), "installer", "msix", "AppxManifest.xml"));

    private readonly string _folder = Directory.CreateTempSubdirectory("distrodeck-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    // The Store keeps the fourth part for itself and refuses any other number there.
    [Fact]
    public void Version_is_the_one_of_the_app_with_a_zero_at_the_end() =>
        Assert.Equal($"{UpdateChecker.CurrentVersion}.0", Read("Identity", "Version"));

    [Fact]
    public void Start_with_windows_is_off_opens_only_the_tray_and_has_the_id_used_by_the_app()
    {
        Assert.Equal((PackageIdentity.StartupTaskId, "false"), (Read("StartupTask", "TaskId"), Read("StartupTask", "Enabled")));
        var extension = Elements("Extension").Single(e => (string?)e.Attribute("Category") == "windows.startupTask");
        Assert.Equal("--tray", extension.Attributes().Single(a => a.Name.LocalName == "Parameters").Value);
    }

    // Each restricted capability must be justified to the Store.
    [Fact]
    public void Only_the_capability_of_every_desktop_app_is_requested() =>
        Assert.Equal(["runFullTrust"], Elements("Capability").Select(e => (string?)e.Attribute("Name")));

    [Fact]
    public void Every_language_of_the_package_has_its_texts()
    {
        var languages = Elements("Resource").Select(e => (string)e.Attribute("Language")!).ToList();
        Assert.Equal(["en", "pt-BR"], languages);
        var folder = Path.Combine(ArchitectureTests.FindRepository(), "installer", "msix", "Strings");
        var texts = languages.Select(l => XDocument.Load(Path.Combine(folder, l, "Resources.resw")).Descendants("data").Single(d => (string?)d.Attribute("name") == "Description").Value);
        Assert.Equal(2, texts.Distinct().Count());
    }

    // The workflow sends the line below the title of the version to the Store, in the language of each page.
    [Theory]
    [InlineData("CHANGELOG.md")]
    [InlineData("CHANGELOG.pt-BR.md")]
    public void Every_version_says_in_one_line_what_is_new(string changelog)
    {
        var lines = File.ReadAllLines(Path.Combine(ArchitectureTests.FindRepository(), changelog));
        var versions = Enumerable.Range(0, lines.Length).Where(i => lines[i].StartsWith("## [") && char.IsAsciiDigit(lines[i][4])).ToList();
        Assert.NotEmpty(versions);
        Assert.All(versions, i => Assert.Matches("^[^#-].+", lines[i + 2]));
        Assert.All(versions, i => Assert.Equal(("", ""), (lines[i + 1], lines[i + 3])));
    }

    // Who builds runs the code of others, so it cannot ask for the token that opens the Store.
    [Fact]
    public void Only_the_job_that_sends_the_package_can_ask_for_the_token_of_the_store()
    {
        var release = File.ReadAllText(Path.Combine(ArchitectureTests.FindRepository(), ".github", "workflows", "release.yml"));
        string ReadJob(string name) => release[release.IndexOf($"\n  {name}:\n", StringComparison.Ordinal)..].Split("\n\n  ")[0];
        Assert.DoesNotContain("id-token", ReadJob("package"));
        Assert.Contains("id-token: write", ReadJob("store"));
        Assert.DoesNotContain("dotnet", ReadJob("store"));
        Assert.All(["package", "store"], job => Assert.Contains("\n    continue-on-error: true", ReadJob(job)));
    }

    // Uninstalling a package deletes what it wrote in AppData, and WSL does not see it there.
    [Fact]
    public void The_package_keeps_nothing_in_the_folder_that_windows_deletes()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.Equal(Path.Combine(home, ".distrodeck"), AppPaths.FindData(isPackaged: true));
        Assert.Equal(Path.Combine(home, "wsl"), AppPaths.FindDistributions(isPackaged: true));
    }

    [Fact]
    public void The_cache_of_the_package_leaves_with_it() =>
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", "Distrodeck_abc", "LocalCache"), AppPaths.FindCache("Distrodeck_abc"));

    [Fact]
    public void The_installed_app_keeps_its_folders()
    {
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Distrodeck"), AppPaths.Data);
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wsl"), AppPaths.Distributions);
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Distrodeck"), AppPaths.Cache);
    }

    [Fact]
    public void The_package_starts_with_a_copy_of_the_data_of_the_installed_app()
    {
        var (source, destination) = (Path.Combine(_folder, "classic"), Path.Combine(_folder, "package"));
        DataImport.Run(source, destination);
        Assert.False(Directory.Exists(destination));

        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "secrets.json"), "first");
        Directory.CreateDirectory(destination + ".new"); // left by a copy that was interrupted
        File.WriteAllText(Path.Combine(destination + ".new", "settings.json"), "half");
        DataImport.Run(source, destination);
        Assert.Equal(["secrets.json"], Directory.GetFiles(destination).Select(Path.GetFileName));
        Assert.True(File.Exists(Path.Combine(source, "secrets.json")));
        Assert.False(Directory.Exists(destination + ".new"));

        File.WriteAllText(Path.Combine(source, "secrets.json"), "second");
        DataImport.Run(source, destination);
        Assert.Equal("first", File.ReadAllText(Path.Combine(destination, "secrets.json")));
    }

    private static IEnumerable<XElement> Elements(string name) => Manifest.Descendants().Where(e => e.Name.LocalName == name);

    private static string? Read(string element, string attribute) => (string?)Elements(element).Single().Attribute(attribute);
}
