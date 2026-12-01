namespace Jellyfin.Plugin.HlsStrm;

/// <summary>
/// Tracks whether the current asynchronous operation is explicitly
/// requesting media probing for playback.
/// </summary>
internal static class HlsRemoteProbeContext
{
    private static readonly AsyncLocal<int> PlaybackProbeDepth = new();

    public static bool IsPlaybackProbe => PlaybackProbeDepth.Value > 0;

    public static IDisposable AllowPlaybackProbe()
    {
        PlaybackProbeDepth.Value++;
        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            PlaybackProbeDepth.Value--;
        }
    }
}
