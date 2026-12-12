using Resonance.Foundation;
using UnityEngine;

namespace Resonance.Core
{
    public static class TeamPresentation
    {
        public static string GetTeamName(this Team t)
        {
            switch (t)
            {
                case Team.Team1:
                    return ProjectConfigRoot.Instance.Team1Name;
                case Team.Team2:
                    return ProjectConfigRoot.Instance.Team2Name;
                default:
                    return "Solo";
            }
        }
        public static Color GetTeamColor(this Team t, float alpha = 0)
        {
            Color c = Color.white;
            switch (t)
            {
                case Team.Team1:
                   c = ProjectConfigRoot.Instance.Team1Color;
                    break;
                case Team.Team2:
                   c = ProjectConfigRoot.Instance.Team2Color;
                    break;
                case Team.All:
                    c = Color.white;
                    break;
            }
            if(alpha > 0) { c.a = alpha; }

            return c;
        }
    }
}
