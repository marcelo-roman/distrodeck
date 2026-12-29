using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Distrodeck.Application.Terminals;
using Microsoft.Win32.SafeHandles;

namespace Distrodeck.Infrastructure.Desktop;

[SupportedOSPlatform("windows")]
internal sealed partial class PseudoConsole : ITerminalProcess
{
    private const uint ExtendedStartupInfo = 0x00080000;
    private const uint UseStandardHandles = 0x00000100;
    private const nint PseudoConsoleAttribute = 0x00020016;
    private const uint WaitForever = 0xFFFFFFFF;
    private const uint ClosingTime = 5000;

    private readonly Lock _lock = new();
    private readonly FileStream _input;
    private readonly nint _console;
    private readonly nint _process;
    private bool _isClosed;

    public PseudoConsole(string commandLine, TerminalSize size, Action<ReadOnlyMemory<byte>> onOutput, Action<int> onExit)
    {
        Check(CreatePipe(out var inputRead, out var inputWrite, 0, 0));
        Check(CreatePipe(out var outputRead, out var outputWrite, 0, 0));
        using (inputRead)
        using (outputWrite)
        {
            Marshal.ThrowExceptionForHR(CreatePseudoConsole(ToCoordinates(size), inputRead, outputWrite, 0, out _console));
            try
            {
                _process = StartProcess(commandLine, _console);
            }
            catch
            {
                ClosePseudoConsole(_console);
                inputWrite.Dispose();
                outputRead.Dispose();
                throw;
            }
        }

        _input = new(inputWrite, FileAccess.Write, bufferSize: 0);
        var reading = Task.Factory.StartNew(() => ReadOutput(outputRead, onOutput), TaskCreationOptions.LongRunning);
        _ = Task.Factory.StartNew(() => WaitForExit(reading, onExit), TaskCreationOptions.LongRunning);
    }

    public void Write(string text)
    {
        lock (_lock)
        {
            if (_isClosed) return;
            try
            {
                _input.Write(Encoding.UTF8.GetBytes(text));
            }
            catch (IOException)
            {
            }
        }
    }

    public void Resize(TerminalSize size)
    {
        lock (_lock)
        {
            if (!_isClosed) _ = ResizePseudoConsole(_console, ToCoordinates(size));
        }
    }

    public void Dispose() => Close();

    private void Close()
    {
        lock (_lock)
        {
            if (_isClosed) return;
            _isClosed = true;
        }

        // Older versions of Windows only return after the last output is read.
        _ = Task.Run(() =>
        {
            ClosePseudoConsole(_console);
            _input.Dispose();
        });
    }

    private static void ReadOutput(SafeFileHandle handle, Action<ReadOnlyMemory<byte>> onOutput)
    {
        using var output = new FileStream(handle, FileAccess.Read, bufferSize: 0);
        var buffer = new byte[32 * 1024];
        try
        {
            while (output.Read(buffer) is > 0 and var count) onOutput(buffer.AsMemory(0, count));
        }
        catch (IOException)
        {
        }
    }

    private void WaitForExit(Task reading, Action<int> onExit)
    {
        while (WaitForSingleObject(_process, _isClosed ? ClosingTime : 250) != 0)
        {
            if (_isClosed && WaitForSingleObject(_process, ClosingTime) != 0) _ = TerminateProcess(_process, 1);
        }

        _ = GetExitCodeProcess(_process, out var exitCode);
        CloseHandle(_process);
        Close();
        reading.Wait();
        onExit(unchecked((int)exitCode));
    }

    private static nint StartProcess(string commandLine, nint console)
    {
        nint size = 0;
        _ = InitializeProcThreadAttributeList(0, 1, 0, ref size); // fails on purpose, to tell the size
        var attributes = Marshal.AllocHGlobal(size);
        try
        {
            Check(InitializeProcThreadAttributeList(attributes, 1, 0, ref size));
            Check(UpdateProcThreadAttribute(attributes, 0, PseudoConsoleAttribute, console, nint.Size, 0, 0));
            // Empty standard handles keep the program from inheriting the ones of the app, which would bypass the console.
            var startup = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>(), Flags = UseStandardHandles, Attributes = attributes };
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Check(CreateProcess(null, [.. commandLine, '\0'], 0, 0, false, ExtendedStartupInfo, 0, home, ref startup, out var process));
            CloseHandle(process.Thread);
            DeleteProcThreadAttributeList(attributes);
            return process.Process;
        }
        finally
        {
            Marshal.FreeHGlobal(attributes);
        }
    }

    private static Coordinates ToCoordinates(TerminalSize size) => new((short)Math.Clamp(size.Columns, 2, 1000), (short)Math.Clamp(size.Rows, 1, 1000));

    private static void Check(bool succeeded)
    {
        if (!succeeded) throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    private readonly record struct Coordinates(short Columns, short Rows);

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfo
    {
        public int Size;
        public nint Reserved, Desktop, Title;
        public int X, Y, Width, Height, WidthInCharacters, HeightInCharacters, FillAttribute;
        public uint Flags;
        public short ShowWindow, ReservedSize;
        public nint ReservedData, Input, Output, Error, Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo
    {
        public nint Process, Thread;
        public int ProcessId, ThreadId;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreatePipe(out SafeFileHandle read, out SafeFileHandle write, nint security, int size);

    [LibraryImport("kernel32.dll")]
    private static partial int CreatePseudoConsole(Coordinates size, SafeFileHandle input, SafeFileHandle output, uint flags, out nint console);

    [LibraryImport("kernel32.dll")]
    private static partial int ResizePseudoConsole(nint console, Coordinates size);

    [LibraryImport("kernel32.dll")]
    private static partial void ClosePseudoConsole(nint console);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool InitializeProcThreadAttributeList(nint list, int count, int flags, ref nint size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UpdateProcThreadAttribute(nint list, uint flags, nint attribute, nint value, nint size, nint previousValue, nint returnSize);

    [LibraryImport("kernel32.dll")]
    private static partial void DeleteProcThreadAttributeList(nint list);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateProcessW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcess(string? application, [In] char[] commandLine, nint processSecurity, nint threadSecurity,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles, uint flags, nint environment, string directory, ref StartupInfo startup, out ProcessInfo process);

    [LibraryImport("kernel32.dll")]
    private static partial uint WaitForSingleObject(nint handle, uint milliseconds);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(nint process, out uint exitCode);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateProcess(nint process, uint exitCode);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
