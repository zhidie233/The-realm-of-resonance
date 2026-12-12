using System.Collections.Generic;
using System.Linq;
using Resonance.UI;
using UnityEngine;

namespace Resonance.Core
{
    internal static class DisplayResolutions
    {
        internal static Selection Current { get; private set; }

        internal sealed class ResolutionData
        {
            public int Index;
            public string Name;
            public Resolution resolution;
        }

        internal sealed class Selection
        {
            public ResolutionData[] resolutions;
            public int CurrentResolutionAbsoluteID = 0;
            public int CurrentResolutionRelativeID = 0;

            public Resolution GetRelativeResolution()
            {
                return resolutions[CurrentResolutionRelativeID].resolution;
            }

            public Resolution GetResolution()
            {
                return Screen.resolutions[CurrentResolutionAbsoluteID];
            }

            public string[] GetResolutionNames()
            {
                return resolutions.Select(x => x.Name).ToArray();
            }
        }

        internal static void Refresh(RuntimeSettingsProfile profile)
        {
            var resolutions = Screen.resolutions;
            var list = new List<ResolutionData>();
            var currentRes = Screen.currentResolution;

            if (profile.HasSettingDefinedFor("Resolution"))
            {
                int crid = (int)profile.GetSettingOf("Resolution");
                if (crid != -1 && crid <= resolutions.Length - 1)
                {
                    currentRes = resolutions[crid];
                }
            }

            Current = new Selection();

            for (int i = resolutions.Length - 1; i > 0; i--)
            {
                var cr = resolutions[i];
                if (!list.Exists(x => x.resolution.width == cr.width && x.resolution.height == cr.height))
                {
                    list.Add(new ResolutionData()
                    {
                        Index = i,
                        resolution = cr,
                        Name = $"{cr.width} X {cr.height}"
                    });
                    if (currentRes.width == cr.width && currentRes.height == cr.height)
                    {
                        Current.CurrentResolutionAbsoluteID = i;
                        Current.CurrentResolutionRelativeID = list.Count - 1;
                    }
                }
            }
            Current.resolutions = list.ToArray();
        }
    }
}
