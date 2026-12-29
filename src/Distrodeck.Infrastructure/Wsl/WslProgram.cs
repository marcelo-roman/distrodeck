using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Distrodeck.Application.Errors;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed record CliResult(int ExitCode, string Output, string Error);

// Starting and ending a process may take seconds on a busy computer, so both happen away from the thread of the window.
internal sealed class WslProgram(string path = "wsl.exe")
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public async Task<CliResult> RunAsync(IReadOnlyCollection<string> arguments, TimeSpan timeout, string? input = null)
    {
        using var process = await StartAsync(arguments);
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
            await EndAsync(process);
            throw new WslTimeoutException(timeout);
        }
    }

    public async Task<CliResult> FollowAsync(IReadOnlyCollection<string> arguments, string input, Action<string> onLine)
    {
        using var process = await StartAsync(arguments);
        var error = process.StandardError.ReadToEndAsync();
        await process.StandardInput.WriteAsync(input.ReplaceLineEndings("\n"));
        process.StandardInput.Close();
        while (await process.StandardOutput.ReadLineAsync() is { } line) onLine(line);
        await process.WaitForExitAsync();
        return new(process.ExitCode, "", await error);
    }

    public async Task PipeAsync(IReadOnlyCollection<string> from, IReadOnlyCollection<string> to, TimeSpan timeout)
    {
        using var source = await StartAsync(from);
        using var target = await StartAsync(to);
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
                await EndAsync(source);
            }

            target.StandardInput.Close();
            await Task.WhenAll(source.WaitForExitAsync(deadline.Token), target.WaitForExitAsync(deadline.Token));
            if (!hasTargetEnded) EnsureSuccess(new(source.ExitCode, "", await sourceError));
            EnsureSuccess(new(target.ExitCode, await targetOutput, await targetError));
        }
        catch (OperationCanceledException)
        {
            await Task.WhenAll(EndAsync(source), EndAsync(target));
            throw new WslTimeoutException(timeout);
        }
    }

    public string EnsureSuccess(CliResult result)
    {
        if (result.ExitCode == 0) return result.Output;

        // wsl.exe writes its own errors to the standard output.
        var message = result.Error.Trim() is { Length: > 0 } error ? error : result.Output.Trim();
        throw new WslException(message.Length > 0 ? message : $"{Path.GetFileName(path)}: {result.ExitCode}");
    }

    private Task<Process> StartAsync(IReadOnlyCollection<string> arguments) => Task.Run(() => Start(arguments));

    private static Task EndAsync(Process process) => Task.Run(() =>
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or AggregateException)
        {
            // Windows may refuse to end a process that waits for a WSL that hangs. There is nothing else to do about it here.
        }
    });

    private Process Start(IReadOnlyCollection<string> arguments)
    {
        var startInfo = new ProcessStartInfo(path, arguments)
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

        return Process.Start(startInfo) ?? throw new WslException($"{path} did not start.");
    }
}
