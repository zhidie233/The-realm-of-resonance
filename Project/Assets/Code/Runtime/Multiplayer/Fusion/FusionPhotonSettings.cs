using System;
using Fusion.Photon.Realtime;
using Photon.Client;

namespace Resonance.Multiplayer.Fusion
{
    internal static class FusionPhotonSettings
    {
        internal static FusionAppSettings Create(string region)
        {
            var settings = PhotonAppSettings.Global.AppSettings.GetCopy();
            if (!string.IsNullOrWhiteSpace(region)) settings.FixedRegion = region;

            var proxy = Environment.GetEnvironmentVariable("RESONANCE_PHOTON_PROXY");
            if (!string.IsNullOrWhiteSpace(proxy))
            {
                settings.ProxyServer = proxy.Trim();
                settings.Protocol = ConnectionProtocol.WebSocketSecure;
            }
            return settings;
        }
    }
}
