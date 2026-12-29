using System.Xml.Linq;
using Distrodeck.Application.Updates;

namespace Distrodeck.Tests;

public class InstallerTests
{
    // Inno Setup fills these fields with spaces, and SignPath only signs what has exactly the expected value.
    [Theory]
    [InlineData("app.xml", "uninstaller.exe")]
    [InlineData("setup.xml", "Distrodeck-${version}-*-setup.exe")]
    public void Signing_expects_the_name_and_the_version_as_Inno_Setup_writes_them(string configuration, string file)
    {
        var path = Path.Combine(ArchitectureTests.FindRepository(), "installer", "signpath", configuration);
        var element = XDocument.Load(path).Descendants().Single(e => e.Attribute("path")?.Value == file);
        Assert.Equal("Distrodeck".PadRight(60), element.Attribute("product-name")!.Value);
        Assert.Equal($"{UpdateChecker.CurrentVersion}".PadRight(50), element.Attribute("product-version")!.Value.Replace("${version}", $"{UpdateChecker.CurrentVersion}"));
    }
}
