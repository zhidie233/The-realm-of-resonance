using Cysharp.Threading.Tasks;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Bots;
using Resonance.Match;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Multiplayer
{
    public partial class GameController
    {
        public bool SpawnPlayer(Team playerTeam)
        {
            if (IsLocalWaitingForSpawn) return false;
            if (LocalPlayer != null)
            {
                PhotonNetwork.Destroy(LocalPlayer);
            }
            if (GameFinish)
            {
                LobbyCamera.Instance?.SetActive(false);
                return false;
            }
            var PlayerTeam = new Hashtable
            {
                { NetProtocol.TeamKey, playerTeam.ToString() }
            };
            NetworkWrapper.LocalPlayer.SetCustomProperties(PlayerTeam);
            RuntimeServices.LocalPlayer.Team = playerTeam;
            SpawnPlayerModel(playerTeam);
            return true;
        }
        public void SpawnPlayerModel(Team playerTeam)
        {
            Vector3 pos;
            Quaternion rot;
            SpawnPointManager.Instance.GetPlayerSpawnPosition(playerTeam, out pos, out rot);
            GameObject playerPrefab = ProjectConfigRoot.Instance.Team1PlayerPrefab;
            if (OverridePlayerPrefab == null)
            {
                if (playerTeam == Team.Team2) playerPrefab = ProjectConfigRoot.Instance.Team2PlayerPrefab;

            }
            else
            {
                playerPrefab = OverridePlayerPrefab.GetPlayerForTeam(playerTeam);
            }
            if (!InstancePlayer(playerPrefab, pos, rot, playerTeam))
            {
                return;
            }
            OnPostSpawn();
        }
        public bool InstancePlayer(GameObject prefab, Vector3 position, Quaternion rotation, Team team)
        {
            if (!NetworkWrapper.InRoom) return false;
            if (VerifySpawnFilter(prefab, position, rotation, team, out bool filterResult))
            {
                if (filterResult)
                {
                    InstancePlayer(prefab, position, rotation, team);
                }
                else return false;
            }
            var commonData = new object[] { team, (int)PlayerClassSelection.Read() };
            LastInstancedPlayerPrefabName = prefab.name;
            LocalPlayer = PhotonNetwork.Instantiate(prefab.name, position, rotation, 0, commonData);
            LocalPlayerReferences = LocalPlayer.GetComponent<PlayerRig>();
            LocalActor.Actor = LocalPlayer.transform;
            LocalActor.BindPunView(LocalPlayer.GetComponent<PhotonView>());
            LocalActor.Team = team;
            LocalActor.AimPosition = LocalPlayer.GetComponent<PlayerConfig>().AimPositionReference.transform;
            if (!Joined)
            {
            }
            EventBus.Publish(new LocalPlayerSpawnedEvent());
            return true;
        }
        public static bool VerifySpawnFilter(GameObject prefab, Vector3 position, Quaternion rotation, Team team, out bool filterResult)
        {
            filterResult = false;
            if (Instance.spawnFilters == null || Instance.spawnFilters.Count == 0) return false;
            var filter = Instance.spawnFilters.Dequeue();
            filterResult = filter.Invoke(prefab, position, rotation, team);
            return true;
        }
        public static void AddSpawnFilter(Func<GameObject, Vector3, Quaternion, Team, bool> filter)
        {
            if (Instance == null) return;
            if (Instance.spawnFilters == null) Instance.spawnFilters = new Queue<Func<GameObject, Vector3, Quaternion, Team, bool>>();
            Instance.spawnFilters.Enqueue(filter);
        }
        public void SetLocalPlayerToTeam(Team team)
        {
            Hashtable PlayerTeam = new Hashtable
            {
                { NetProtocol.TeamKey, team.ToString() }
            };
            NetworkWrapper.LocalPlayer.SetCustomProperties(PlayerTeam, null);
            RuntimeServices.LocalPlayer.Team = team;
            Joined = true;
        }
        public void SpawnPlayerIfAlreadyInstanced()
        {
            if (LocalPlayer == null)
                return;
            Team t = NetworkWrapper.LocalPlayer.GetPlayerTeam();
            SpawnPlayer(t);
        }
        public void RespawnLocalPlayerAfter(float respawnTime = -1, bool doFadeIn = true)
        {
            if (respawnTime < 0) respawnTime = ProjectConfigRoot.Instance.respawnDelay;
            RespawnAfterDelay(respawnTime, doFadeIn).Forget();
        }

        private async UniTask RespawnAfterDelay(float respawnTime, bool doFadeIn)
        {
            var cancellationToken = destroyCancellationToken;
            float fadeDuration = Mathf.Min(0.4f, respawnTime / 3);
            float wait = Mathf.Max(0.5f, respawnTime - fadeDuration - 0.5f);
            await UniTask.Delay(Mathf.RoundToInt(wait * 1000), cancellationToken: cancellationToken);
            PlayerTagDrawer.BlockDraw = true;
            try
            {
                if (!GameFinish && doFadeIn)
                    UIReferences.Instance.blackScreen.FadeIn(fadeDuration);

                await UniTask.Delay(Mathf.RoundToInt(fadeDuration * 1000), cancellationToken: cancellationToken);
                if (SpawnPlayer(NetworkWrapper.LocalPlayer.GetPlayerTeam()))
                    DeathCam.Instance.SetActive(false);
                UIReferences.Instance.blackScreen.FadeOut(fadeDuration);
            }
            finally
            {
                PlayerTagDrawer.BlockDraw = false;
            }
        }
        public static void OnPostSpawn(bool skipFade = false)
        {
            if (Instance == null) return;
            Instance.AfterSpawnSetup(skipFade);
            if (!Instance.FirstSpawnDone && MatchInformationDisplay.Instance != null) { MatchInformationDisplay.Instance.DisplayInfo(); }
            Instance.FirstSpawnDone = true;
            ReticlePainter.Instance.Show(true);
        }
        public void DestroyPlayer(bool ActiveCamera)
        {
            if (LocalPlayer != null)
            {
                PhotonNetwork.Destroy(LocalPlayer);
            }
            LobbyCamera.Instance?.SetActive(ActiveCamera);
        }
        public void OnGameTimeFinish(bool gameOver)
        {
            GameFinish = true;
            if (GameModeLogic != null) { GameModeLogic.OnFinishTime(gameOver); }
            SetGameState(MatchState.Finishing);
        }
        public void SpawnPlayerWithCurrentTeam()
        {
            if (SpawnPlayer(NetworkWrapper.LocalPlayer.GetPlayerTeam()))
                LobbyMenu.Instance.OnAutoTeam();
        }
        public void AfterSpawnSetup(bool skipFade = false)
        {
            LobbyCamera.Instance?.SetActive(false);
            if (!skipFade) UIReferences.Instance.FinalFade(false, false, 0).Forget();
            CommonUtil.LockCursor(true);
            if (!Joined) { StartPlayTime = Time.time; }
            Joined = true;
        }
    }
}
