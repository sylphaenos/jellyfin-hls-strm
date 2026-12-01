using System.Text.RegularExpressions;
using Jellyfin.Plugin.HlsStrm.Configuration;

namespace Jellyfin.Plugin.HlsStrm;

public static class HlsStrmMatcher
{
    public const string SourceContainer = "m3u8";
    public const string ClientContainer = "hls";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(100);

    // Last compiled pattern. Replaced as one object so threads never see a mix.
    private static CachedPattern? _cachedPattern;

    /// <summary>
    /// True for an http(s) URL that points to an HLS playlist:
    /// ".m3u8" in the path, or a path that matches the
    /// "URL pattern" plugin setting.
    /// </summary>
    public static bool IsRemoteHlsUrl(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp
                && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        if (uri.AbsolutePath.Contains(
            ".m3u8", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return MatchesUrlPattern(uri.AbsolutePath);
    }

    private static bool MatchesUrlPattern(string absolutePath)
    {
        var pattern = Plugin.Instance?.Configuration.UrlPattern
            ?? PluginConfiguration.DefaultUrlPattern;

        if (string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        var regex = GetRegex(pattern);
        if (regex is null)
        {
            return false;
        }

        try
        {
            return regex.IsMatch(absolutePath);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    /// <summary>
    /// Returns the compiled pattern, or null if the pattern is not valid.
    /// </summary>
    private static Regex? GetRegex(string pattern)
    {
        var cached = _cachedPattern;
        if (cached is not null && cached.Pattern == pattern)
        {
            return cached.Regex;
        }

        Regex? regex;
        try
        {
            regex = new Regex(
                pattern,
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                RegexTimeout);
        }
        catch (ArgumentException)
        {
            regex = null;
        }

        _cachedPattern = new CachedPattern(pattern, regex);
        return regex;
    }

    /// <summary>
    /// Returns the first remote HLS URL in a .strm file, or null.
    /// Returns null (does not throw) when the file can't be read.
    /// </summary>
    public static string? ReadHlsUrl(string? strmPath)
    {
        if (string.IsNullOrWhiteSpace(strmPath)
            || !strmPath.EndsWith(
                ".strm", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            if (!File.Exists(strmPath))
            {
                return null;
            }

            return File.ReadLines(strmPath)
                .Select(line => line.Trim())
                .FirstOrDefault(IsRemoteHlsUrl);
        }
        catch (Exception ex) when (
            ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Recognizes either a remote HLS URL or a local STRM
    /// file containing a remote HLS URL.
    /// </summary>
    public static bool IsHlsSource(string? path)
    {
        return IsRemoteHlsUrl(path)
            || ReadHlsUrl(path) is not null;
    }

    private sealed record CachedPattern(string Pattern, Regex? Regex);
}
