using System.IO;
using Distrodeck.Presentation.Dialogs;
using Microsoft.Win32;

namespace Distrodeck.App.Services;

internal sealed class WpfDialogService(WindowManager windows) : IDialogService
{
    public bool Confirm(string title, string message, string actionLabel) =>
        ShowForm(new(title, actionLabel, []) { Message = message }) is not null;

    public FormResult? ShowForm(FormRequest request)
    {
        windows.Show();
        return windows.Window?.ShowForm(request);
    }

    public string? PickFileToOpen(string filter)
    {
        var patterns = string.Join(';', filter.Split('|').Where((_, index) => index % 2 == 1));
        var dialog = new OpenFileDialog { Filter = $"{patterns}|{patterns}|{filter}" };
        return dialog.ShowDialog(windows.Window) == true ? dialog.FileName : null;
    }

    public string? PickFileToSave(string filter, string suggestedName)
    {
        var dialog = new SaveFileDialog { Filter = filter, FileName = suggestedName };
        return dialog.ShowDialog(windows.Window) == true ? Path.GetFullPath(dialog.FileName) : null;
    }

    public string? PickFolder(string title)
    {
        var dialog = new OpenFolderDialog { Title = title };
        return dialog.ShowDialog(windows.Window) == true ? dialog.FolderName : null;
    }
}
