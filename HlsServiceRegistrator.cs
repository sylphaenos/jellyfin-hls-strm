using System.Reflection;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HlsStrm;

public sealed class HlsServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(
        IServiceCollection serviceCollection,
        IServerApplicationHost applicationHost)
    {
        Decorate<IMediaEncoder>(serviceCollection, (inner, _) =>
        {
            var proxy = DispatchProxy.Create<IMediaEncoder, HlsMediaEncoderProxy>();
            ((HlsMediaEncoderProxy)(object)proxy).Initialize(inner);
            return proxy;
        });

        serviceCollection.AddHttpContextAccessor();

        Decorate<IMediaSourceManager>(serviceCollection, (inner, provider) =>
        {
            var proxy = DispatchProxy.Create<
                IMediaSourceManager,
                HlsMediaSourceManagerProxy>();

            ((HlsMediaSourceManagerProxy)(object)proxy).Initialize(
                inner,
                provider.GetRequiredService<
                    ILogger<HlsMediaSourceManagerProxy>>(),
                provider.GetRequiredService<IHttpContextAccessor>());

            return proxy;
        });
    }

    /// <summary>
    /// Replaces Jellyfin's registration of TService with a wrapper around it.
    /// </summary>
    private static void Decorate<TService>(
        IServiceCollection services,
        Func<TService, IServiceProvider, TService> wrap)
        where TService : class
    {
        var original = services.LastOrDefault(d => d.ServiceType == typeof(TService))
            ?? throw new InvalidOperationException(
                $"Could not find Jellyfin's {typeof(TService).Name} implementation.");

        services.Remove(original);

        services.Add(new ServiceDescriptor(
            typeof(TService),
            provider => wrap(CreateOriginal<TService>(original, provider), provider),
            original.Lifetime));
    }

    private static TService CreateOriginal<TService>(
        ServiceDescriptor descriptor,
        IServiceProvider provider)
        where TService : class
    {
        if (descriptor.ImplementationInstance is TService instance)
        {
            return instance;
        }

        if (descriptor.ImplementationFactory is not null)
        {
            return (TService)descriptor.ImplementationFactory(provider);
        }

        if (descriptor.ImplementationType is not null)
        {
            return (TService)ActivatorUtilities.CreateInstance(provider, descriptor.ImplementationType);
        }

        throw new InvalidOperationException($"Unable to decorate {typeof(TService).Name}.");
    }
}
