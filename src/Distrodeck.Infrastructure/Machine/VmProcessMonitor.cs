using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Infrastructure.Machine;

// Reads the processes of the WSL virtual machines from the Windows process list. They are protected, so
// Process cannot measure them without administrator rights.
[SupportedOSPlatform("windows")]
internal sealed partial class VmProcessMonitor(TimeProvider clock) : IVmMonitor
{
    private const string DistributionsProcess = "vmmemWSL", ContainersProcess = "vmmemwslc-";

    private const int SystemProcessInformation = 5;
    private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);

    // Offsets in the 64-bit SYSTEM_PROCESS_INFORMATION structure.
    private const int CreateTimeOffset = 32, UserTimeOffset = 40, KernelTimeOffset = 48;
    private const int NameLengthOffset = 56, NamePointerOffset = 64, WorkingSetOffset = 144;

    private (VmProcess Process, long TakenAt)? _previous;

    public VmSample Sample()
    {
        var now = clock.GetTimestamp();
        var (distributions, containerMemory) = ReadVms();
        if (distributions is not { } vm)
        {
            _previous = null;
            return VmSample.Off with { ContainerMemoryBytes = containerMemory };
        }

        var cores = _previous is { } previous && previous.Process.StartedAt == vm.StartedAt && clock.GetElapsedTime(previous.TakenAt, now) is { Ticks: > 0 } elapsed
            ? Math.Max(0, (vm.CpuTicks - previous.Process.CpuTicks) / (double)elapsed.Ticks)
            : 1;
        _previous = (vm, now);
        return new(true, cores, vm.MemoryBytes, vm.StartedAt, containerMemory);
    }

    private static VmProcesses ReadVms()
    {
        var size = 1 << 20;
        while (true)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                var status = NtQuerySystemInformation(SystemProcessInformation, buffer, size, out var requiredSize);
                if (status == StatusInfoLengthMismatch)
                {
                    size = requiredSize + (1 << 16);
                    continue;
                }

                return status == 0 ? FindVms(buffer) : default;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    internal static VmProcesses FindVms(IntPtr entry)
    {
        VmProcess? distributions = null;
        long containerMemory = 0;
        while (true)
        {
            var name = ReadName(entry);
            if (name.SequenceEqual(DistributionsProcess)) distributions = ReadProcess(entry);
            else if (name.StartsWith(ContainersProcess, StringComparison.OrdinalIgnoreCase)) containerMemory += ReadProcess(entry).MemoryBytes;

            var nextEntry = Marshal.ReadInt32(entry);
            if (nextEntry == 0) return new(distributions, containerMemory);
            entry += nextEntry;
        }
    }

    // Read in place: there are hundreds of processes, and this runs every few seconds.
    private static unsafe ReadOnlySpan<char> ReadName(IntPtr entry) =>
        new((void*)Marshal.ReadIntPtr(entry, NamePointerOffset), (ushort)Marshal.ReadInt16(entry, NameLengthOffset) / sizeof(char));

    private static VmProcess ReadProcess(IntPtr entry) => new(
        Marshal.ReadInt64(entry, UserTimeOffset) + Marshal.ReadInt64(entry, KernelTimeOffset),
        Marshal.ReadInt64(entry, WorkingSetOffset),
        DateTime.FromFileTime(Marshal.ReadInt64(entry, CreateTimeOffset)));

    [LibraryImport("ntdll.dll")]
    private static partial int NtQuerySystemInformation(int informationClass, IntPtr buffer, int size, out int requiredSize);

    internal readonly record struct VmProcess(long CpuTicks, long MemoryBytes, DateTime StartedAt);

    internal readonly record struct VmProcesses(VmProcess? Distributions, long ContainerMemoryBytes);
}
