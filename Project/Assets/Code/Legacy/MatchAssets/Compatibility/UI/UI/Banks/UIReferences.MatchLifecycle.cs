using System.Collections;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.World;
namespace Resonance.UI
{
    public partial class UIReferences
    {
        public void LeftRoom(bool quit)
        {
            if (!quit)
            {
                CommonUtil.LockCursor(false);
                leaveRoomConfirmation.AskConfirmation(GameTexts.LeaveMatchWarning, () => { LeftRoom(true); }, () => {  });
            }
            else
            {
                LobbyMenu.Instance.LeaveRoom();
            }
        }

        public void Suicide()
        {
            if (!RuntimeServices.LocalPlayer.Suicide())
            {
                EventBus.Publish(new GamePausedEvent(false));
            }
            CommonUtil.LockCursor(true);
            ShowMenu(false);
        }

        public void JoinTeam(int id)
        {
            LobbyMenu.Instance.JoinTeam(id);
            PauseMenu.Instance.CloseMenu();
            inTeam = true;
            AutoTeamUI.SetActive(false);
            ObserverMode.Instance.SetActiveUI(false);
            SpectatorButton.SetActive(false);

            if (GameController.Joined) { ChangeTeamTimes++; }
            if (ProjectConfigRoot.Instance.allowTeamSwitch && !isOneTeamMode && ChangeTeamTimes <= ProjectConfigRoot.Instance.teamSwitchLimit && MatchTimeManager.HaveTimeStarted())
            {
                SetActiveChangeTeamButton(true);
            }
        }
        public void ActiveChangeTeam()
        {
            playerScoreboards.SetActive(false, true);
            SetActiveChangeTeamButton(false);
        }

        public void SetActiveChangeTeamButton(bool active)
        {
            if (ChangeTeamButton == null) return;

            ChangeTeamButton.SetActive(active);
        }

        public void ShowScoreboard(bool active)
        {
            playerScoreboards.SetActive(active);
        }

        public void OnSpawnCount(int count)
        {
            SpawnProtectionText.text = string.Format("出生保护倒计时: <b>{0}</b>", count);
            SpawnProtectionText.gameObject.SetActive(count > 0);
        }

        void OnPlayerSpawn()
        {
        }
        void OnPicUpMedKit(int Amount) => new GameLocalNotification(string.Format("+{0} 血量", Amount));

        public void SetReadyPlayersText(string text = "", bool show = false)
        {
            ReadyPlayersText.text = text;
            ReadyPlayersText.transform.parent.gameObject.SetActive(show);
        }

        public void ResetRound()
        {
            RoundFinishScreen.Instance?.Hide();
            inTeam = false;
            blackScreen.FadeOut(1);
            SetUpUI();
            ShowMenu(true);
            if (!RoomSettings.Instance.AutoAssignTeams)
            {
                playerScoreboards.ResetJoinButtons();
                SetUpJoinButtons();
            }
        }

        public void SetActiveTimeUI(bool active)
        {
            PlayerUI.TimeUIRoot.SetActive(active);
        }

        public void SetActiveMaxKillsUI(bool active) => PlayerUI.MaxKillsUI.SetActive(active);

        public async UniTask FinalFade(bool fadein, bool goToLobby = true, float delay = 1)
        {
            if (!goToLobby)
            {
                if (GameController.Instance.GameFinish) { blackScreen.SetAlpha(0); return; }
            }

            if (fadein)
            {
                await UniTask.Delay(Mathf.Max(0, Mathf.RoundToInt(delay * 1000)), cancellationToken: destroyCancellationToken);
                await blackScreen.FadeInAsync(1, destroyCancellationToken);
                if (goToLobby)
                {
                    CommonUtil.LoadLevel(ProjectConfigRoot.Instance.MainMenuScene);
                }
            }
            else
            {
                await UniTask.Delay(Mathf.Max(0, Mathf.RoundToInt(delay * 1000)), cancellationToken: destroyCancellationToken);
                blackScreen.FadeOut(1);
            }
        }

        private bool CanSelectTeamToJoin()
        {
            return !inTeam && (!RoomSettings.Instance.AutoAssignTeams || !RuntimeServices.GameData.UsingReadyRoom());
        }
    }
}
