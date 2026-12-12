using UnityEngine;
using Cysharp.Threading.Tasks;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Photon.Pun;
using System.Collections.Generic;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Match;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Multiplayer
{
    public class RoomSettings : NetworkActorBehaviour
    {
        [GameToggle] public bool canSuicide = true;

        public GameMode CurrentGameMode => CurrentRoomInfo.gameMode;
        public int GameGoal => CurrentRoomInfo.goal;
        public bool AutoAssignTeams => CurrentRoomInfo.autoAssignTeams;
        public GameRoomInfo CurrentRoomInfo { get; set; }
        public bool RoomInfoFetched { get; set; } = false;

        private Dictionary<string, object> matchPersistData = new Dictionary<string, object>();

        protected virtual void Awake()
        {
            if ((!PhotonNetwork.IsConnected || !PhotonNetwork.InRoom) && !ProjectConfigRoot.Instance.directConnectMode)
                return;

            ResetRoom();
            GetRoomInfo();
        }

        private void Start() => ApplySettingsAsync().Forget();

        private async UniTask ApplySettingsAsync()
        {
            await ProjectConfigRoot.LoadAsync(destroyCancellationToken);
            if (RuntimeServices.Settings != null) RuntimeServices.Settings.ApplySettings(RuntimeSettingsProfile.ResolutionApplication.NoApply, true);
        }
        public void ResetRoom()
        {
            Hashtable table = new Hashtable();
            if (NetworkWrapper.IsMasterClient)
            {
                table.Add(NetProtocol.Team1Score, 0);
                table.Add(NetProtocol.Team2Score, 0);
                table.Add(NetProtocol.ResonanceValueKey, 0f);
                NetworkWrapper.CurrentRoom.SetCustomProperties(table);
            }
            table.Clear();
            if (!RuntimeServices.GameData.UsingReadyRoom() || PhotonNetwork.OfflineMode)
            {
                table.Add(NetProtocol.TeamKey, Team.None.ToString());
            }
            table.Add(NetProtocol.KillsKey, 0);
            table.Add(NetProtocol.DeathsKey, 0);
            table.Add(NetProtocol.ScoreKey, 0);
            table.Add(NetProtocol.UserRole, ProjectConfigRoot.Instance.RolePrefix);
            table.Add(NetProtocol.PlayerTotalScore, RuntimeServices.LocalPlayer.Stats.GetAllTimeScore());

            LocalPlayer.SetCustomProperties(table);

            matchPersistData = new Dictionary<string, object>();

            EventBus.Publish(new RoomPropertiesResetEvent());
        }
        void GetRoomInfo()
        {
            CurrentRoomInfo = NetPropertyStore.ReadCurrentRoom();
            CheckAutoSpawn();
            RoomInfoFetched = true;
        }
        public void CheckAutoSpawn()
        {
            if (CurrentRoomInfo.autoAssignTeams && !RuntimeServices.GameData.UsingReadyRoom())
            {
                UIReferences.Instance.AutoTeam(true);
                UIReferences.Instance.ShowMenu(false);
                Invoke(nameof(SelectTeamAutomatically), 3);
            }
            else if (RuntimeServices.GameData.UsingReadyRoom() && LocalPlayer.GetPlayerTeam() == Team.None)
            {
                if (PhotonNetwork.OfflineMode && !CurrentRoomInfo.autoAssignTeams)
                {
                    UIReferences.Instance.SetUpUI();
                    UIReferences.Instance.SetUpJoinButtons(true);
                    return;
                }

                if (!ObserverMode.EnterAsSpectator && LobbyCamera.Instance.GetCameraMode() != LobbyCamera.CameraMode.Spectator)
                {
                    UIReferences.Instance.AutoTeam(true);
                    UIReferences.Instance.ShowMenu(false);
                    Invoke(nameof(SelectTeamAutomatically), 3);
                }
                else
                {
                }
            }
        }
        void SelectTeamAutomatically()
        {
            string joinText = isOneTeamMode ? GameTexts.JoinedInMatch : GameTexts.JoinIn;
            int teamDelta = PhotonNetwork.PlayerList.GetPlayersInTeam(Team.Team1).Length;
            int teamTwoCount = PhotonNetwork.PlayerList.GetPlayersInTeam(Team.Team2).Length;
            Team team = Team.All;

            if (!isOneTeamMode)
            {
                if (teamDelta > teamTwoCount)
                {
                    team = Team.Team2;
                }
                else if (teamDelta < teamTwoCount)
                {
                    team = Team.Team1;
                }
                else if (teamDelta == teamTwoCount)
                {
                    team = Team.Team1;
                }

                string jt = string.Format("{0} {1}", joinText, team.GetTeamName());
                KillReportEntry.Instance.SendTeamHighlightMessage(PhotonNetwork.NickName, jt, team);
            }
            else
            {
                KillReportEntry.Instance.SendMessageEvent(string.Format("{0} {1}", PhotonNetwork.NickName, joinText));
            }
            LobbyMenu.Instance.OnAutoTeam();
            UIReferences.Instance.AutoTeam(false);

            if (GetGameMode.GetGameModeInfo().spawnOnRoundBegin == GameModeSettings.OnRoundBegin.WaitUntilRoundFinish && GameController.Instance.GameMatchState == MatchState.Playing)
            {
                if (LobbyMenu.Instance.onWaitUntilRoundFinish != null) { LobbyMenu.Instance.onWaitUntilRoundFinish.Invoke(team); }
                GameController.Instance.SetLocalPlayerToTeam(team);
                return;
            }
            GameController.Instance.SpawnPlayer(team);
        }

        public static void AddMatchPersistData(string key, object value)
        {
            if (Instance == null) return;

            if (!Instance.matchPersistData.ContainsKey(key))
            {
                Instance.matchPersistData.Add(key, value);
                return;
            }

            Instance.matchPersistData[key] = value;
        }

        public static float IncreaseMatchPersistData(string key, float value)
        {
            if (Instance == null) return 0;

            if (!Instance.matchPersistData.ContainsKey(key))
            {
                Instance.matchPersistData.Add(key, value);
                return value;
            }

            float current = (float)Instance.matchPersistData[key];
            current += value;
            Instance.matchPersistData[key] = current;
            return current;
        }

        public static bool TryGetMatchPersistData(string key, out object value)
        {
            value = null;
            if (Instance == null || !Instance.matchPersistData.ContainsKey(key)) return false;

            value = Instance.matchPersistData[key];
            return true;
        }

        private static RoomSettings _instance;
        public static RoomSettings Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<RoomSettings>(); }
                return _instance;
            }
        }
    }
}
