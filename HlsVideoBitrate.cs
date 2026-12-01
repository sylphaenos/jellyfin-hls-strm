using Jellyfin.Plugin.HlsStrm.Configuration;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.HlsStrm;

/// <summary>
/// ffprobe returns no video bitrate for HLS. Jellyfin refuses video stream copy when the request has a
/// bitrate limit and the video stream has no bitrate (EncodingHelper.CanStreamCopyVideo). Without this,
/// Jellyfin Web re-encodes the video instead of remuxing it. This sets an assumed value, only when the
/// probe left it empty. It has to be above 0 and below the client's limit.
/// </summary>
internal static class HlsVideoBitrate
{
    public static void ApplyAssumed(MediaSourceInfo source)
    {
        var video = source.MediaStreams?.FirstOrDefault(s => s.Type == MediaStreamType.Video);
        if (video is not null && !video.BitRate.HasValue)
        {
            video.BitRate = GetAssumedBitrate();
        }
    }

    /// <summary>
    /// Assumed video bitrate in bits per second (not measured), from the plugin settings.
    /// </summary>
    private static int GetAssumedBitrate()
    {
        var mbps = Plugin.Instance?.Configuration.AssumedVideoBitrateMbps
            ?? PluginConfiguration.DefaultAssumedVideoBitrateMbps;

        if (mbps is < 1 or > 1000)
        {
            mbps = PluginConfiguration.DefaultAssumedVideoBitrateMbps;
        }

        return mbps * 1_000_000;
    }
}
