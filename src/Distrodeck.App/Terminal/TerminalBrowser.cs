using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Distrodeck.Application.Terminals;
using Distrodeck.Presentation.Terminals;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Distrodeck.App.Terminal;

internal sealed class TerminalBrowser : ContentControl, IDisposable
{
    private static readonly string DataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Distrodeck", "WebView2");
    private static Task<CoreWebView2Environment>? _environment;

    private readonly TerminalPanelViewModel _panel;
    private readonly Dictionary<string, TerminalFeed> _feeds = [];
    private WebView2? _view;
    private bool _isReady;

    public TerminalBrowser(TerminalPanelViewModel panel)
    {
        _panel = panel;
        Focusable = false;
        panel.PropertyChanged += OnPanelChanged;
        panel.Sessions.CollectionChanged += OnSessionsChanged;
    }

    public event EventHandler? Unavailable;
    public event EventHandler? FindRequested;

    public async Task StartAsync()
    {
        if (_view is not null) return;
        Content = _view = new WebView2 { DefaultBackgroundColor = System.Drawing.ColorTranslator.FromHtml(TerminalColors.ToCss(TerminalColors.Background)) };
        try
        {
            _environment ??= CoreWebView2Environment.CreateAsync(userDataFolder: DataFolder);
            await _view.EnsureCoreWebView2Async(await _environment);
            Load(_view.CoreWebView2);
        }
        catch (Exception e) when (e is WebView2RuntimeNotFoundException or COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            _environment = null;
            Unavailable?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Find(string text, bool isBackwards) => Send(new { type = "find", text, isBackwards });

    public void Clear() => Send(new { type = "clear" });

    public void RequestText() => Send(new { type = "read" });

    public void FocusTerminal()
    {
        _view?.Focus();
        if (_panel.Selected is { } tab) Send(new { type = "select", id = tab.Id });
    }

    public void Dispose()
    {
        _panel.PropertyChanged -= OnPanelChanged;
        _panel.Sessions.CollectionChanged -= OnSessionsChanged;
        Reset();
    }

    private void Load(CoreWebView2 core)
    {
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.WebMessageReceived += (_, e) => OnMessage(TerminalMessage.Read(e.WebMessageAsJson));
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.NavigationStarting += (_, e) => e.Cancel = _isReady;
        core.ProcessFailed += (_, _) => Dispatcher.BeginInvoke(RestartAsync);
        core.NavigateToString(TerminalPage.Build());
    }

    private async Task RestartAsync()
    {
        Reset();
        await StartAsync();
    }

    private void Reset()
    {
        _isReady = false;
        foreach (var feed in _feeds.Values) feed.Dispose();
        _feeds.Clear();
        Content = null;
        _view?.Dispose();
        _view = null;
    }

    private void OnMessage(TerminalMessage? message)
    {
        switch (message?.Type)
        {
            case "ready": ShowSessions(); break;
            case "written": _feeds.GetValueOrDefault(message.Id)?.Continue(); break;
            case "input": Find(message.Id)?.Write(message.Text); break;
            case "resize": Find(message.Id)?.Resize(new TerminalSize(message.Cols, message.Rows)); break;
            case "copy": _panel.Copy(message.Text); break;
            case "paste": Paste(); break;
            case "link": _panel.OpenLink(message.Text); break;
            case "toggle": _panel.ToggleCommand.Execute(null); break;
            case "find": FindRequested?.Invoke(this, EventArgs.Empty); break;
            case "text": _ = _panel.SaveLogAsync(message.Text); break;
        }
    }

    private void ShowSessions()
    {
        _isReady = true;
        SendSettings();
        foreach (var session in _panel.Sessions) Follow(session);
        FocusTerminal();
    }

    private void Follow(TerminalSession session) => _feeds[session.Id] = new(session, Send);

    private void OnSessionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_isReady) return;
        foreach (var session in e.NewItems?.OfType<TerminalSession>() ?? []) Follow(session);
        foreach (var session in e.OldItems?.OfType<TerminalSession>() ?? [])
        {
            if (_feeds.Remove(session.Id, out var feed)) feed.Dispose();
            Send(new { type = "remove", id = session.Id });
        }
    }

    private void OnPanelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TerminalPanelViewModel.Selected)) FocusTerminal();
        if (e.PropertyName is nameof(TerminalPanelViewModel.IsOpen) && _panel.IsOpen) SendSettings();
    }

    private void SendSettings() => Send(new
    {
        type = "settings",
        fontSize = _panel.FontSize,
        scrollback = _panel.HistoryLines,
        background = TerminalColors.ToCss(TerminalColors.Background),
        foreground = TerminalColors.ToCss(TerminalColors.Text),
    });

    private void Paste()
    {
        try
        {
            if (Clipboard.ContainsText()) Send(new { type = "paste", text = Clipboard.GetText() });
        }
        catch (COMException)
        {
        }
    }

    private void Send(object message)
    {
        if (_isReady) _view?.CoreWebView2?.PostWebMessageAsJson(TerminalMessage.Write(message));
    }

    private TerminalSession? Find(string id) => _panel.Sessions.FirstOrDefault(s => s.Id == id);
}
