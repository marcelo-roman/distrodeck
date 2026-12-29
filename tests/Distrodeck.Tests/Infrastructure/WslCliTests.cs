using System.Runtime.Versioning;
using Distrodeck.Application.Errors;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Infrastructure.Wsl;

namespace Distrodeck.Tests;

// Uses a program that behaves like wsl.exe, and stops answering when the file "hang" exists.
[UnsupportedOSPlatform("windows")]
public sealed class WslCliTests : IDisposable
{
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300);

    private readonly string _folder = Directory.CreateTempSubdirectory("distrodeck-wsl-").FullName;
    private readonly WslProgram _program;
    private readonly FakeProbe _probe = new();
    private readonly WslConnection _connection;
    private readonly WslCli _cli;

    public WslCliTests()
    {
        var path = $"{_folder}/wsl";
        File.WriteAllText(path, $"""
            #!/bin/sh
            echo "$*" >> '{_folder}/calls'
            case "$*" in
              "--shutdown --force") rm -f '{_folder}/hang'; exit 0 ;;
              *fail*) echo 'no such thing'; exit 1 ;;
            esac
            [ -e '{_folder}/hang' ] && exec sleep 30
            [ -e '{_folder}/slow' ] && sleep 0.2
            echo answer
            """);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        _program = new(path);
        _connection = new(_probe, TimeProvider.System);
        _cli = new(_program, _connection, TimeProvider.System);
    }

    private string[] Calls => File.Exists($"{_folder}/calls") ? File.ReadAllLines($"{_folder}/calls") : [];

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Errors_written_to_the_output_are_shown() =>
        Assert.Equal("no such thing", (await Assert.ThrowsAsync<WslException>(() => _cli.RunAsync(["fail"]))).Message);

    [Fact]
    public async Task No_command_starts_while_wsl_does_not_respond()
    {
        Hang();
        await Assert.ThrowsAsync<WslNotRespondingException>(() => _cli.RunAsync(["--list"], Short));
        Assert.Single(Calls);

        await Assert.ThrowsAsync<WslNotRespondingException>(() => _cli.ReadAsync(["--list"]));
        await Assert.ThrowsAsync<WslNotRespondingException>(() => _cli.ManageAsync(["--export"], Short));
        await Assert.ThrowsAsync<WslNotRespondingException>(() => _cli.FollowScriptAsync("Ubuntu", "true", _ => { }));
        Assert.Single(Calls);
    }

    [Fact]
    public async Task A_slow_command_is_only_a_timeout_when_wsl_answers()
    {
        File.WriteAllText($"{_folder}/hang", "");
        await Assert.ThrowsAsync<WslTimeoutException>(() => _cli.RunAsync(["-d", "Ubuntu"], Short));
        Assert.True(_connection.IsResponding);
        Assert.Equal(1, _probe.Asked);
    }

    [Fact]
    public async Task Forcing_the_shutdown_brings_wsl_back()
    {
        Hang();
        await Assert.ThrowsAsync<WslNotRespondingException>(() => _cli.RunAsync(["--list"], Short));
        await Assert.ThrowsAsync<WslTimeoutException>(() => _cli.RecoverAsync(["--shutdown"], Short));
        Assert.False(_connection.IsResponding);

        _probe.Answers = true;
        await _cli.RecoverAsync(["--shutdown", "--force"], TimeSpan.FromSeconds(10));
        Assert.True(_connection.IsResponding);
        Assert.Equal("answer\n", await _cli.RunAsync(["--list"]));
    }

    [Fact]
    public async Task Equal_readings_asked_for_together_become_one()
    {
        File.WriteAllText($"{_folder}/slow", "");
        await Task.WhenAll(_cli.ReadAsync(["a"]), _cli.ReadAsync(["a"]), _cli.ReadAsync(["a"]), _cli.ReadAsync(["b"]));
        Assert.Equal(["a", "b"], Calls.Order());

        await _cli.ReadAsync(["a"]);
        Assert.Equal(3, Calls.Length);
    }

    [Fact]
    public async Task Few_readings_run_at_a_time()
    {
        var queue = new ReadingQueue(3);
        var (running, most) = (0, 0);
        await Task.WhenAll(Enumerable.Range(0, 12).Select(i => queue.RunAsync($"{i}", async () =>
        {
            most = Math.Max(most, Interlocked.Increment(ref running));
            await Task.Delay(20);
            Interlocked.Decrement(ref running);
            return "";
        })));
        Assert.Equal(3, most);
    }

    [Fact]
    public async Task The_check_asks_a_distribution_that_is_on()
    {
        Assert.True(await new WslProbe(_program).AnswersAsync("Ubuntu"));
        Assert.Equal(["--list --running --quiet", "-d answer --exec true"], Calls);
    }

    private void Hang()
    {
        File.WriteAllText($"{_folder}/hang", "");
        _probe.Answers = false;
    }
}
