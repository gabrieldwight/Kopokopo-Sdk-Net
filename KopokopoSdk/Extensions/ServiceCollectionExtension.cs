using KopokopoSdk.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Net;
using System.Net.Http;
using System.Threading;

namespace KopokopoSdk.Extensions
{
    public static class ServiceCollectionExtension
    {
        /// <summary>
        /// Creating a kopokopo service collection to be used in projects that support dependency injection.
        /// </summary>
        /// <param name="services"></param>
        public static void AddKopokopoService(this IServiceCollection services, Enums.Environment environment)
        {
            services.AddHttpClient<IKopokopoClient, KopokopoClient>(options =>
            {
                switch (environment)
                {
                    case Enums.Environment.Sandbox:
                        options.BaseAddress = KopokopoRequestEndpoint.SandboxBaseAddress;
                        options.Timeout = TimeSpan.FromMinutes(10);
                        break;

                    case Enums.Environment.Live:
                        options.BaseAddress = KopokopoRequestEndpoint.LiveBaseAddress;
                        options.Timeout = TimeSpan.FromMinutes(10);
                        break;

                    default:
                        break;
                }
            }).ConfigurePrimaryHttpMessageHandler(messageHandler =>
            {
                var handler = new HttpClientHandler();

                if (handler.SupportsAutomaticDecompression)
                {
                    handler.AutomaticDecompression = DecompressionMethods.Deflate | DecompressionMethods.GZip;
                }

                return handler;
            });
        }

        /// <summary>
        /// Creating a kopokopo service collection with http handler to be used in projects that support dependency injection.
        /// </summary>
        /// Type parameter THandler to pass native implementations of HttpmessageHandler
        /// <param name="services"></param>
        public static void AddKopokopoService<THandler>(this IServiceCollection services, Enums.Environment environment) where THandler : HttpMessageHandler
        {
            services.AddHttpClient<IKopokopoClient, KopokopoClient>(options =>
            {
                switch (environment)
                {
                    case Enums.Environment.Sandbox:
                        options.BaseAddress = KopokopoRequestEndpoint.SandboxBaseAddress;
                        options.Timeout = TimeSpan.FromMinutes(10);
                        break;

                    case Enums.Environment.Live:
                        options.BaseAddress = KopokopoRequestEndpoint.LiveBaseAddress;
                        options.Timeout = TimeSpan.FromMinutes(10);
                        break;

                    default:
                        break;
                }
            })
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan)
                .ConfigurePrimaryHttpMessageHandler<THandler>();
        }
    }

}