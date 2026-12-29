namespace Distrodeck.Infrastructure.Settings;

internal static class AppPaths
{
    public static string Data { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Distrodeck");
    public static string WslConfig { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".wslconfig");
}
