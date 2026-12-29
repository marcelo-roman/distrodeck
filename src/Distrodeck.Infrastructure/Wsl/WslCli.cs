using System.Diagnostics;
using System.Text;
using Distrodeck.Application.Errors;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed record CliResult(int ExitCode, string Output, string Error);

internal sealed class WslCli(string program = "wsl.exe")
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly string[] ReadScriptFromInput = ["sh", "-c", "command -v bash >/dev/null 2>&1 && exec bash -s; exec sh -s"];

    public async Task<string> RunAsync(IEnumerable<string> arguments, TimeSpan? timeout = null, string? input = null)
    {
        var result = await ExecuteAsync(arguments, timeout ?? DefaultTimeout, input);
        EnsureSuccess(result);
        return result.Output;
    }

    private void EnsureSuccess(CliResult result)
    {
        if (result.ExitCode == 0) return;

        // wsl.exe writes its own errors to the standard output.
        var message = result.Error.Trim() is { Length: > 0 } error ? error : result.Output.Trim();
        throw new WslException(message.Length > 0 ? message : $"{Path.GetFileName(program)}: {result.ExitCode}");
    }

    public Task<string> RunInAsync(string distribution, IEnumerable<string> command, TimeSpan? timeout = null) =>
        RunAsync(["-d", distribution, "--exec", .. command], timeout);

    public Task<string> RunScriptAsync(string distribution, string script, TimeSpan? timeout = null, bool asRoot = false) =>
        RunAsync(["-d", distribution, .. asRoot ? ["-u", "root"] : Array.Empty<string>(), "--exec", .. ReadScriptFromInput], timeout, ShellScripts.ReadWhole(script));

    public async Task FollowScriptAsync(string distribution, string script, Action<string> onLine)
    {
        using var process = Start(["-d", distribution, "--exec", .. ReadScriptFromInput]);
        var error = process.StandardError.ReadToEndAsync();
        await process.StandardInput.WriteAsync(ShellScripts.ReadWhole(script).ReplaceLineEndings("\n"));
        process.StandardInput.Close();
        while (await process.StandardOutput.ReadLineAsync() is { } line) onLine(line);
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new WslException(await error is { Length: > 0 } message ? message.Trim() : $"wsl.exe: {process.ExitCode}");
    }

    public async Task PipeAsync(IEnumerable<string> from, IEnumerable<string> to, TimeSpan timeout)
    {
        using var source = Start(from);
        using var target = Start(to);
        using var deadline = new CancellationTokenSource(timeout);
        try
        {
            source.StandardInput.Close();
            var sourceError = source.StandardError.ReadToEndAsync(deadline.Token);
            var targetError = target.StandardError.ReadToEndAsync(deadline.Token);
            var targetOutput = target.StandardOutput.ReadToEndAsync(deadline.Token);
            var hasTargetEnded = false;
            try
            {
                await source.StandardOutput.BaseStream.CopyToAsync(target.StandardInput.BaseStream, deadline.Token);
            }
            catch (IOException)
            {
                hasTargetEnded = true;
                source.Kill(entireProcessTree: true);
            }

            target.StandardInput.Close();
            await Task.WhenAll(source.WaitForExitAsync(deadline.Token), target.WaitForExitAsync(deadline.Token));
            if (!hasTargetEnded) EnsureSuccess(new(source.ExitCode, "", await sourceError));
            EnsureSuccess(new(target.ExitCode, await targetOutput, await targetError));
        }
        catch (OperationCanceledException)
        {
            source.Kill(entireProcessTree: true);
            target.Kill(entireProcessTree: true);
            throw new WslTimeoutException(timeout);
        }
    }

    private async Task<CliResult> ExecuteAsync(IEnumerable<string> arguments, TimeSpan timeout, string? input)
    {
        using var process = Start(arguments);
        using var deadline = new CancellationTokenSource(timeout);
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
            var error = process.StandardError.ReadToEndAsync(deadline.Token);
            if (input is not null) await process.StandardInput.WriteAsync(input.ReplaceLineEndings("\n").AsMemory(), deadline.Token);
            process.StandardInput.Close();
            await process.WaitForExitAsync(deadline.Token);
            return new(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new WslTimeoutException(timeout);
        }
    }

    private Process Start(IEnumerable<string> arguments)
    {
        var startInfo = new ProcessStartInfo(program, arguments)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        startInfo.Environment["WSL_UTF8"] = "1";

        return Process.Start(startInfo) ?? throw new WslException($"{program} did not start.");
    }
}
