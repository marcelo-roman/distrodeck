using System.Reflection;
using System.Text.RegularExpressions;
using Distrodeck.Application.Product;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Pages;

namespace Distrodeck.Tests;

public partial class ArchitectureTests
{
    private const string Prefix = "Distrodeck.";
    private static readonly string[] WindowsInterfaceLibraries = ["PresentationFramework", "PresentationCore", "WindowsBase", "System.Xaml", "System.Windows.Forms"];
    private static readonly string[] EntryPoints = ["DependencyInjection.cs", "App.xaml.cs"];

    private static readonly Dictionary<string, Assembly> Layers = new()
    {
        ["Domain"] = typeof(VmSample).Assembly,
        ["Application"] = typeof(VmWatcher).Assembly,
        ["Infrastructure"] = typeof(Infrastructure.DependencyInjection).Assembly,
        ["Presentation"] = typeof(PageViewModel).Assembly,
    };

    private static readonly string Sources = Path.Combine(FindRepository(), "src");

    [Theory]
    [InlineData("Domain", "")]
    [InlineData("Application", "Domain")]
    [InlineData("Infrastructure", "Application,Domain")]
    [InlineData("Presentation", "Application,Domain")]
    public void A_layer_references_only_the_layers_inside_it(string layer, string allowed)
    {
        var referenced = References(layer).Where(name => name.StartsWith(Prefix, StringComparison.Ordinal)).Select(name => name[Prefix.Length..]);
        Assert.Empty(referenced.Except(allowed.Split(',')));
    }

    [Fact]
    public void Domain_depends_on_nothing_but_dotnet() =>
        Assert.All(References("Domain"), name => Assert.StartsWith("System.", name));

    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    [InlineData("Presentation")]
    public void Rules_and_view_models_do_not_reference_windows_interface_libraries(string layer) =>
        Assert.Empty(References(layer).Intersect(WindowsInterfaceLibraries));

    [Fact]
    public void Every_logo_has_a_drawing()
    {
        var drawings = File.ReadAllText(Path.Combine(Sources, "Distrodeck.App", "Views", "Logos.xaml"));
        Assert.All(Enum.GetValues<Logo>(), logo => Assert.Contains($"x:Key=\"Logo.{logo}\"", drawings));
    }

    [Fact]
    public void Namespaces_follow_the_folders() =>
        Assert.Empty(SourceFiles().Where(file => !File.ReadAllText(file).Contains($"namespace {ExpectedNamespace(file)};")).Select(Relative));

    [Fact]
    public void No_file_is_loose_in_the_root_of_a_project() =>
        Assert.DoesNotContain(SourceFiles().Select(Relative), file => file.Count(c => c == '/') == 1 && !EntryPoints.Contains(Path.GetFileName(file)));

    [Fact]
    public void The_time_comes_from_the_injected_clock() =>
        Assert.Empty(SourceFiles().Where(file => SystemClock().IsMatch(File.ReadAllText(file))).Select(Relative));

    [Fact]
    public void Addresses_of_the_project_are_written_only_in_the_build_properties()
    {
        string[] addresses = [ProductInfo.Repository, new Uri(ProductInfo.Repository).AbsolutePath, ProductInfo.AuthorSite];
        var written = Directory.EnumerateFiles(Sources, "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".xaml" or ".sh" or ".json" or ".resx" or ".js" && !Relative(file).Contains("/obj/") && !Relative(file).Contains("/bin/"))
            .Where(file => addresses.Any(File.ReadAllText(file).Contains));
        Assert.Empty(written.Select(Relative));
    }

    private static IEnumerable<string> References(string layer) => Layers[layer].GetReferencedAssemblies().Select(reference => reference.Name!);

    private static IEnumerable<string> SourceFiles() => Directory.EnumerateFiles(Sources, "*.cs", SearchOption.AllDirectories)
        .Where(file => !Relative(file).Split('/').Any(part => part is "obj" or "bin"));

    private static string Relative(string file) => Path.GetRelativePath(Sources, file).Replace('\\', '/');

    private static string ExpectedNamespace(string file) => Path.GetDirectoryName(Relative(file))!.Replace('/', '.').Replace('\\', '.');

    internal static string FindRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Distrodeck.slnx"))) folder = folder.Parent;
        return folder?.FullName ?? throw new DirectoryNotFoundException("Distrodeck.slnx was not found above the tests.");
    }

    [GeneratedRegex(@"\bDateTime(Offset)?\.(Now|UtcNow|Today)\b")]
    private static partial Regex SystemClock();
}
