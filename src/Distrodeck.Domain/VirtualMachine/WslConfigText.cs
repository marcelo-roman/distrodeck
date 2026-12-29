namespace Distrodeck.Domain.VirtualMachine;

public static class WslConfigText
{
    private const string General = "general", Vm = "wsl2", Experimental = "experimental";
    private const string NetworkingMode = "networkingMode", MemoryReclaim = "autoMemoryReclaim", IdleTimeout = "instanceIdleTimeout";

    public static string Apply(string text, VmProfile profile)
    {
        var file = new IniText(text);
        file.Set(Vm, "processors", $"{profile.Processors}");
        file.Set(Vm, "memory", $"{profile.MemoryGigabytes}GB");
        return file.ToString();
    }

    public static VmOptions ReadOptions(string text)
    {
        var file = new IniText(text);
        return new(
            file.Get(Vm, NetworkingMode) ?? file.Get(Experimental, NetworkingMode),
            file.Get(Experimental, MemoryReclaim),
            KeepsRunning: IsNever(file.Get(General, IdleTimeout)));
    }

    public static string Apply(string text, VmOptions options)
    {
        var file = new IniText(text);
        var current = ReadOptions(text);
        if (!IsSame(options.NetworkingMode, current.NetworkingMode))
        {
            file.Set(Experimental, NetworkingMode, null); // older versions of WSL read it from there
            file.Set(Vm, NetworkingMode, options.NetworkingMode);
        }

        if (!IsSame(options.MemoryReclaim, current.MemoryReclaim)) file.Set(Experimental, MemoryReclaim, options.MemoryReclaim);
        if (options.KeepsRunning != current.KeepsRunning) file.Set(General, IdleTimeout, options.KeepsRunning ? "-1" : null);
        return file.ToString();
    }

    private static bool IsNever(string? timeout) => int.TryParse(timeout, out var milliseconds) && milliseconds < 0;

    private static bool IsSame(string? first, string? second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
}
