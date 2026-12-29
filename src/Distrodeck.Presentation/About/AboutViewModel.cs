using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Product;
using Distrodeck.Application.Updates;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Updates;

namespace Distrodeck.Presentation.About;

public sealed class AboutViewModel : PageViewModel
{
    private readonly IDesktop _desktop;
    private readonly Notifier _notifier;
    private readonly UpdateChecker _checker;
    private readonly AppUpdate _update;
    private readonly AppEdition _edition;

    public AboutViewModel(IDesktop desktop, Notifier notifier, UpdateChecker checker, AppUpdate update, AppEdition edition)
    {
        (_desktop, _notifier, _checker, _update, _edition) = (desktop, notifier, checker, update, edition);
        checker.Found += (_, _) => Refresh();
        SiteLink = Link(new Uri(ProductInfo.AuthorSite).Host, Glyphs.Globe, ProductInfo.AuthorSite);
        Links =
        [
            Link(Strings.AboutSource, Glyphs.Code, ProductInfo.Repository),
            Link(Strings.AboutProblem, Glyphs.Feedback, ProductInfo.NewIssue),
            Link(Strings.AboutNews, Glyphs.News, ProductInfo.Releases),
        ];
    }

    public override string Title => Strings.About;
    public override string Glyph => Glyphs.Info;

    public string Version { get; } = Strings.AboutVersion.With(typeof(AboutViewModel).Assembly.GetName().Version?.ToString(3));
    public string Message { get; } = Strings.AboutMessage.With(ProductInfo.Author);

    public ActionViewModel UpdateAction => _update.Available is { } release
        ? new(Strings.UpdateToVersion.With(release.Version), Glyphs.Update, new AsyncRelayCommand(_update.RunAsync))
        : new(Strings.CheckUpdates, Glyphs.Refresh, new AsyncRelayCommand(CheckAsync));

    public ActionViewModel SiteLink { get; }
    public IReadOnlyList<ActionViewModel> Links { get; }

    public override void Open() => Refresh();

    public override void Refresh() => OnPropertyChanged(nameof(UpdateAction));

    private async Task CheckAsync()
    {
        if (!_edition.UpdatesItself)
        {
            await _notifier.RunAsync(() => _desktop.OpenUrl(AppEdition.StoreUpdates));
            return;
        }

        if (!await _notifier.RunAsync(_checker.CheckAsync, Strings.CheckingUpdates)) return;
        Refresh();
        if (_checker.Latest is null) _notifier.Show(Strings.UpdateCheckFailed, NotificationKind.Error);
        else if (_update.Available is null) _notifier.Show(Strings.AppUpToDate);
        else _notifier.Show(Strings.NewVersionAvailable.With(_checker.Latest));
    }

    private ActionViewModel Link(string label, string glyph, string address) =>
        new(label, glyph, new AsyncRelayCommand(() => _notifier.RunAsync(() => _desktop.OpenUrl(address))));
}
