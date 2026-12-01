using System.Globalization;
using Jellyfin.Plugin.HlsStrm.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.HlsStrm;

public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(
        IApplicationPaths applicationPaths,
        IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    /// <summary>
    /// Gets the running plugin, or null before Jellyfin loads it.
    /// </summary>
    public static Plugin? Instance { get; private set; }

    public override string Name => "HLS Strm";

    public override Guid Id =>
        Guid.Parse("bf1220b6-a788-415f-b89c-2087e2a89e70");

    public override string Description =>
        "Plays remote HLS .strm files without FFmpeg probing.";

    public IEnumerable<PluginPageInfo> GetPages()
    {
        return
        [
            new PluginPageInfo
            {
                Name = Name,
                EmbeddedResourcePath = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}.Configuration.configPage.html",
                    GetType().Namespace)
            }
        ];
    }
}
