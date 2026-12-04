using System.Diagnostics;
using System.Reflection;

namespace PortableChess.Services;

/// <summary>
/// Public URLs used by the app. The website address is baked in at build time
/// through the MSBuild property <c>SiteUrl</c> (see PortableChess.csproj), so it can
/// change with the domain without touching code:
/// <c>dotnet publish -p:SiteUrl=https://example.com</c>.
/// </summary>
public static class AppLinks
{
    public const string RepositoryUrl = "https://github.com/Basilelol/PortableChess";

    public static string? SiteUrl { get; } = ReadMetadata("SiteUrl");

    /// <summary>Review section of the website, or the GitHub page when no site is configured.</summary>
    public static string ReviewUrl => string.IsNullOrWhiteSpace(SiteUrl)
        ? RepositoryUrl
        : $"{SiteUrl.TrimEnd('/')}/recensioni?from=app#scrivi";

    public static bool TryOpen(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string? ReadMetadata(string key)
    {
        string? value = typeof(AppLinks).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == key)?.Value;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
