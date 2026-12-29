using System.Globalization;
using System.Text.RegularExpressions;

namespace Distrodeck.Domain.VirtualMachine;

public sealed partial record VmLimits(long? MemoryBytes, int? Processors)
{
    public static VmLimits Parse(string wslConfig)
    {
        long? memory = null;
        if (MemoryLine().Match(wslConfig) is { Success: true } m)
        {
            var isGigabytes = m.Groups[2].Value.Equals("GB", StringComparison.OrdinalIgnoreCase);
            memory = long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) << (isGigabytes ? 30 : 20);
        }

        int? processors = ProcessorsLine().Match(wslConfig) is { Success: true } p
            ? int.Parse(p.Groups[1].Value, CultureInfo.InvariantCulture)
            : null;
        return new(memory, processors);
    }

    [GeneratedRegex(@"^\s*memory\s*=\s*(\d+)\s*(GB|MB)", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex MemoryLine();

    [GeneratedRegex(@"^\s*processors\s*=\s*(\d+)", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex ProcessorsLine();
}
