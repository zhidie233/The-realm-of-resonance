using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections.Generic;
using Photon.Realtime;
using System;
using UnityEngine.UI;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Linq;
using Resonance.Foundation;
using Resonance.Multiplayer;
namespace Resonance.Core
{

    public static partial class ExtensionMethods
    {
        public static Team GetPlayerTeam(this Player p)
        {
            if (p == null) return Team.None;
            object teamId;
            string t = (string)p.CustomProperties[NetProtocol.TeamKey];
            if (p.CustomProperties.TryGetValue(NetProtocol.TeamKey, out teamId))
            {
                switch ((string)teamId)
                {
                    case "Team2":
                        return Team.Team2;
                    case "Team1":
                        return Team.Team1;
                    case "All":
                        return Team.All;
                    case "None":
                        return Team.None;

                }
            }
            return Team.None;
        }
        public static void SetPlayerTeam(this Player player, Team team)
        {
            Hashtable PlayerTeam = new Hashtable();
            PlayerTeam.Add(NetProtocol.TeamKey, team.ToString());
            player.SetCustomProperties(PlayerTeam);
        }
        public static GameModeSettings GetModeInfo(this GameMode mode)
        {
            for (int i = 0; i < ProjectConfigRoot.Instance.gameModeTable.Count; i++)
            {
                if(ProjectConfigRoot.Instance.gameModeTable[i].gameMode == mode) { return ProjectConfigRoot.Instance.gameModeTable[i]; }
            }
            return null;
        }
        public static string NickNameAndRole(this Player p)
        {
            object role = "";
            if (p.CustomProperties.TryGetValue(NetProtocol.UserRole, out role))
            {
                return string.Format("<b>{1}</b> {0}", p.NickName, (string)role);
            }
            return p.NickName;
        }
        public static string GetName(this GameMode mode)
        {
            GameModeSettings info = mode.GetModeInfo();
            if(info != null) { return info.ModeName; }
            else { return string.Format("Not define: " + mode.ToString()); }
        }
        public static GameModeSettings GetGameModeInfo(this GameMode mode)
        {
            return ProjectConfigRoot.Instance.gameModeTable.Find(x => x.gameMode == mode);
        }
        public static bool isTeamMate(this Player p)
        {
            bool b = false;
            if(p.GetPlayerTeam() == NetworkWrapper.LocalPlayer.GetPlayerTeam()) { b = true; }
            return b;
        }
        public static Player[] GetPlayersInTeam(this Player[] player, Team team)
        {
            List<Player> list = new List<Player>();
            for(int i = 0; i < NetworkWrapper.PlayerList.Length; i++)
            {
                if(NetworkWrapper.PlayerList[i].GetPlayerTeam() == team) { list.Add(NetworkWrapper.PlayerList[i]); }
            }
            return list.ToArray();
        }

        public static Player GetPlayerWithHighestScore(Player[] playerList)
        {
            if (playerList == null) return null;
            if (playerList.Length <= 1) return playerList[0];

            int high = 0, index = 0;
            for (int i = 0; i < playerList.Length; i++)
            {
                int h = playerList[i].GetPlayerScore();
                if(h > high)
                {
                    high = h;
                    index = i;
                }
            }

            return playerList[index];
        }
        public static Team OppositeTeam(this Team team)
        {
            if (team == Team.Team1) { return Team.Team2; }
            else if (team == Team.Team2) { return Team.Team1; }
            else
            {
                return Team.All;
            }
        }
        public static void InvokeAfter(this MonoBehaviour mono, float time, Action callback)
        {
            WaitToExecute(time, callback, mono.destroyCancellationToken).Forget();
        }

        private static async UniTask WaitToExecute(float time, Action callback, CancellationToken cancellationToken)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, time)), cancellationToken: cancellationToken);
            if (callback != null) callback.Invoke();
        }
        public static Vector2 SizeToParent(this RawImage image, float padding = 0)
        {
            float w = 0, h = 0;
            var parent = image.transform.parent.GetComponent<RectTransform>();
            var imageTransform = image.GetComponent<RectTransform>();
            if (image.texture != null)
            {
                if (!parent) { return imageTransform.sizeDelta; }
                padding = 1 - padding;
                float ratio = image.texture.width / (float)image.texture.height;
                var bounds = new Rect(0, 0, parent.rect.width, parent.rect.height);
                if (Mathf.RoundToInt(imageTransform.eulerAngles.z) % 180 == 90)
                {
                    bounds.size = new Vector2(bounds.height, bounds.width);
                }
                h = bounds.height * padding;
                w = h * ratio;
                if (w > bounds.width * padding)
                {
                    w = bounds.width * padding;
                    h = w / ratio;
                }
            }
            imageTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
            imageTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
            return imageTransform.sizeDelta;
        }
        public static void RandomizeAudioOutput(this AudioSource source)
        {
            source.pitch = UnityEngine.Random.Range(0.92f, 1.1f);
            source.spread = UnityEngine.Random.Range(0.98f, 1.25f);
        }
        public static bool isLocalPlayerCollider(this Collider collider)
        {
            return collider.CompareTag(RuntimeServices.LOCAL_PLAYER_TAG);
        }
        public static bool IsEnumFlagPresent<T>(this T value, T lookingForFlag) where T : Enum
        {
            int intValue = (int)(object)value;
            int intLookingForFlag = (int)(object)lookingForFlag;
            return ((intValue & intLookingForFlag) == intLookingForFlag);
        }
        public static GamePlayer[] ToGamePlayerList(this Player[] list)
        {
            var gameList = new GamePlayer[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                gameList[i] = GameController.Instance.GetGamePlayer(list[i].NickName);
            }
            return gameList;
        }
    }
}
