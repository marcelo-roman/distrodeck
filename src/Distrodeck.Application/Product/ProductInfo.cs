using System.Reflection;

namespace Distrodeck.Application.Product;

public static class ProductInfo
{
    private static readonly Assembly Assembly = typeof(ProductInfo).Assembly;

    public static string Author { get; } = Assembly.GetCustomAttribute<AssemblyCompanyAttribute>()!.Company;
    public static string AuthorSite { get; } = ReadMetadata("AuthorUrl");
    public static string Repository { get; } = ReadMetadata("RepositoryUrl");

    public static string StatisticsKey { get; } = ReadMetadata("StatisticsKey");

    public static string Issues => $"{Repository}/issues";
    public static string NewIssue => $"{Issues}/new";
    public static string Releases => $"{Repository}/releases";
    public static string LatestRelease => $"{Releases}/latest";
    public static string LatestReleaseData => $"https://api.github.com/repos{new Uri(Repository).AbsolutePath}/releases/latest";

    public static string DocumentAt(string path) => $"{Repository}/blob/main/{path}";

    private static string ReadMetadata(string key) => Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == key).Value ?? "";
}
