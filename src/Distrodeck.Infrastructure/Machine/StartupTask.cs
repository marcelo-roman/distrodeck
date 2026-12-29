using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Distrodeck.Infrastructure.Machine;

// Windows.ApplicationModel.StartupTask, called through its binary interface. The usual projection would add 25 MB to every installer.
[SupportedOSPlatform("windows")]
internal sealed unsafe partial class StartupTask : IDisposable
{
    private const string ClassName = "Windows.ApplicationModel.StartupTask";
    private const int Running = 0, Completed = 1;

    // Positions in the tables of functions. The first six belong to IInspectable.
    private const int QueryInterface = 0, Release = 2, GetTask = 7, RequestEnable = 6, DisableTask = 7, ReadState = 8, ReadStatus = 7, GetResults = 8;

    private static readonly Guid StaticsId = new("EE5B60BD-A148-41A7-B26E-E8B88A1E62F8");
    private static readonly Guid AsyncInfoId = new("00000036-0000-0000-C000-000000000046");
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly nint _task;

    private StartupTask(nint task) => _task = task;

    public enum TaskState
    {
        Disabled,
        DisabledByUser,
        Enabled,
        DisabledByPolicy,
        EnabledByPolicy,
    }

    public TaskState State
    {
        get
        {
            TaskState state;
            Check(((delegate* unmanaged<nint, TaskState*, int>)Function(_task, ReadState))(_task, &state));
            return state;
        }
    }

    public static StartupTask Open(string id)
    {
        using var className = new WindowsString(ClassName);
        using var taskId = new WindowsString(id);
        Check(RoGetActivationFactory(className.Handle, StaticsId, out var statics));
        try
        {
            nint operation;
            Check(((delegate* unmanaged<nint, nint, nint*, int>)Function(statics, GetTask))(statics, taskId.Handle, &operation));
            nint task;
            Complete(operation, &task);
            return new(task);
        }
        finally
        {
            Free(statics);
        }
    }

    // Windows does not enable what the user or a policy disabled: the state tells what happened.
    public void Enable()
    {
        nint operation;
        Check(((delegate* unmanaged<nint, nint*, int>)Function(_task, RequestEnable))(_task, &operation));
        TaskState state;
        Complete(operation, &state);
    }

    public void Disable() => Check(((delegate* unmanaged<nint, int>)Function(_task, DisableTask))(_task));

    public void Dispose() => Free(_task);

    private static void Complete(nint operation, void* result)
    {
        try
        {
            var status = WaitFor(operation);
            // A failed operation gives its error here.
            Check(((delegate* unmanaged<nint, void*, int>)Function(operation, GetResults))(operation, result));
            if (status != Completed) throw new OperationCanceledException();
        }
        finally
        {
            Free(operation);
        }
    }

    private static int WaitFor(nint operation)
    {
        var info = ReadInfoOf(operation);
        try
        {
            var status = Running;
            return SpinWait.SpinUntil(() => (status = ReadStatusOf(info)) != Running, Timeout) ? status : throw new TimeoutException();
        }
        finally
        {
            Free(info);
        }
    }

    private static nint ReadInfoOf(nint operation)
    {
        var id = AsyncInfoId;
        nint info;
        Check(((delegate* unmanaged<nint, Guid*, nint*, int>)Function(operation, QueryInterface))(operation, &id, &info));
        return info;
    }

    private static int ReadStatusOf(nint info)
    {
        int status;
        Check(((delegate* unmanaged<nint, int*, int>)Function(info, ReadStatus))(info, &status));
        return status;
    }

    private static nint Function(nint instance, int position) => (*(nint**)instance)[position];

    private static void Free(nint instance) => _ = ((delegate* unmanaged<nint, uint>)Function(instance, Release))(instance);

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    [LibraryImport("combase.dll")]
    private static partial int RoGetActivationFactory(nint className, in Guid id, out nint factory);

    private sealed partial class WindowsString : IDisposable
    {
        public WindowsString(string text)
        {
            Check(WindowsCreateString(text, text.Length, out var handle));
            Handle = handle;
        }

        public nint Handle { get; }

        public void Dispose() => _ = WindowsDeleteString(Handle);

        [LibraryImport("combase.dll", StringMarshalling = StringMarshalling.Utf16)]
        private static partial int WindowsCreateString(string text, int length, out nint handle);

        [LibraryImport("combase.dll")]
        private static partial int WindowsDeleteString(nint handle);
    }
}
