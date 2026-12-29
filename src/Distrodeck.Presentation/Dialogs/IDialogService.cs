namespace Distrodeck.Presentation.Dialogs;

public interface IDialogService
{
    bool Confirm(string title, string message, string actionLabel);
    FormResult? ShowForm(FormRequest request);
    string? PickFileToOpen(string filter);
    string? PickFileToSave(string filter, string suggestedName);
    string? PickFolder(string title);
}
