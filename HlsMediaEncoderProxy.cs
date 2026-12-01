using System.Reflection;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.MediaInfo;

namespace Jellyfin.Plugin.HlsStrm;

public class HlsMediaEncoderProxy : DispatchProxy
{
    private IMediaEncoder _inner = null!;

    public void Initialize(IMediaEncoder inner)
    {
        _inner = inner;
    }

    protected override object? Invoke(
        MethodInfo? targetMethod,
        object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);

        if (targetMethod.Name == nameof(IMediaEncoder.GetMediaInfo)
            && args is [MediaInfoRequest request, CancellationToken _]
            && request.MediaSource is { } source
            && !IsLiveSource(source)
            && HlsStrmMatcher.IsHlsSource(source.Path))
        {
            // Chapter extraction is unnecessary for remote HLS.
            request.ExtractChapters = false;

            // Never contact remote HLS during scans or metadata refreshes.
            // Jellyfin's video prober accepts a null result (no media info).
            if (!HlsRemoteProbeContext.IsPlaybackProbe)
            {
                return Task.FromResult<MediaInfo>(null!);
            }
        }

        return targetMethod.Invoke(
            _inner,
            BindingFlags.DoNotWrapExceptions,
            null,
            args,
            null);
    }

    /// <summary>
    /// Live TV / IPTV sources (M3U tuners often use .m3u8 URLs). Jellyfin's live TV
    /// code does not accept a null probe result, so these always go to Jellyfin.
    /// </summary>
    private static bool IsLiveSource(MediaSourceInfo source)
        => source.IsInfiniteStream
            || source.RequiresOpening
            || !string.IsNullOrEmpty(source.LiveStreamId);
}
