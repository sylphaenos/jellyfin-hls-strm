using System.Globalization;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.MediaInfo;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HlsStrm;

/// <summary>
/// Wraps IMediaSourceManager and changes three methods.
/// All other methods go to Jellyfin's own service.
/// </summary>
public class HlsMediaSourceManagerProxy : DispatchProxy
{
    private const string JellyfinClientClaim = "Jellyfin-Client";
    private const string JellyfinWebClientPrefix = "Jellyfin Web";

    private IMediaSourceManager _inner = null!;
    private ILogger<HlsMediaSourceManagerProxy> _logger = null!;
    private IHttpContextAccessor _httpContextAccessor = null!;
    private bool _warnedProbeParameter;

    public void Initialize(
        IMediaSourceManager inner,
        ILogger<HlsMediaSourceManagerProxy> logger,
        IHttpContextAccessor httpContextAccessor)
    {
        _inner = inner;
        _logger = logger;
        _httpContextAccessor = httpContextAccessor;
    }

    protected override object? Invoke(
        MethodInfo? targetMethod,
        object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);

        if (targetMethod.Name ==
                nameof(IMediaSourceManager.GetPlaybackMediaSources)
            && targetMethod.ReturnType ==
                typeof(Task<IReadOnlyList<MediaSourceInfo>>)
            && args is not null
            && args.OfType<BaseItem>().FirstOrDefault() is { } item
            && item.Path?.EndsWith(".strm", StringComparison.OrdinalIgnoreCase) == true)
        {
            // Jellyfin sets allowMediaProbe differently for PlaybackInfo
            // and FFmpeg streaming. Preserve that distinction.
            var allowMediaProbe =
                args[GetAllowMediaProbeIndex(targetMethod)] is true;

            var forStreaming = !allowMediaProbe;

            // Only Jellyfin Web receives the HLS client container
            // during PlaybackInfo. Other clients retain m3u8.
            var isJellyfinWeb =
                !forStreaming && IsJellyfinWebRequest();

            var task = GetPlaybackSourcesWithProbePermission(
                targetMethod,
                args,
                allowMediaProbe);

            return ConfigureSources(
                task,
                item,
                forStreaming,
                isJellyfinWeb);
        }

        if (targetMethod.Name ==
                nameof(IMediaSourceManager.SupportsDirectStream)
            && args?[0] is string directPath
            && HlsStrmMatcher.IsRemoteHlsUrl(directPath))
        {
            return true;
        }

        if (targetMethod.Name ==
                nameof(IMediaSourceManager.GetPathProtocol)
            && args?[0] is string protocolPath
            && HlsStrmMatcher.IsRemoteHlsUrl(protocolPath))
        {
            return MediaProtocol.Http;
        }

