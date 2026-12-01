using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.HlsStrm.Configuration;

public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Default pattern for ytdlp2STRM direct links, e.g. /twitch/direct/ID.
    /// </summary>
    public const string DefaultUrlPattern = @"^/[^/]+/direct/[^/.]+/?$";

    public const int DefaultAssumedVideoBitrateMbps = 8;

    /// <summary>
    /// Gets or sets a regular expression, matched against the URL path, for
    /// HLS links that have no ".m3u8" in the path. Empty turns it off.
    /// </summary>
    public string UrlPattern { get; set; } = DefaultUrlPattern;

    /// <summary>
    /// Gets or sets the video bitrate (Mbps) to assume when the stream gives none.
    /// </summary>
    public int AssumedVideoBitrateMbps { get; set; } = DefaultAssumedVideoBitrateMbps;
}
