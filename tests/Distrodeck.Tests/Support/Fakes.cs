using System.Text;
using Distrodeck.Application.Activity;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Backups;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Errors;
using Distrodeck.Application.Maintenance;
using Distrodeck.Application.Product;
using Distrodeck.Application.Settings;
using Distrodeck.Application.Terminals;
using Distrodeck.Application.Tools;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Activity;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.Distributions;
using Distrodeck.Domain.Maintenance;
using Distrodeck.Domain.Tools;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Presentation.Shell;

namespace Distrodeck.Tests;

internal static class Fakes
{
    public static AppEdition Classic { get; } = new(IsStorePackage: false, CacheFolder: "");
    public static AppEdition Store { get; } = Classic with { IsStorePackage = true };

    public static Distribution Distribution(string name, bool isDefault = false, long diskBytes = 100) =>
        new(name, 2, isDefault, false, "", $@"C:\wsl\{name}\ext4.vhdx", diskBytes);
}

internal sealed class FakeSettingsStore : ISettingsStore
{
    public UserSettings Current { get; } = new();
    public int Saves { get; private set; }
    public void Save() => Saves++;
}

internal sealed class FakeDiskSpace(long freeBytes) : IDiskSpace
{
    public VolumeSpace GetVolume(string path) => new(freeBytes, freeBytes * 2);
    public bool IsSameVolume(string first, string second) => first[0] == second[0];
}

internal sealed class FakeDistributionGateway(params Distribution[] registered) : IDistributionGateway
{
    public List<string> Calls { get; } = [];
    public HashSet<string> Running { get; } = [];
    public List<Distribution> Registered { get; } = [.. registered];

    public IReadOnlyList<Distribution> ReadRegistered() => [.. Registered];
    public Task<IReadOnlySet<string>> GetRunningNamesAsync() { Calls.Add("running"); return Task.FromResult<IReadOnlySet<string>>(Running); }
    public Task<IReadOnlyList<OnlineDistribution>> GetOnlineCatalogAsync() => Task.FromResult<IReadOnlyList<OnlineDistribution>>([new("Debian", "Debian GNU/Linux")]);
    public Task InstallAsync(string onlineId, string name) => Record($"install {onlineId} {name}");
    public Task CreateUserAsync(string name, string user, string password) => Record($"user {name} {user}");
    public Task<string> GetDefaultUserAsync(string name) => Task.FromResult("ana");
    public Task SetDefaultUserAsync(string name, string user) => Record($"default user {name} {user}");
    public Task<long> GetUsedBytesAsync(string name) => Task.FromResult(500L);
    public Task<long> GetDiskCapacityAsync(string name) { Calls.Add($"capacity {name}"); return Task.FromResult(256L << 30); }
    public Task ResizeDiskAsync(string name, int gigabytes) => Record($"resize {name} {gigabytes}");
    public Task CloneAsync(string name, string newName) => Record($"clone {name} {newName}");
    public TaskCompletionSource? StartDelay { get; set; }
    public Task StartAsync(string name) { Calls.Add($"start {name}"); return StartDelay?.Task ?? Task.CompletedTask; }
    public Task SetDefaultAsync(string name) => Record($"default {name}");
    public Task TerminateAsync(string name) => Record($"stop {name}");
    public Task ExportAsync(string name, string filePath) => Record($"export {name} {filePath}");
    public Task ImportAsync(string name, string filePath) => Record($"import {name} {filePath}");
    public Task ImportInPlaceAsync(string name, string filePath) => Record($"import in place {name} {filePath}");
    public Task MoveAsync(string name, string folder) => Record($"move {name} {folder}");
    public Task UnregisterAsync(string name) { Registered.RemoveAll(d => d.Name == name); return Record($"delete {name}"); }
    public Task ShutdownAsync(bool isForced = false) => Record(isForced ? "force shutdown" : "shutdown");

    private Task Record(string call)
    {
        Calls.Add(call);
        return Task.CompletedTask;
    }
}

internal sealed class FakeVirtualDisk(List<string> calls) : IVirtualDisk
{
    public Task WaitUntilReleasedAsync(string path) { calls.Add("wait"); return Task.CompletedTask; }
    public Task CompactAsync(string path) { calls.Add("compact"); return Task.CompletedTask; }
}

