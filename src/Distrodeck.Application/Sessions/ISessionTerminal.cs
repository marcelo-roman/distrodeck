namespace Distrodeck.Application.Sessions;

public interface ISessionTerminal
{
    bool IsRunning(string distribution, string command);

    // Null when the command opens in a terminal outside the app, which can be neither followed nor stopped.
    Task<SessionTab?> StartAsync(string distribution, string title, string command);

    bool IsRunning(string tabId);
    void Stop(string tabId);
}
