using UnityEngine;
using Resonance.Foundation;
namespace Resonance.Core
{

    public class KillReport
    {
        public string Killer;
        public string Killed;
        public string Message;
        public bool HeadShot;
        public int WeaponID;
        public Team KillerTeam;
        public Color KillerColor;
        public Color KilledColor;
        public float TimeToShow;
        public KillReportMessageType messageType;
    }

    public enum KillReportMessageType
    {
        WeaponKillEvent = 0,
        TeamHighlightMessage = 1,
        Message = 2,
    }
}