internal sealed class FakeMaintenanceGateway(List<string> calls) : IMaintenanceGateway
{
    public Task<CleanupReport> FindReclaimableAsync(string distribution, string projectsFolder) => Task.FromResult(new CleanupReport([new("node_modules:old/app", 1L << 30), new("zone-identifier", 4096), new("pip", 4096)], 10));
    public Task CleanAsync(string distribution, CleanupItem item, string projectsFolder) { calls.Add($"clean {item.Id}"); return Task.CompletedTask; }
    public Task TrimAsync(string distribution) { calls.Add($"trim {distribution}"); return Task.CompletedTask; }
    public Task<IReadOnlyDictionary<string, string>> ReadHealthAsync(string distribution) => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());
    public Task RepairAsync(string distribution, HealthTopic topic) => Task.CompletedTask;
}

internal sealed class FakeBackupFiles : IBackupFiles
{
    public List<BackupFile> Files { get; } = [];
    public bool IsDamaged { get; set; }
    public IReadOnlyList<BackupFile> List(string folder) => [.. Files];
    public void Delete(string path) => Files.RemoveAll(f => f.Path == path);

    public Task VerifyAsync(string path)
    {
        Files.Add(new(path, 1, DateTime.Now));
        return IsDamaged ? Task.FromException(new DamagedBackupException()) : Task.CompletedTask;
    }
}

internal sealed class FakeClock : TimeProvider
{
    // Only a test that fails waits for this long.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly Lock _lock = new();
    private readonly List<Timer> _timers = [];
    private TaskCompletionSource _hasTimer = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public DateTimeOffset Now
    {
        get;
        set
        {
            field = value;
            foreach (var timer in TakeDue(value)) timer.Fire();
        }
    } = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public override DateTimeOffset GetUtcNow() => Now;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new Timer(this, () => callback(state), Now + dueTime);
        lock (_lock)
        {
            _timers.Add(timer);
            _hasTimer.TrySetResult();
        }

