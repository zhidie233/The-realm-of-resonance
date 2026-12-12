using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
namespace Resonance.Core
{

    [CreateAssetMenu(fileName = "FactionRoster", menuName = "项目/Config/Faction Roster")]
    public class FactionRosterConfig : ScriptableObject
    {
        [Serializable]
        public class GameTeamInfo
        {
            public string UserName;
            public Role m_Role = Role.Moderator;
            public Color m_Color;
            public enum Role
            {
                Admin = 0,
                Moderator = 1,
            }
        }

        [Header("阵营")]
        public string Team1Name = "Team1";
        public Color Team1Color = Color.blue;
        public string Team2Name = "Team2";
        public Color Team2Color = Color.green;

        [Header("玩家预制体")]
        public AssetReferenceGameObject Team1PlayerPrefab;
        public AssetReferenceGameObject Team2PlayerPrefab;

        [Header("机器人预制体")]
        public AssetReferenceGameObject BotTeam1;
        public AssetReferenceGameObject BotTeam2;
        public AssetReferenceGameObject BotTeam3;

        [Header("后台账号")]
        public List<GameTeamInfo> GameTeam = new List<GameTeamInfo>();
    }
}