        return Call(targetMethod, args);
    }

    /// <summary>
    /// Finds the allowMediaProbe argument by name. If Jellyfin renames it,
    /// falls back to the first bool parameter (its current position).
    /// </summary>
    private int GetAllowMediaProbeIndex(MethodInfo method)
    {
        var parameters = method.GetParameters();

        var index = Array.FindIndex(
            parameters,
            p => p.Name == "allowMediaProbe");

        if (index >= 0)
        {
            return index;
        }

        index = Array.FindIndex(
            parameters,
            p => p.ParameterType == typeof(bool));

        if (index < 0)
        {
            throw new InvalidOperationException(
                "HLS STRM: GetPlaybackMediaSources has no bool parameter; Jellyfin API changed.");
        }

        if (!_warnedProbeParameter)
        {
            _warnedProbeParameter = true;
            _logger.LogWarning(
                "HLS STRM: allowMediaProbe parameter not found; using parameter {Name}",
                parameters[index].Name);
        }

        return index;
    }

    private bool IsJellyfinWebRequest()
    {
        var client = _httpContextAccessor.HttpContext?
            .User.FindFirst(JellyfinClientClaim)?.Value
            ?? string.Empty;

        return client.StartsWith(
            JellyfinWebClientPrefix,
            StringComparison.OrdinalIgnoreCase);
    }

    // DoNotWrapExceptions: callers see the original exception,
    // not TargetInvocationException.
    private object? Call(MethodInfo method, object?[]? args)
        => method.Invoke(
            _inner,
            BindingFlags.DoNotWrapExceptions,
            null,
            args,
            null);

    private async Task<IReadOnlyList<MediaSourceInfo>> ConfigureSources(
        Task<IReadOnlyList<MediaSourceInfo>> task,
        BaseItem item,
        bool forStreaming,
        bool isJellyfinWeb)
    {
        var sources = await task.ConfigureAwait(false);

        foreach (var source in sources)
        {
            // Each source can be a different version (a different .strm
            // file), so read the URL and NFO for each source on its own.
            var strmPath = GetStrmPath(item, source);
            if (HlsStrmMatcher.ReadHlsUrl(strmPath) is not { } hlsUrl)
            {
                continue;
            }

            var durationTicks = ReadDurationTicks(strmPath!);

            ConfigureHlsSource(
                source,
                hlsUrl,
                durationTicks,
                forStreaming,
                isJellyfinWeb);
            HlsVideoBitrate.ApplyAssumed(source);
        }

        return sources;
    }

    /// <summary>
    /// Returns the .strm path of the item version behind a media source.
    /// The source ID is the version item's ID.
    /// </summary>
    private static string? GetStrmPath(BaseItem item, MediaSourceInfo source)
    {
        if (!Guid.TryParse(source.Id, out var sourceId) || sourceId == item.Id)
        {
            return item.Path;
        }

        return BaseItem.LibraryManager?.GetItemById(sourceId)?.Path;
    }

    private static void ConfigureHlsSource(
        MediaSourceInfo source,
        string hlsUrl,
        long? durationTicks,
        bool forStreaming,
        bool isJellyfinWeb)
    {
        source.Path = hlsUrl;
        source.Protocol = MediaProtocol.Http;

        source.Container = (forStreaming || isJellyfinWeb)
            ? HlsStrmMatcher.ClientContainer
            : HlsStrmMatcher.SourceContainer;

        source.RequiresOpening = false;
        source.RequiresClosing = false;

        if (durationTicks.HasValue)
        {
            source.RunTimeTicks = durationTicks.Value;
        }
    }

    private long? ReadDurationTicks(string strmPath)
    {
        var nfoPath = Path.ChangeExtension(strmPath, ".nfo");

        if (!File.Exists(nfoPath))
        {
            _logger.LogDebug(
                "HLS STRM: NFO not found: {Path}",
                nfoPath);

            return null;
        }

        try
        {
            using var reader = XmlReader.Create(
                nfoPath,
                new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                });

            var document = XDocument.Load(reader);

            // <durationinseconds> is exact.
            // <runtime> is in minutes.
            long? ticks = null;

            if (ParsePositiveDouble(
                    FindValue(document, "durationinseconds"))
                is { } seconds)
            {
                ticks = checked(
                    (long)Math.Round(
                        seconds * TimeSpan.TicksPerSecond));
            }
            else if (ParsePositiveDouble(
                         FindValue(document, "runtime"))
                     is { } minutes)
            {
                ticks = checked(
                    (long)Math.Round(
                        minutes * TimeSpan.TicksPerMinute));
            }
            else
            {
                _logger.LogWarning(
                    "HLS STRM: No valid duration in NFO: {Path}",
                    nfoPath);
            }

            return ticks;
        }
        catch (Exception ex) when (
            ex is IOException
            or UnauthorizedAccessException
            or XmlException
            or OverflowException)
        {
            _logger.LogError(
                ex,
                "HLS STRM: Failed to read NFO: {Path}",
                nfoPath);

            return null;
        }
    }

    private static XElement? FindElement(
        XContainer? root,
        string name)
        => root?.Descendants().FirstOrDefault(x =>
            x.Name.LocalName.Equals(
                name,
                StringComparison.OrdinalIgnoreCase));

    private static string? FindValue(
        XContainer? root,
        string name)
        => FindElement(root, name)?.Value;

    private static double? ParsePositiveDouble(string? value)
        => double.TryParse(
            value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var d)
           && double.IsFinite(d)
           && d > 0
                ? d
                : null;

    private async Task<IReadOnlyList<MediaSourceInfo>>
        GetPlaybackSourcesWithProbePermission(
            MethodInfo method,
            object?[] args,
            bool allowMediaProbe)
    {
        if (!allowMediaProbe)
        {
            return await
                ((Task<IReadOnlyList<MediaSourceInfo>>)Call(
                    method,
                    args)!)
                .ConfigureAwait(false);
        }

        // Permit remote probing throughout Jellyfin's awaited
        // playback metadata refresh.
        using (HlsRemoteProbeContext.AllowPlaybackProbe())
        {
            return await
                ((Task<IReadOnlyList<MediaSourceInfo>>)Call(
                    method,
                    args)!)
                .ConfigureAwait(false);
        }
    }
}
