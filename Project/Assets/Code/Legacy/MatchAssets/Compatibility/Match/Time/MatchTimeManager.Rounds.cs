using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using System;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Bots;
using Resonance.Multiplayer;
using Resonance.UI;
namespace Resonance.Match
{
    public partial class MatchTimeManager
    {
        public void SetFinishRoundHandler(Action<RoundFinishCause> finishRoundHandler)
        {
            finishRoundCallback = finishRoundHandler;
        }
        public void FinishRound(RoundFinishCause cause = RoundFinishCause.GameModeLogic)
        {
            if (TimeState == RoomTimeState.Countdown) return;
            if(finishRoundCallback != null && cause != RoundFinishCause.GameFinish)
            {
                finishRoundCallback?.Invoke(cause);
                return;
            }
            if (!NetworkWrapper.IsConnected || !isThisActive)
                return;
            EventBus.Publish(new RoundEndedEvent());
            if (!m_timeIsUp)
            {
                m_timeIsUp = true;
                GameController.Instance.OnGameTimeFinish(RoomSettings.Instance.CurrentRoomInfo.roundStyle == RoundStyle.OneMatch || cause == RoundFinishCause.GameFinish);
                UIReferences.Instance.ResumeScreen.CollectData();
                finalCountDown = ProjectConfigRoot.Instance.endMatchDelay;
                RoundFinishScreen.Instance?.SetCountdown(finalCountDown);
                InvokeRepeating(nameof(FinalCountdown), 1, 1);
                ReticlePainter.Instance.Show(false);
            }
        }
        void DisplayTime()
        {
            if (CurrentTime == 0 || !isThisActive) return;
            if (TimeText == null) return;
            TimeText.text = StringHelpers.GetTimeFormat(Mathf.FloorToInt(CurrentTime / SECOND), Mathf.FloorToInt(CurrentTime % SECOND));
        }
        void Refresh()
        {
            if (NetworkWrapper.CurrentRoom == null)
                return;
            if (NetworkWrapper.IsMasterClient)
            {
                m_serverTimeReference = (float)NetworkWrapper.Time;
                var startTimeProp = new Hashtable();
                startTimeProp.Add(StartTimeKey, m_serverTimeReference);
                NetworkWrapper.CurrentRoom.SetCustomProperties(startTimeProp);
            }
            else
            {
                if (NetworkWrapper.CurrentRoom.CustomProperties.ContainsKey(StartTimeKey))
                {
                    m_serverTimeReference = (float)NetworkWrapper.CurrentRoom.CustomProperties[StartTimeKey];
                }
            }
        }
        void FinalCountdown()
        {
            finalCountDown--;
            RoundFinishScreen.Instance?.SetCountdown(finalCountDown);
            if (finalCountDown <= 0)
            {
                FinishGame();
                CancelInvoke(nameof(FinalCountdown));
                finalCountDown = ProjectConfigRoot.Instance.endMatchDelay;
            }
        }
        public void FinishGame()
        {
            CommonUtil.LockCursor(false);
            var roundStyle = RoomSettings.Instance.CurrentRoomInfo.roundStyle;
            if (roundStyle == RoundStyle.OneMatch || roundStyle == RoundStyle.RoundsOneMatch)
            {
                UIReferences.Instance.ResumeScreen.Show();
            }
            else if (roundStyle == RoundStyle.Rounds)
            {
                StartNewRound(new NewRoundOptions()
                {
                    KeepData = false,
                    RespawnPlayer = false
                });
            }
        }
        public void StartNewRound(NewRoundOptions options)
        {
            if (ProjectConfigRoot.Instance.prematchCountdownEnabled)
            {
                CountDownHandler.Instance.StartCountDown();
            }
            else
            {
                GetTime(true);
                IsPaused = false;
            }
            if (!options.KeepData)
            {
                RoomSettings.Instance.ResetRoom();
                GameController.Instance.DestroyPlayer(true);
            }
            m_timeIsUp = false;
            GameController.Instance.GameFinish = false;
            GameController.Instance.IsLocalPlaying = false;
            CommonUtil.LockCursor(false);
            DeathCam.Instance.SetActive(false);
            finalCountDown = ProjectConfigRoot.Instance.endMatchDelay;
            NetworkWrapper.CurrentRoom.IsOpen = true;
            NetworkWrapper.CurrentRoom.IsVisible = true;
            AIManager.Instance?.RespawnAllBots(true);
            if (options.RespawnPlayer)
            {
                GameController.Instance.SpawnPlayer(NetworkWrapper.LocalPlayer.GetPlayerTeam());
            }
            if (!options.KeepData)
            {
                UIReferences.Instance.ResetRound();
                if (RoomSettings.Instance.AutoAssignTeams)
                    RoomSettings.Instance.CheckAutoSpawn();
            }
        }
        [PunRPC]
        void RpcStartTime(int wait)
        {
            if (RuntimeServices.LocalPlayer.Team == Team.None) return;
            SetTimeState(RoomTimeState.Started, NetworkWrapper.IsMasterClient);
            UIReferences.Instance.SetReadyPlayersText(GameTexts.StartingMatch, true);
            Invoke(nameof(StartTime), wait);
        }
        void StartTime()
        {
            if (ProjectConfigRoot.Instance.prematchCountdownEnabled)
            {
                CountDownHandler.Instance.StartCountDown();
            }
            else
            {
                GetTime(false);
            }
            IsPaused = false;
            UIReferences.Instance.SetReadyPlayersText();
            GameController.Instance.SpawnPlayer(NetworkWrapper.LocalPlayer.GetPlayerTeam());
        }
    }
}