        return timer;
    }

    // Moves the time each time the work waits for it.
    public async Task FinishAsync(Task work, TimeSpan step)
    {
        while (await Task.WhenAny(work, WaitForTimer()).WaitAsync(Patience) != work) Now += step;
        await work;
    }

    private Task WaitForTimer()
    {
        lock (_lock) return _hasTimer.Task;
    }

    private List<Timer> TakeDue(DateTimeOffset now)
    {
        lock (_lock)
        {
            var due = _timers.FindAll(t => t.DueAt <= now);
            due.ForEach(Remove);
            return due;
        }
    }

    private void Remove(Timer timer)
    {
        lock (_lock)
        {
            if (_timers.Remove(timer) && _timers.Count == 0) _hasTimer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    // Fires once, when the time is moved past it.
    private sealed class Timer(FakeClock clock, Action callback, DateTimeOffset dueAt) : ITimer
    {
        public DateTimeOffset DueAt => dueAt;
        public void Fire() => callback();
        public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();
        public void Dispose() => clock.Remove(this);
        public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
    }
}

internal sealed class FakeProbe : IWslProbe
{
    public bool Answers { get; set; } = true;
    public int Asked { get; private set; }
    public Task<bool> AnswersAsync(string? distribution) { Asked++; return Task.FromResult(Answers); }
}

internal sealed class FakeActivity : IActivityGateway
{
    public List<string> Measured { get; } = [];
    public List<string> Ended { get; } = [];
    public int Readings { get; private set; }
    public Exception? Failure { get; set; }
    public ActivitySnapshot Snapshot { get; set; } = new([], []);

    public Task<DistributionLoad> MeasureAsync(string distribution)
    {
        Measured.Add(distribution);
        return Task.FromResult(new DistributionLoad(distribution == "Ubuntu" ? 2L << 30 : 1L << 30, 1));
    }

    public Task<ActivitySnapshot> ReadAsync(string distribution)
    {
        Readings++;
        return Failure is { } failure ? Task.FromException<ActivitySnapshot>(failure) : Task.FromResult(Snapshot);
    }

    public Task<PortsSnapshot> ReadPortsAsync(string distribution) => Task.FromResult(new PortsSnapshot([], ""));

    public Task EndProcessesAsync(string distribution, IReadOnlyList<(int Id, string Name)> processes)
    {
        Ended.AddRange(processes.Select(p => $"{p.Id}:{p.Name}"));
        return Task.CompletedTask;
    }
}

internal sealed class FakeAuditStore : IAuditStore
{
    public List<AuditEntry> Entries { get; } = [];
    public IReadOnlyList<AuditEntry> Load() => [.. Entries];
    public void Append(AuditEntry entry) => Entries.Add(entry);

    public void Replace(IReadOnlyList<AuditEntry> entries)
    {
        List<AuditEntry> kept = [.. entries];
        Entries.Clear();
        Entries.AddRange(kept);
    }
}

internal sealed class FakeTextFiles : ITextFiles
{
    public Dictionary<string, string> Saved { get; } = [];
    public void Save(string path, string content) => Saved[path] = content;
}

internal sealed class FakeTerminalLooks : ITerminalLooks
{
    public Dictionary<string, TerminalLook> Looks { get; } = [];
    public TerminalLook Find(string distribution) => Looks.GetValueOrDefault(distribution) ?? new();
}

internal sealed class FakeTerminalHost : ITerminalHost
{
    public List<Process> Started { get; } = [];
    public Process Last => Started[^1];

    public ITerminalProcess Start(IReadOnlyList<string> commandLine, TerminalSize size, Action<ReadOnlyMemory<byte>> onOutput, Action<int> onExit)
    {
        Started.Add(new(commandLine, onOutput, onExit));
        return Last;
    }

    internal sealed class Process(IReadOnlyList<string> commandLine, Action<ReadOnlyMemory<byte>> onOutput, Action<int> onExit) : ITerminalProcess
    {
        public string CommandLine { get; } = string.Join(' ', commandLine);
        public string Typed { get; private set; } = "";
        public bool IsDisposed { get; private set; }
        public void Print(string text) => onOutput(Encoding.UTF8.GetBytes(text));
        public void Exit(int code) => onExit(code);
        public void Write(string text) => Typed += text;
        public void Resize(TerminalSize size) { }
        public void Dispose() => IsDisposed = true;
    }
}

internal sealed class FakeLauncher(CommandTarget target = CommandTarget.Linux) : ICommandLauncher
{
    public List<string> Launched { get; } = [];
    public CommandTarget Target => target;
    public IReadOnlyList<string> BuildCommandLine(TerminalStep step, string distribution) => [$"{target}", distribution, step.Text];

    public Task LaunchAsync(TerminalStep step, string title, string distribution)
    {
        Launched.Add($"{distribution}: {step.Text}");
        return Task.CompletedTask;
    }
}

internal sealed class FakeAppHost : IAppHost
{
    public List<string> Calls { get; } = [];
    public void ApplyTheme(AppTheme theme) => Calls.Add($"theme {theme}");
    public void Restart() => Calls.Add("restart");
    public void ExitForUpdate() => Calls.Add("exit");
}

internal sealed class FakeToolGateway : IToolGateway
{
    public Task<IReadOnlyList<PackageUpdate>> GetPackageUpdatesAsync(string distribution) => Task.FromResult<IReadOnlyList<PackageUpdate>>([new("curl", "8.1", "8.2")]);
    public string BuildPreparation(string tool, string home) => $"prepare {tool}";
    public string BuildInstallation(string tool, string folder) => $"install {tool} {folder}";
    public string BuildRemoval(string tool, string path) => $"remove {tool} {path}";
    public string BuildPackageUpdate(IReadOnlyList<string> packages) => $"update {string.Join(' ', packages)}";
}

internal sealed class FixedLimits(int processors = 8) : IVmConfiguration
{
    public VmLimits ReadLimits() => new(null, processors);
    public VmOptions ReadOptions() => WslConfigText.ReadOptions("");
    public void Apply(VmProfile profile) { }
    public void Apply(VmOptions options) { }
}
