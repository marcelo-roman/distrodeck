using System.Diagnostics;

namespace Distrodeck.Tests;

public sealed class WingetTests : IDisposable
{
    private const string Version = "1.2.0";
    private const string Id = "Romantech.Distrodeck"; // it cannot change after the first publication
    private static readonly string Repository = ArchitectureTests.FindRepository();
    private static readonly string HashOfX64 = new('a', 64);
    private static readonly string HashOfArm64 = string.Concat(Enumerable.Repeat("0123456789abcdef", 4));

    private readonly string _folder = Directory.CreateTempSubdirectory("distrodeck-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Each_architecture_has_the_installer_and_the_hash_of_the_release()
    {
        var installer = ReadManifests(Write(Version, Sums())).Single(m => m.Name.EndsWith(".installer.yaml")).Text;
        const string downloads = "https://github.com/marcelo-roman/distrodeck/releases/download/v1.2.0";
        Assert.Contains($"""
            Installers:
            - Architecture: x64
              InstallerUrl: {downloads}/Distrodeck-1.2.0-x64-setup.exe
              InstallerSha256: {HashOfX64.ToUpperInvariant()}
            - Architecture: arm64
              InstallerUrl: {downloads}/Distrodeck-1.2.0-arm64-setup.exe
              InstallerSha256: {HashOfArm64.ToUpperInvariant()}
            ManifestType: installer
            """, installer);
    }

    // winget matches the installed app by the registry key, the name and the publisher that Inno Setup writes.
    [Fact]
    public void The_app_is_recognized_as_the_installer_registers_it()
    {
        var manifests = ReadManifests(Write(Version, Sums()));
        var installer = manifests.Single(m => m.Name.EndsWith(".installer.yaml")).Text;
        Assert.Contains("\nProductCode: '{B0A5E8F2-6C0D-4C53-9B0E-6B1E6E0C7A41}_is1'\n", installer);
        Assert.Contains("\nMinimumOSVersion: 10.0.22000.0\n", installer);
        Assert.Contains("\n- InstallerReturnCode: 1\n  ReturnResponse: packageInUse\n", installer);
        Assert.Contains("\nPublisher: Marcelo Roman\n", manifests.Single(m => m.Name.EndsWith(".locale.en-US.yaml")).Text);
    }

    [Fact]
    public void Every_manifest_has_the_same_package_in_the_folder_that_winget_expects()
    {
        var folder = Write(Version, Sums());
        var manifests = ReadManifests(folder);
        Assert.Equal(Path.Combine(_folder, "manifests", "r", "Romantech", "Distrodeck", Version), folder);
        Assert.Equal([$"{Id}.installer.yaml", $"{Id}.locale.en-US.yaml", $"{Id}.locale.pt-BR.yaml", $"{Id}.yaml"], manifests.Select(m => m.Name));
        Assert.All(manifests, m => Assert.Equal((Id, Version), (ReadField(m.Text, "PackageIdentifier"), ReadField(m.Text, "PackageVersion"))));
        Assert.Equal(["installer", "defaultLocale", "locale", "version"], manifests.Select(m => ReadField(m.Text, "ManifestType")));
    }

    [Theory]
    [InlineData("0.0.1")]
    [InlineData("10.20.30")]
    public void A_final_version_is_accepted(string version) =>
        Assert.EndsWith($"/{version}", Write(version, Sums(version)));

    [Theory]
    [InlineData("1.2.0-rc.1", "pre-release")]
    [InlineData("1.2.0-1", "pre-release")]
    [InlineData("v1.2.0", "not a version")]
    [InlineData("1.2", "not a version")]
    [InlineData("1.2.0.0", "not a version")]
    [InlineData("1.02.0", "not a version")]
    [InlineData("", "not a version")]
    public void Another_version_is_refused(string version, string reason) =>
        AssertRefused(version, Sums(version), reason);

    [Fact]
    public void A_missing_architecture_is_refused()
    {
        var withoutArm64 = Sums().Replace("arm64-setup.exe", "arm64-setup.exe.old");
        AssertRefused(Version, withoutArm64, "has no Distrodeck-1.2.0-arm64-setup.exe");
        AssertRefused(Version, "", "has no Distrodeck-1.2.0-x64-setup.exe");
        AssertRefused(Version, Sums("1.1.0"), "has no Distrodeck-1.2.0-x64-setup.exe");
    }

    [Fact]
    public void A_malformed_hash_is_refused()
    {
        foreach (var hash in new[] { HashOfArm64[1..], HashOfArm64 + "0", "g" + HashOfArm64[1..] })
            AssertRefused(Version, Sums().Replace(HashOfArm64, hash), "malformed hash for Distrodeck-1.2.0-arm64-setup.exe");
        AssertRefused(Version, Sums() + Sums(), "malformed hash for Distrodeck-1.2.0-x64-setup.exe");
    }

    [Fact]
    public void The_release_does_not_depend_on_winget()
    {
        var release = ReadRelease();
        var job = ReadWingetJob(release);
        Assert.Contains("\n    needs: publish\n    if: needs.publish.outputs.sends-to-winget == 'true'\n    continue-on-error: true", job);
        Assert.Contains("sends-to-winget: ${{ secrets.WINGET_TOKEN != '' && !contains(github.ref_name, '-') }}", release);
    }

    [Fact]
    public void Only_the_step_that_opens_the_pull_request_has_the_token()
    {
        var steps = ReadWingetJob(ReadRelease()).Split("\n      - ");
        Assert.StartsWith("name: Open the pull request\n", Assert.Single(steps, step => step.Contains("secrets.")));
    }

    [Fact]
    public void The_job_sends_the_version_of_the_tag_after_its_checks()
    {
        var job = ReadWingetJob(ReadRelease());
        string[] inOrder =
        [
            "gh release download \"$GITHUB_REF_NAME\" --pattern SHA256SUMS.txt",
            "./scripts/winget-manifests.sh \"${GITHUB_REF_NAME#v}\" SHA256SUMS.txt .",
            "gh api --silent \"repos/microsoft/winget-pkgs/contents/$(dirname \"$MANIFESTS\")\" ||",
            "echo \"$SHA256  wingetcreate.exe\" | sha256sum --check",
            "./wingetcreate.exe submit --no-open \"$MANIFESTS\"",
        ];
        var positions = inOrder.Select(command => job.IndexOf(command, StringComparison.Ordinal)).ToArray();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order(), positions);
    }

