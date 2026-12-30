using Distrodeck.Application.Errors;
using Distrodeck.Application.Sessions;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Tests;

internal sealed class FakeContainerEngine(List<string> calls) : IContainerGateway
{
    private readonly Dictionary<string, string> _running = [];
    private int _starts;

    public List<string> Names { get; } = ["db", "cache"];
    public HashSet<string> Failing { get; } = [];
    public HashSet<string> EndAtOnce { get; } = [];
    public HashSet<string> StartAndFail { get; } = [];
    public Dictionary<string, TaskCompletionSource> Held { get; } = [];
    public Action OnStarted { get; set; } = () => { };
    public bool IsDown { get; set; }
    public bool TellsStarts { get; set; } = true;
    public IEnumerable<string> Running => _running.Keys.Order();

    public void StartOutside(string container) => _running[container] = $"{container}-id {++_starts}";
    public void StopOutside(string container) => _running.Remove(container);

    public Task<IReadOnlyList<Container>> GetContainersAsync(string distribution) => IsDown
        ? Task.FromException<IReadOnlyList<Container>>(new WslException("engine down"))
        : Task.FromResult<IReadOnlyList<Container>>([.. Names.Select(n => new Container(n, _running.ContainsKey(n) ? "running" : "exited", "", "image"))]);

    public Task<IReadOnlyList<Container>> GetWslContainersAsync() => Task.FromResult<IReadOnlyList<Container>>([]);

    public async Task<string?> FindStartAsync(string distribution, ContainerEngine engine, string container)
    {
        await RecordAsync($"ask {container}");
        var start = _running.GetValueOrDefault(container);
        return start is null || TellsStarts ? start : "";
    }

    public async Task StartAsync(string distribution, ContainerEngine engine, string container)
    {
        await RecordAsync($"start {container}");
        if (!EndAtOnce.Contains(container)) StartOutside(container);
        OnStarted();
        if (StartAndFail.Contains(container)) throw new WslException($"start {container} took too long");
    }

    public async Task StopAsync(string distribution, ContainerEngine engine, string container)
    {
        await RecordAsync($"stop {container}");
        StopOutside(container);
    }

    private async Task RecordAsync(string call)
    {
        calls.Add(call);
        if (Held.TryGetValue(call, out var held)) await held.Task;
        if (IsDown || Failing.Contains(call)) throw new WslException($"{call} failed");
    }
}

internal sealed class FakeSessionTerminal(List<string> calls) : ISessionTerminal
{
    private readonly Dictionary<string, (string Line, TaskCompletionSource<int> Exit)> _tabs = [];

    public Dictionary<string, int> Ends { get; } = [];
    public HashSet<string> Failing { get; } = [];
    public bool IsOutside { get; set; }

    public void StartByHand(string line) => _tabs[$"tab {_tabs.Count}"] = (line, new());

    public void End(string text, int exitCode) => _tabs.Values.Single(t => t.Line.EndsWith($"&& {text}", StringComparison.Ordinal)).Exit.TrySetResult(exitCode);

    public bool IsRunning(string distribution, string command) => _tabs.Values.Any(t => t.Line == command && !t.Exit.Task.IsCompleted);

    public Task<SessionTab?> StartAsync(string distribution, string title, string command)
    {
        var text = title.Split(": ")[1];
        calls.Add($"run {text}");
        if (IsOutside) return Task.FromResult<SessionTab?>(null);
        var id = $"tab {_tabs.Count}";
        _tabs[id] = (command, new());
        if (Ends.TryGetValue(text, out var exitCode)) _tabs[id].Exit.SetResult(exitCode);
        return Task.FromResult<SessionTab?>(new(id, _tabs[id].Exit.Task));
    }

    public bool IsRunning(string tabId) => _tabs.TryGetValue(tabId, out var tab) && !tab.Exit.Task.IsCompleted;

    public void Stop(string tabId)
    {
        if (!IsRunning(tabId)) return;
        var text = _tabs[tabId].Line.Split("&& ")[1];
        calls.Add($"end {text}");
        if (Failing.Contains(text)) throw new WslException($"end {text} failed");
        _tabs[tabId].Exit.SetResult(130);
    }
}
