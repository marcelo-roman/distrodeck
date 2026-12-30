using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Terminals;
using Distrodeck.Domain.Audit;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Terminals;

public enum TerminalState { Running, Succeeded, Failed, Stopped }

public sealed partial class TerminalSession : ObservableObject, IDisposable
{
    private const int Interrupted = 130;

    private readonly ITerminalHost _host;
    private readonly IReadOnlyList<IReadOnlyList<string>> _commandLines;
    private readonly SynchronizationContext? _interface = SynchronizationContext.Current;
    private readonly TaskCompletionSource<TerminalState> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private ITerminalProcess? _process;
    private TerminalSize _size = TerminalSize.Default;
    private int _step;

    public TerminalSession(ITerminalHost host, string title, IReadOnlyList<IReadOnlyList<string>> commandLines) =>
        (_host, Title, _commandLines) = (host, title, commandLines);

    public event EventHandler? OutputArrived;

    public string Id { get; } = Guid.NewGuid().ToString("N");
    public string Title { get; }
    public string Distribution { get; init; } = "";
    public IReadOnlyList<TerminalStep> Steps { get; init; } = [];

    public bool IsShell { get; init; }

    public bool IsJob { get; init; }

    public Action? Repeat { get; set; }

    public TerminalTranscript Transcript { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunning), nameof(StateText))]
    public partial TerminalState State { get; private set; }

    public bool IsRunning => State is TerminalState.Running;

    public int ExitCode { get; private set; }

    public string StateText => State switch
    {
        TerminalState.Succeeded => Strings.TerminalSucceeded,
        TerminalState.Failed => Strings.TerminalFailed.With(ExitCode),
        TerminalState.Stopped => Strings.TerminalStopped,
        _ => Strings.Running,
    };

    public Task<TerminalState> Completion => _completion.Task;

    public void Start()
    {
        try
        {
            _process = _host.Start(_commandLines[_step], _size, OnOutput, exitCode => Post(() => OnExit(exitCode)));
        }
        catch (ExternalException e)
        {
            OnOutput(System.Text.Encoding.UTF8.GetBytes(e.Message));
            Finish(TerminalState.Failed, e.ErrorCode);
        }
    }

    public void Write(string text)
    {
        if (IsRunning) _process?.Write(text);
    }

    public void Resize(TerminalSize size)
    {
        if (size == _size) return;
        _size = size;
        _process?.Resize(size);
    }

    public void Stop()
    {
        if (!IsRunning) return;
        Finish(TerminalState.Stopped, Interrupted);
        _process?.Dispose();
    }

    public void Dispose() => Stop();

    private void OnOutput(ReadOnlyMemory<byte> data)
    {
        Transcript.Append(data.Span);
        OutputArrived?.Invoke(this, EventArgs.Empty);
    }

    private void OnExit(int exitCode)
    {
        if (!IsRunning) return;
        if (exitCode == 0 && _step + 1 < _commandLines.Count)
        {
            _step++;
            Start();
            return;
        }

        Finish(exitCode switch { 0 => TerminalState.Succeeded, Interrupted => TerminalState.Stopped, _ => TerminalState.Failed }, exitCode);
    }

    private void Finish(TerminalState state, int exitCode)
    {
        ExitCode = exitCode;
        State = state;
        _completion.TrySetResult(state);
    }

    private void Post(Action action)
    {
        if (_interface is null) action();
        else _interface.Post(_ => action(), null);
    }
}
