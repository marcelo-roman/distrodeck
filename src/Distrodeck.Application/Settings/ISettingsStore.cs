namespace Distrodeck.Application.Settings;

public interface ISettingsStore
{
    UserSettings Current { get; }
    void Save();
}
