using UnityEngine;
using Resonance.Foundation;
using Resonance.Multiplayer;
namespace Resonance.Core
{
    public class PrefabPatch : MonoBehaviour
    {
        public PlayerNetworkHandler Team1Player, Team2Player;

        private void Awake()
        {
            GameController.Instance.OverridePlayerPrefab = this;
        }

        public GameObject GetPlayerForTeam(Team team)
        {
            var player = Team1Player.gameObject;
            if (team == Team.Team2)
            {
                player = Team2Player.gameObject;
                if (player == null) player = ProjectConfigRoot.Instance.Team2PlayerPrefab;
            }
            else
            {
                if (player == null) player = ProjectConfigRoot.Instance.Team1PlayerPrefab;
            }

            return player;
        }
    }
}
