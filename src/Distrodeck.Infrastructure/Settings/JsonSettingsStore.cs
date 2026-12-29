using System.Text.Json;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Commands;
using Distrodeck.Infrastructure.Localization;

namespace Distrodeck.Infrastructure.Settings;

internal sealed class JsonSettingsStore : ISettingsStore
{
    private readonly string _file;

    public JsonSettingsStore() : this(AppPaths.Data) { }

    internal JsonSettingsStore(string folder)
    {
        _file = Path.Combine(folder, "settings.json");
        Current = Load();
        TakeAnswerOfInstaller(Path.Combine(folder, "statistics-answer"));
    }

    public UserSettings Current { get; }

    public void Save() => JsonFile.Write(_file, Current);

    private UserSettings Load()
    {
        if (!File.Exists(_file))
            return new UserSettings { Commands = LoadDefaultCommands() };
        try
        {
            var settings = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(_file), JsonFile.Options) ?? new();
            settings.Backup.Upgrade();
            return settings;
        }
        catch (JsonException)
        {
            File.Move(_file, _file + ".invalid", overwrite: true);
            return new UserSettings { Commands = LoadDefaultCommands() };
        }
    }

    // The installer asks about the statistics before there are settings to keep the answer in.
    private void TakeAnswerOfInstaller(string file)
    {
        if (!File.Exists(file)) return;
        Current.SharesStatistics = File.ReadAllText(file).Trim() == "yes";
        Save();
        File.Delete(file);
    }

    internal static List<SavedCommand> LoadDefaultCommands()
    {
        using var stream = LocalizedResource.Open("default-commands", ".json");
        return JsonSerializer.Deserialize<List<SavedCommand>>(stream, JsonFile.Options)!;
    }
}
