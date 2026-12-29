using Distrodeck.Application.Errors;
using Distrodeck.Application.VirtualMachine;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed class WslCli(WslProgram program, WslConnection connection, TimeProvider clock)
{
    private const int ReadingsAtOnce = 3;

    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);
    private static readonly string[] ReadScriptFromInput = ["sh", "-c", "command -v bash >/dev/null 2>&1 && exec bash -s; exec sh -s"];

    private readonly ReadingQueue _readings = new(ReadingsAtOnce);

    public async Task<string> RunAsync(IReadOnlyCollection<string> arguments, TimeSpan? timeout = null, string? input = null)
    {
        await connection.EnsureRespondingAsync();
        return await AnswerAsync(arguments, timeout ?? DefaultTimeout, input);
    }

    public Task<string> RunInAsync(string distribution, IEnumerable<string> command, TimeSpan? timeout = null) =>
        RunAsync(["-d", distribution, "--exec", .. command], timeout);

    public Task<string> RunScriptAsync(string distribution, string script, TimeSpan? timeout = null, bool asRoot = false) =>
        RunAsync(ScriptArguments(distribution, asRoot), timeout, ShellScripts.ReadWhole(script));

    public Task<string> ReadAsync(IReadOnlyCollection<string> arguments, TimeSpan? timeout = null, string? input = null) =>
        _readings.RunAsync(string.Join('\0', [.. arguments, input]), () => RunAsync(arguments, timeout, input));

    public Task<string> ReadScriptAsync(string distribution, string script, TimeSpan? timeout = null, bool asRoot = false) =>
        ReadAsync(ScriptArguments(distribution, asRoot), timeout, ShellScripts.ReadWhole(script));

    // For what changes WSL itself, such as copying or removing a distribution.
    public async Task<string> ManageAsync(IReadOnlyCollection<string> arguments, TimeSpan timeout)
    {
        await connection.EnsureRespondingAsync();
        using var operation = connection.Occupy();
        return program.EnsureSuccess(await program.RunAsync(arguments, timeout));
    }

    // For what can bring WSL back, so it also runs while WSL does not respond.
    public async Task RecoverAsync(IReadOnlyCollection<string> arguments, TimeSpan timeout)
    {
        var askedAt = clock.GetUtcNow();
        try
        {
            using (connection.Occupy()) program.EnsureSuccess(await program.RunAsync(arguments, timeout));
        }
        catch (WslTimeoutException)
        {
            await connection.CheckAsync(null, askedAt);
            throw;
        }

        // The first answer may come from a check that started before.
        for (var i = 0; i < 2 && !connection.IsResponding; i++) await connection.CheckAsync();
    }

    // For a command that may have no answer even when all is well.
    public Task TryScriptAsync(string distribution, string script, TimeSpan timeout, bool asRoot = false) =>
        program.RunAsync(ScriptArguments(distribution, asRoot), timeout, ShellScripts.ReadWhole(script));

    public async Task FollowScriptAsync(string distribution, string script, Action<string> onLine)
    {
        await connection.EnsureRespondingAsync();
        program.EnsureSuccess(await program.FollowAsync(ScriptArguments(distribution), ShellScripts.ReadWhole(script), onLine));
    }

    public async Task PipeAsync(IReadOnlyCollection<string> from, IReadOnlyCollection<string> to, TimeSpan timeout)
    {
        await connection.EnsureRespondingAsync();
        using var operation = connection.Occupy();
        await program.PipeAsync(from, to, timeout);
    }

    private static string[] ScriptArguments(string distribution, bool asRoot = false) =>
        ["-d", distribution, .. asRoot ? ["-u", "root"] : Array.Empty<string>(), "--exec", .. ReadScriptFromInput];

    private async Task<string> AnswerAsync(IReadOnlyCollection<string> arguments, TimeSpan timeout, string? input)
    {
        var askedAt = clock.GetUtcNow();
        try
        {
            return program.EnsureSuccess(await program.RunAsync(arguments, timeout, input));
        }
        catch (WslTimeoutException)
        {
            await connection.CheckAsync(FindDistribution(arguments), askedAt);
            await connection.EnsureRespondingAsync();
            throw;
        }
    }

    private static string? FindDistribution(IReadOnlyCollection<string> arguments) => arguments.FirstOrDefault() == "-d" ? arguments.ElementAt(1) : null;
}
