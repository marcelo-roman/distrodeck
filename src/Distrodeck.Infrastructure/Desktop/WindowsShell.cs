using System.ComponentModel;
using System.Diagnostics;
using Distrodeck.Application.Errors;

namespace Distrodeck.Infrastructure.Desktop;

internal static class WindowsShell
{
    private const int FileNotFound = 2;

    public static void Start(string program, params IEnumerable<string> arguments)
    {
        var startInfo = new ProcessStartInfo(program) { UseShellExecute = true };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);
        try
        {
            Process.Start(startInfo)?.Dispose();
        }
        catch (Win32Exception e) when (e.NativeErrorCode == FileNotFound)
        {
            throw new ProgramNotFoundException(program);
        }
    }

    public static async Task RunElevatedAsync(string program, params IEnumerable<string> arguments)
    {
        var startInfo = new ProcessStartInfo(program) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);
        using var process = Process.Start(startInfo) ?? throw new WslException($"{program} did not start.");
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new WslException($"{program}: {process.ExitCode}");
    }
}
