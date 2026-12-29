using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Distrodeck.Presentation.Dialogs;

public sealed partial class FormViewModel(FormRequest request) : ObservableObject
{
    public event EventHandler? Closed;

    public FormRequest Request { get; } = request;

    public FormResult? Result { get; private set; }

    [ObservableProperty] public partial string? Problem { get; private set; }

    public void Accept(FormResult result)
    {
        Problem = Request.Validate(result);
        if (Problem is not null) return;
        Result = result;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void Cancel() => Closed?.Invoke(this, EventArgs.Empty);
}
