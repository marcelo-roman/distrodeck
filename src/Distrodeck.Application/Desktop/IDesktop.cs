namespace Distrodeck.Application.Desktop;

public interface IDesktop
{
    void OpenTerminal(string distribution, string? directory = null, string? title = null);
    void OpenEditor(string distribution, string directory);
    void OpenFolder(string distribution, string directory);
    void EditVmConfiguration();
    void OpenUrl(string url);

    void OpenDataFolder();
}
