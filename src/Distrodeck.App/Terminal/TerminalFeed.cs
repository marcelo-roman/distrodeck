using System.Windows.Threading;
using Distrodeck.Presentation.Terminals;

namespace Distrodeck.App.Terminal;

internal sealed class TerminalFeed : IDisposable
{
    private const int LargestPiece = 64 * 1024;

    private readonly TerminalSession _session;
    private readonly Action<object> _send;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private long _position;
    private int _isScheduled;
    private bool _isWaiting;

    public TerminalFeed(TerminalSession session, Action<object> send)
    {
        (_session, _send) = (session, send);
        session.OutputArrived += OnOutput;
        SendNext();
    }

    public void Continue()
    {
        _isWaiting = false;
        SendNext();
    }

    public void Dispose() => _session.OutputArrived -= OnOutput;

    private void OnOutput(object? sender, EventArgs e)
    {
        if (Interlocked.Exchange(ref _isScheduled, 1) == 0) _dispatcher.BeginInvoke(SendNext, DispatcherPriority.Background);
    }

    private void SendNext()
    {
        Interlocked.Exchange(ref _isScheduled, 0);
        if (_isWaiting) return;
        var (data, skipped) = _session.Transcript.Read(ref _position, LargestPiece);
        if (data.Length == 0) return;
        _isWaiting = true;
        _send(new { type = "write", id = _session.Id, data = Convert.ToBase64String(data), isReset = skipped });
    }
}
