using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Product;
using Distrodeck.Application.Statistics;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Statistics;

// The question on the home page and the switch in the settings. Neither shows up in a build that cannot send anything.
public sealed partial class StatisticsViewModel(StatisticsRecorder recorder, IDesktop desktop, Notifier notifier) : ObservableObject
{
    public bool IsAvailable => recorder.IsAvailable;
    public bool NeedsAnswer => recorder.NeedsAnswer;
    public bool IsOn { get => recorder.IsOn; set => Answer(value); }

    [RelayCommand]
    private void Accept() => Answer(true);

    [RelayCommand]
    private void Refuse() => Answer(false);

    [RelayCommand]
    private Task ReadMore() => notifier.RunAsync(() => desktop.OpenUrl(ProductInfo.DocumentAt(Strings.PrivacyDocument)));

    private void Answer(bool isAccepted)
    {
        recorder.Answer(isAccepted);
        OnPropertyChanged(string.Empty);
    }
}
