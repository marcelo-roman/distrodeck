using Distrodeck.Application.Desktop;
using Distrodeck.Application.Errors;
using Distrodeck.Infrastructure.Desktop;

namespace Distrodeck.Tests;

public class ProgramFinderTests
{
    private static readonly EditorProgram Code = EditorProgram.Of(EditorApp.VisualStudioCode);

    private const string LocalPrograms = @"C:\Users\me\AppData\Local\Programs", ProgramFiles = @"C:\Program Files";

    [Fact]
    public void PowerShell_7_is_used_only_when_it_is_installed()
    {
        Assert.Equal("powershell.exe", Finder(@"C:\Windows\System32").FindPowerShell());
        Assert.Equal("pwsh.exe", Finder(@"C:\Windows\System32; C:\PowerShell\7;", Path.Combine(@"C:\PowerShell\7", "pwsh.exe")).FindPowerShell());
    }

    [Theory]
    [InlineData(LocalPrograms)]
    [InlineData(ProgramFiles)]
    public void Editor_is_found_in_the_user_and_in_the_system_installation(string folder)
    {
        var program = Path.Combine(folder, "Microsoft VS Code", "Code.exe");
        Assert.Equal(program, Finder("", program).FindEditor(Code));
    }

    [Fact]
    public void Editor_installed_elsewhere_is_found_beside_its_launcher()
    {
        var program = Path.Combine(@"D:\Tools\Code\bin", "..", "Code.exe");
        Assert.Equal(program, Finder(@"C:\Windows;D:\Tools\Code\bin", Path.Combine(@"D:\Tools\Code\bin", "code.cmd"), program).FindEditor(Code));
    }

    [Fact]
    public void Missing_editor_is_named_in_the_failure() =>
        Assert.Equal("Visual Studio Code", Assert.Throws<ProgramNotFoundException>(() => Finder(@"C:\Windows").FindEditor(Code)).Program);

    [Fact]
    public void Only_installed_programs_are_offered()
    {
        var programs = new InstalledPrograms(Finder(@"C:\Windows\System32;C:\Apps", Path.Combine(@"C:\Apps", "wt.exe"), Path.Combine(@"C:\Windows\System32", "conhost.exe"),
            Path.Combine(ProgramFiles, "WezTerm", "wezterm-gui.exe"), Path.Combine(LocalPrograms, "cursor", "Cursor.exe"), Path.Combine(LocalPrograms, "Zed", "bin", "zed.exe")));
        Assert.Equal([TerminalApp.WindowsTerminal, TerminalApp.WindowsTerminalWindow, TerminalApp.WezTerm, TerminalApp.ConsoleHost], programs.FindTerminals());
        Assert.Equal([EditorApp.Cursor, EditorApp.Zed], programs.FindEditors());
    }

    [Theory]
    [InlineData(TerminalApp.WindowsTerminal, "-w 0 new-tab --title a,b -p Ubuntu wsl.exe -d Ubuntu")]
    [InlineData(TerminalApp.WindowsTerminalWindow, "-w -1 new-tab --title a,b -p Ubuntu wsl.exe -d Ubuntu")]
    [InlineData(TerminalApp.WezTerm, "start -- wsl.exe -d Ubuntu")]
    [InlineData(TerminalApp.Alacritty, "--title a;b -e wsl.exe -d Ubuntu")]
    [InlineData(TerminalApp.ConsoleHost, "wsl.exe -d Ubuntu")]
    public void Each_terminal_receives_the_command_in_its_own_way(TerminalApp terminal, string expected) =>
        Assert.Equal(expected, string.Join(' ', TerminalProgram.Of(terminal).Run("a;b", "Ubuntu", ["wsl.exe", "-d", "Ubuntu"])));

    [Fact]
    public void Every_program_that_can_be_chosen_is_known()
    {
        Assert.All(Enum.GetValues<TerminalApp>(), t => Assert.Equal(t, TerminalProgram.Of(t).App));
        Assert.All(Enum.GetValues<EditorApp>(), e => Assert.Equal(e, EditorProgram.Of(e).App));
        Assert.Equal(["--remote", "wsl+Ubuntu", "/home/me/a"], EditorProgram.Of(EditorApp.Cursor).OpenFolder("Ubuntu", "/home/me/a"));
    }

    private static ProgramFinder Finder(string searchPath, params string[] existing) => new(() => searchPath, [LocalPrograms, ProgramFiles], existing.Contains);
}