    private static string ReadRelease() => File.ReadAllText(Path.Combine(Repository, ".github", "workflows", "release.yml"));

    private static string ReadWingetJob(string release) => release[release.IndexOf("\n  winget:\n", StringComparison.Ordinal)..];

    private static string Sums(string version = Version) => $"""
        {new string('b', 64)}  Distrodeck-{version}-arm64-portable.zip
        {HashOfArm64}  Distrodeck-{version}-arm64-setup.exe
        {new string('c', 64)}  Distrodeck-{version}-x64-portable.zip
        {HashOfX64}  Distrodeck-{version}-x64-setup.exe

        """;

    private static List<(string Name, string Text)> ReadManifests(string folder) =>
        [.. Directory.GetFiles(folder).Order(StringComparer.Ordinal).Select(f => (Path.GetFileName(f), File.ReadAllText(f)))];

    private static string ReadField(string manifest, string name) =>
        manifest.Split('\n').Single(line => line.StartsWith($"{name}: "))[(name.Length + 2)..];

    private string Write(string version, string sums)
    {
        var (exitCode, output, error) = Run(version, sums);
        Assert.Equal((0, ""), (exitCode, error));
        return output.TrimEnd('\n');
    }

    private void AssertRefused(string version, string sums, string reason)
    {
        var (exitCode, output, error) = Run(version, sums);
        Assert.Equal((1, ""), (exitCode, output));
        Assert.Contains(reason, error);
        Assert.False(Directory.Exists(Path.Combine(_folder, "manifests")));
    }

    private (int ExitCode, string Output, string Error) Run(string version, string sums)
    {
        var file = Path.Combine(_folder, "SHA256SUMS.txt");
        File.WriteAllText(file, sums);
        var script = Path.Combine(Repository, "scripts", "winget-manifests.sh");
        using var process = Process.Start(new ProcessStartInfo("bash", [script, version, file, _folder]) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output, error.Result);
    }
}
