using Distrodeck.Application.Settings;

namespace Distrodeck.Presentation.Shell;

public interface IAppHost
{
    void ApplyTheme(AppTheme theme);
    void Restart();

    void ExitForUpdate();
}
